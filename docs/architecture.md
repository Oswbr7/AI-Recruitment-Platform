# AI Recruitment Platform — Architecture Reference

> Documento generado para servir de contexto completo y preciso del estado real del repositorio, de cara a planificar CI/CD y despliegue en Kubernetes. Refleja el código tal como existe hoy, no las especificaciones originales de los epics (que en varios casos asumían cosas distintas a lo realmente construido).
>
> **Última actualización: 2026-12-07** (sesión "últimos toques" — ver `docs/sessions/2026-12-07-ultimos-toques-offers-routing-metricas-permisos.md`): Offers persiste la transición a Offered (salario/expiración/respuesta del candidato), routing de modelos por tarea en el gateway (`Ai:Models:{Tarea}` con fallback), métricas de negocio OTel (BusinessMetrics) y auditoría de permisos (rol explícito en gestión + propiedad sub→candidato en submit/withdraw). Historial: infra observabilidad/S3/k8s (2026-12-01), auth completo + calidad, gateway ai-service, Etapas 1-5 IA, tests + Fase 3, Fase 2 kubernetes, Fases 0-1 CI/CD.

## 1. Qué es esto

Plataforma de reclutamiento (ATS) construida como un conjunto de microservicios .NET 10 + un frontend React/TypeScript. Módulos: Jobs, Candidates, Companies, Interviews, Auth/Users, y un Dashboard de analítica que agrega datos de los demás módulos.

## 2. Estructura del repositorio (top-level)

```
ai-recruitment-platform/
├── building-blocks/
│   ├── BuildingBlocks.Application     (real, usado por los 5 servicios)
│   ├── BuildingBlocks.Infrastructure  (real, usado por los 5 servicios — Epic-006)
│   └── BuildingBlocks.Domain          (proyecto vacío, sin usar — stub; NO existe BuildingBlocks.Contracts)
├── services/
│   ├── auth-service/
│   ├── job-service/
│   ├── candidate-service/
│   ├── company-service/
│   └── interview-service/
├── frontend/
│   └── web-app/                        (React + Vite + TypeScript)
├── infrastructure/
│   ├── docker/                         (docker-compose.yaml, init-db/, .env.example — el .env real no se versiona)
│   └── kubernetes/                     (NO existe todavía — se creará en el epic de K8s)
├── docs/                               (specs de cada Epic + este documento + sessions/ + learn/)
└── Directory.Packages.props            (Central Package Management, root del repo)
```

**Existe `AIRecruitmentPlatform.slnx`** (formato de solución XML nuevo, 18 proyectos a fecha de 2026-11-02) e incluye los 3 proyectos de `building-blocks` y los 4 de cada servicio. Los Dockerfiles hacen `dotnet restore/publish` apuntando al `.csproj` del `Api` de cada servicio (no a la solución), lo cual sigue siendo válido. Nota: antes de 2026-11-02 la slnx **omitía `BuildingBlocks.Infrastructure`** y referenciaba 4 proyectos `{Service}.Shared` vacíos que fueron eliminados (ver §3 y `docs/sessions/2026-11-02-organizacion-bloque-1.md`). Los Dockerfiles no se tocaron.

## 3. Patrón de arquitectura por microservicio

Los 5 servicios (`auth`, `job`, `candidate`, `company`, `interview`) siguen la misma estructura de 4 proyectos (antes eran 5 con un `{Service}.Shared` vacío que fue eliminado el 2026-11-02 por no contener ni un solo `.cs`):

```
{Service}/src/
├── {Service}.Api/              — Minimal API endpoints, Program.cs, appsettings
├── {Service}.Application/      — CQRS: Commands/Queries + Handlers + Validators (MediatR + FluentValidation)
├── {Service}.Domain/           — Entidades ricas, Enums, Value Objects, interfaces de Repository
└── {Service}.Infrastructure/   — EF Core DbContext, implementación de Repository/UnitOfWork, DI
```

**Patrones consistentes en los 5 servicios:**

- **Minimal APIs, nunca Controllers** (excepción: `auth-service` mantiene un único `AuthController` MVC legado para login/register — ver §7). Cada endpoint implementa `IEndpoint` (`MapEndpoint(IEndpointRouteBuilder)`), y `EndpointExtensions.MapEndpoints()` los registra todos vía reflexión (`Assembly.GetExecutingAssembly()`), sin registro manual.
- **CQRS con MediatR**, un "vertical slice" por caso de uso: `Command|Query.cs` + `Validator.cs` (FluentValidation) + `Handler.cs` (+ `Response.cs`).
- **Pipeline Behaviors de MediatR** (en `BuildingBlocks.Application/Behaviors/`): `UnhandledExceptionBehavior` → `LoggingBehavior` → `ValidationBehavior`, en ese orden, registrados por servicio en `{Service}.Application/DependencyInjection.cs::AddApplication()`.
- **Repository + IUnitOfWork separados**: los repositorios solo trackean cambios; `IUnitOfWork.SaveChangesAsync()` es el único lugar que confirma en base de datos.
- **Entidades de dominio ricas**: constructor privado, factory estático (`Create(...)` o un verbo de dominio como `Interview.Schedule(...)`), métodos de dominio explícitos para mutar estado, `InvalidOperationException` en transiciones inválidas (mapeado a HTTP 409).
- **Central Package Management**: ningún `.csproj` especifica `Version` en `PackageReference`; todas las versiones viven en `Directory.Packages.props` (raíz del repo).
- **Envelope de respuesta HTTP uniforme** `Result`/`Result<T>` (`{Success, Message, Data}`) y `PagedResponse<T>` (`{Items, Page, PageSize, TotalCount, TotalPages}`) — ahora viven en `BuildingBlocks.Application/Common/Http/` (antes estaban duplicados por servicio, consolidados en Epic-006).
- **`JsonStringEnumConverter`** global vía `ConfigureHttpJsonOptions` — los enums viajan como string en el JSON, no como número.

## 4. Inventario de microservicios

| Servicio | Puerto host | Base de datos | Prefijo de rutas | Notas |
|---|---|---|---|---|
| `auth-service` | 5000 | `recruitmentdb` | `/api/auth/*`, `/api/users/*` | Minimal API como los demás (migrado 2026-11-02); login devuelve `{accessToken, expiresAt, user}` |
| `job-service` | 5001 | `jobservicedb` | `/api/jobs/*` | Paginado (`PagedResponse<T>`, desde 2026-11-06; antes era el único listado sin paginar) |
| `candidate-service` | 5002 | `candidatedb` | `/api/candidates/*` | Paginado (`PagedResponse<T>`); sub-recursos: Notes y **Applications** (`/api/applications` — pipeline Applied→Reviewing→Interviewing→Offered + terminales Rejected/Withdrawn; una activa por candidato+vacante → 409; desde 2026-11-19, ver `docs/sessions/2026-11-19-applications.md`). Desde 2026-11-19: `Candidate.UserId` vincula perfil↔usuario (índice único parcial) con endpoints `GET/POST /api/candidates/me` y `GET /api/applications/mine` (resolución sub→candidato interna); el GET de aplicaciones con filtros libres es Admin/Recruiter — ver `docs/sessions/2026-11-19-mis-aplicaciones-candidate.md`. **Desde 2026-12-07 la transición a Offered persiste una `Offer`** (salario/moneda, expiración default 7 días, mensaje; Pending→Accepted/Declined/Rescinded; una activa por aplicación — la valida el handler, no una UNIQUE filtrada: EF InMemory ignoraría el filtro): `GET /api/applications/{id}/offer` (manager siempre, Candidate solo la suya) + `POST .../offer/accept|decline` (propiedad sub→candidato) |
| `company-service` | 5003 | `companydb` | `/api/companies/*` | Paginado; incluye sub-recurso de Contacts |
| `interview-service` | 5004 | `interviewdb` | `/api/interviews/*` | Paginado; incluye sub-recurso de Feedback; `ScheduleInterview` valida duplicado candidato+vacante y solapamiento de agenda del recruiter (`InvalidOperationException` → 409) |
| `postgres` | 5432 | (contenedor único, una BD por servicio) | — | Un solo contenedor Postgres 17 sirve las 5 bases |
| `pgadmin` | 5050 | — | — | Agregado en Epic-006 |
| `frontend` (nginx) | 5173 (contenedor) | — | — | Agregado en Epic-006 — antes solo corría con `npm run dev` fuera de Docker |

Todos los servicios (excepto `auth-service` para login/register/reset) requieren JWT Bearer (`RequireAuthorization()`); el JWT se emite únicamente por `auth-service`. **Auditoría de permisos (2026-12-07)**: los endpoints de gestión tienen rol explícito `RequireRole("Admin","Recruiter")` (~56: gestión de jobs/interviews/companies/candidates/applications, matching rerank, directorio de usuarios, búsqueda semántica); quedan genéricos solo portal legítimo (catálogo de vacantes, gateway LLM) y self-scoped con verificación de propiedad sub→candidato (notifications, `/me`, `/mine`, offer get/respond, submit/withdraw).

## 5. Autenticación / JWT

- Emitido solo por `POST /api/auth/login` (`AuthController`, MVC, en `auth-service`).
- Firma simétrica HS256. En Development: `Jwt:Key=SuperSecretKeyForDevelopment123456`, `Jwt:Issuer=RecruitmentPlatform`, `Jwt:Audience=RecruitmentPlatform` — **idénticos en los 5 servicios** (se validan localmente en cada uno, no hay introspección remota).
- Claims: `sub` (user id), `email`, `role`.
- **Resuelto (2026-11-02)**: el login devuelve ahora `{accessToken, expiresAt, user: {id, fullName, email}}` — coincide exactamente con el tipo `LoginResponse` del frontend (`frontend/web-app/src/features/auth/types/LoginResponse.ts`). La expiración sale de `IJwtProvider`, que devuelve un `GeneratedToken(AccessToken, ExpiresAt)` (vida del token: 8h, definida en `JwtProvider`).
- **Resuelto (2026-11-06)**: el registro ya no fuerza `Candidate` para siempre — la regla es **primer usuario registrado = Admin** (base vacía, self-hosted); los siguientes nacen `Candidate` y solo un Admin puede promoverlos con `PATCH /api/users/{id}/role` (`RequireRole("Admin")`). El `UserSummary` del login incluye ahora `Role` (el frontend lo usa para sus guards de ruta y la navegación). Existe además un **seed de demo** (`tools/SeedDemo`, app de consola que puebla todo a través de las APIs reales e incluye la promoción del recruiter) — en un deploy con seed, el primer Admin debería venir de ahí.

## 6. `BuildingBlocks.Application` y `BuildingBlocks.Infrastructure`

### `BuildingBlocks.Application` (real, todos los servicios lo referencian)
```
Behaviors/{UnhandledExceptionBehavior,LoggingBehavior,ValidationBehavior}.cs
Common/Errors/{DomainException,Error,ErrorType}.cs                             ← estilo de errores unificado (2026-12-01): handlers lanzan DomainException(Error); la monada Common.Errors.Result fue retirada
Common/Http/{Result,PagedResponse}.cs                                          ← envelope HTTP real, usado por los 5 servicios (Epic-006)
```
Solo existe un tipo `Result` (el envelope HTTP de `Common.Http`); el monad de dominio `Common.Errors.Result` se retiró en la unificación de estilo de errores (2026-12-01).

### `BuildingBlocks.Infrastructure` (real, agregado en Epic-006)
```
Options/{JwtOptions,CorsOptions,SwaggerOptions,RateLimitOptions,DatabaseOptions,StorageOptions,ObservabilityOptions}.cs
Logging/SerilogConfiguration.cs
Health/HealthCheckExtensions.cs
Observability/ObservabilityExtensions.cs    ← OpenTelemetry: métricas /metrics (Prometheus) + trazas OTLP opt-in (2026-12-01)
Storage/{LocalFileStorage,S3FileStorage,StorageExtensions}.cs   ← IFileStorage config-driven: Provider=local|s3 (2026-12-01)
Correlation/CorrelationIdMiddleware.cs
Middlewares/{SecurityHeadersMiddleware,GlobalExceptionHandler}.cs
Security/JwtAuthenticationExtensions.cs
Compression/ResponseCompressionExtensions.cs
Configuration/OptionsValidationExtensions.cs
Extensions/{WebApplicationBuilderExtensions,WebApplicationExtensions,MigrationExtensions}.cs
```
Expone `AddPlatformInfrastructure(serviceName)` (registro de servicios: Serilog, Options validados con fail-fast, HealthChecks base, ProblemDetails+GlobalExceptionHandler, JWT auth, CORS env-driven, Rate Limiter, Response Compression, Swagger+JWT bearer) y `UsePlatformInfrastructure()` (pipeline de middlewares). Nombrado "Platform" (no "Infrastructure") para no chocar con el `{Service}.Infrastructure.AddInfrastructure()` propio de cada servicio (EF Core + repos), que sigue existiendo sin cambios de nombre.

`BuildingBlocks.Domain` **existe como proyecto pero está vacío** (stub sin archivos `.cs`) — no construir sobre la asunción de que tiene contenido real. `BuildingBlocks.Contracts` **nunca existió** como proyecto (aparecía citado por error en versiones anteriores de este documento).

## 7. `Program.cs` — forma estándar (4 de 5 servicios)

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.AddPlatformInfrastructure("{ServiceName}");     // Serilog, Options, Health, JWT, CORS, RateLimit, Compression, Swagger
builder.Services.ConfigureHttpJsonOptions(...);          // JsonStringEnumConverter
builder.Services.AddApplication();                       // MediatR + FluentValidation + Behaviors (por servicio)
builder.Services.AddInfrastructure(builder.Configuration); // EF Core + Repos + DB health check (por servicio)

var app = builder.Build();

if (app.Environment.IsDevelopment())
    await app.MigrateDatabaseAsync<ApplicationDbContext>(); // migraciones automáticas SOLO en Development

app.UsePlatformInfrastructure();  // CorrelationId → Serilog request logging → ExceptionHandler → SecurityHeaders →
                                   // HttpsRedirection → Compression → CORS → RateLimiter → Auth/Authz → Swagger(dev)
app.MapEndpoints();
app.MapPlatformHealthChecks();    // /health, /health/live, /health/ready

app.Run();
```

### `auth-service` — ya NO es outlier (migrado el 2026-11-02)

`auth-service` sigue el mismo patrón que los otros 4 servicios: solo Minimal APIs vía `IEndpoint` (login, register y users), sin `AddControllers()`/`MapControllers()`, mismo `Program.cs` estándar. Detalles de la migración:

- `POST /api/auth/login` y `POST /api/auth/register` viven en `Endpoints/auth/` y usan el envelope HTTP de `BuildingBlocks.Application.Common.Http` para errores (401 en login con `Results.Json(..., statusCode: 401)` porque `Results.Unauthorized()` no acepta cuerpo; 409 Conflict en register por email duplicado — antes era 400). El éxito de login devuelve el `LoginResponse` **sin envelope** a propósito: es el contrato que el frontend consume.
- Los handlers de login/register usan la monada de dominio `BuildingBlocks.Application.Common.Errors.Result<T>` (antes tenían su propia copia con strings sueltos). `UserErrors` (InvalidCredentials, EmailAlreadyExists, UserNotFound) se movió del proyecto Api al proyecto Application — donde puede usarse desde los handlers sin violar la dirección de dependencias.
- Eliminados en la migración: `AuthController`, los dos `Result` propios de auth (Api y Application), los `Response.cs` muertos de Login y Register, y `AddControllers()`.
- `IJwtProvider.Generate` devuelve `GeneratedToken(string AccessToken, DateTime ExpiresAt)` — la duración del token (8h) se define una sola vez en `JwtProvider` y viaja con el token hacia la respuesta.

## 8. Infraestructura transversal (Epic-006)

| Aspecto | Estado |
|---|---|
| **Logging** | Serilog (Console + Rolling File en `/app/logs`, Seq preparado pero comentado — sin paquete instalado). Enriquecido con `Service`, `CorrelationId`, `EnvironmentName`, `ThreadId`. Logging estructurado (sin interpolación de strings). |
| **Correlation ID** | Header `X-Correlation-Id`, se reutiliza si ya viene en el request, se genera si no. Presente en todas las líneas de log de un request (incluida la línea de finalización — requiere que `CorrelationIdMiddleware` envuelva a `UseSerilogRequestLogging`, no al revés). |
| **Health Checks** | `/health` (todos los checks), `/health/live` (tag `live`, chequeo trivial de proceso vivo), `/health/ready` (tag `ready`, chequeo real de conectividad a Postgres vía `AspNetCore.HealthChecks.NpgSql`). |
| **Options Pattern** | `IOptions<T>` con `.ValidateDataAnnotations().ValidateOnStart()` — falla al arrancar si falta config crítica (ej. `Jwt:Key` vacío o menor a 32 caracteres). |
| **CORS** | Política `"frontend"`, orígenes desde `Cors:AllowedOrigins` (config/env, nunca `AllowAnyOrigin`). En Development: `http://localhost:5173`. |
| **Rate Limiting** | Fixed window, 100 requests/60s por IP por defecto, configurable vía `RateLimit:*`. Devuelve 429. |
| **Response Compression** | gzip + brotli, habilitado también para HTTPS. |
| **Security Headers** | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Content-Security-Policy`, `X-XSS-Protection`. HSTS vive en el **ingress** (con TLS, desde 2026-12-01) — en la app no tiene sentido sin TLS. |
| **Errores** | `IExceptionHandler` único (`BuildingBlocks.Infrastructure.Middlewares.GlobalExceptionHandler`) → RFC7807 `ProblemDetails`/`ValidationProblemDetails` (400 validación, 409 `InvalidOperationException`, 500 default). |
| **Swagger** | Los 5 servicios lo exponen ahora (antes solo 4/5), con esquema de seguridad JWT Bearer, solo en Development. |
| **API Versioning** | **No implementado** — rutas siguen siendo `/api/jobs` sin prefijo `/v1/`. Decisión deliberada para no romper los API clients del frontend; si se necesita versionado real más adelante, es un cambio de rutas + API clients del frontend, no trivial. |
| **OpenTelemetry / Prometheus** | **Implementado (2026-12-01, métricas de negocio 2026-12-07)** en BuildingBlocks: `AddPlatformObservability(serviceName)` (métricas ASP.NET Core + HttpClient + runtime, expuestas en `/metrics` anónimo para scraping; trazas ASP.NET Core + HttpClient exportadas por OTLP **solo si `Observability:OtlpEndpoint` está configurado** — sin collector, cero costo). `BusinessMetrics` (BuildingBlocks.Application): counters `applications.submitted`, `applications.transitions` (tag to_status), `interviews.completed`, `llm.completions` (tags task + modelo resuelto post-routing). Config en `Observability:*`. |

## 9. Base de datos y migraciones

- Un contenedor Postgres 17 único, con **una base de datos por servicio** (creadas por `infrastructure/docker/init-db/*.sql` al arrancar el contenedor).
- Migraciones EF Core: se aplican automáticamente **solo si `ASPNETCORE_ENVIRONMENT=Development`**, vía `app.MigrateDatabaseAsync<TContext>()` (genérico, en `BuildingBlocks.Infrastructure`). En cualquier otro ambiente, las migraciones corren con el **migrations bundle** (`/app/migrate`, incluido en cada imagen desde 2026-11-06) ejecutado por un **Job de Kubernetes por servicio** (`infrastructure/kubernetes/base/*-service.yaml`), que corre antes de que los pods reciban tráfico — los readiness probes (`/health/ready`, incluye Npgsql) hacen que los Deployments esperen al esquema. Ver `infrastructure/kubernetes/README.md`.
- Connection strings: `ConnectionStrings:DefaultConnection`, con fallback a `ConnectionStrings:Postgres` en el código de cada servicio (compatibilidad con nombres de variable heredados).

## 10. Docker

### Dockerfile (idéntico en los 5 servicios, patrón multi-stage)
```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore services/{service}/src/{Service}.Api/{Service}.Api.csproj
RUN dotnet publish services/{service}/src/{Service}.Api/{Service}.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/logs && chown -R $APP_UID:$APP_UID /app
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet","{Service}.Api.dll"]
```
Corren como usuario no-root (`$APP_UID`, el que ya trae la imagen `aspnet:10.0` desde .NET 8+) — importante para `securityContext.runAsNonRoot` en Kubernetes más adelante.

### Frontend Dockerfile (nuevo, Epic-006)
Multi-stage `node:24-slim` (build: `npm ci && npm run build`) → `nginx:alpine` sirviendo `dist/` con fallback SPA (`nginx.conf` con `try_files $uri $uri/ /index.html`). Se usa `node:24-slim` (Debian/glibc) en vez de una imagen `-alpine` (musl) porque el motor nativo de Tailwind v4 (`@tailwindcss/oxide`) tiene fricción conocida con musl en el fallback WASM — confirmado durante la verificación end-to-end de este epic.

### `docker-compose.yaml` (`infrastructure/docker/`)
- Redes: `backend-network` (postgres + pgadmin + los 5 servicios) y `frontend-network` (frontend + los 5 servicios) — no hay red default.
- Volúmenes: `postgres_data` + un volumen de logs por servicio (`{servicio}_logs:/app/logs`).
- **El frontend NO usa reverse-proxy hacia los servicios** — el navegador llama directo a los puertos publicados del host (`http://localhost:5000/api`, `5001`, etc, vía `.env` de Vite: `VITE_API_URL`, `VITE_JOBS_API_URL`, etc, uno por feature). Esto significa que unir el frontend a `frontend-network` con los servicios **no tiene efecto funcional todavía** — es preparación estructural, no una ruta de red activa. Si Kubernetes necesita que el frontend hable con los servicios vía DNS interno del clúster (en vez de vía Ingress público), hay que introducir un proxy real primero (nginx `location /api/jobs { proxy_pass ... }` o un API Gateway).
- No hay Redis ni RabbitMQ (existían como scaffolding sin usar en `docker-compose.yaml`, se confirmó por grep que ningún servicio los referencia, y se eliminaron en Epic-006).

## 11. Frontend (`frontend/web-app`)

- **Stack**: Vite + React 19 + TypeScript, Tailwind, TanStack Query v5, TanStack Table, React Hook Form + Zod, Zustand, Axios, Recharts, `@dnd-kit`, `date-fns`.
- **Estructura por feature** (`src/features/{auth,jobs,candidates,companies,interviews,dashboard}/`), cada una con `api/` (dto + mappers), `models/`, `hooks/`, `components/`, `views/`, `pages/`, `services/`, `schemas/`.
- Cada feature tiene su **instancia de cliente** apuntando a un `VITE_{FEATURE}_API_URL` — pero desde 2026-11-02 todas se crean con una factory única (`shared/api/httpClient.ts::createApiClient`) que centraliza los interceptores: adjunta el JWT Bearer en cada request y cierra la sesión local ante un 401. Sigue sin haber un API Gateway ni base URL única; el navegador llama a cada microservicio por su puerto publicado directamente.
- La ruta `/ui` (showcase interno de componentes) solo existe en desarrollo (`import.meta.env.DEV`) y su página se carga lazy — no forma parte del bundle principal de producción.
- El **Dashboard** (`features/dashboard`) no tiene backend propio — agrega datos cross-feature enteramente en el cliente (React Query + `useMemo`), reutilizando los hooks/API clients de `jobs`/`candidates`/`companies`/`interviews` directamente. No hay ningún servicio "dashboard-service" ni endpoints `/api/dashboard/*`.
- `shared/query/queryKeys.ts` centraliza las query keys de TanStack Query por dominio (`jobs`, `candidates`, `companies`, `interviews`, `recruiters`).
- No hay tests automatizados en frontend ni backend (fuera de alcance explícito en todos los epics de este proyecto hasta ahora).

## 12. Cosas a tener en cuenta antes de planificar CI/CD y Kubernetes

- **Sí hay solución**: `AIRecruitmentPlatform.slnx` (18 proyectos, incluye los 3 `building-blocks`). El workflow `.github/workflows/ci.yml` la usa (corregido el 2026-11-02: antes apuntaba a un `.sln` inexistente e incluía un paso de tests sin ningún test en el repo). Desde 2026-11-06 el CI tiene path filtering por job (`changes` → `backend-validation` / `frontend-validation` / `docker-validation` con build de imágenes sin push y cache GHA), `.github/workflows/cd.yml` publica las 6 imágenes a GHCR (`ghcr.io/<owner>/ai-recruitment/<servicio>`) con tags SHA + latest en cada push a main, y `.github/workflows/deploy.yml` despliega a Kubernetes: push a `main` → environment `staging` (automático), tag `v*` → environment `production` (approval manual vía protection rules), con `workflow_dispatch` manual. El deploy renderiza el overlay con `kubectl kustomize | sed` (sustituye las imágenes al SHA del commit, sin CLI extra), borra los Jobs de migración (inmutables) y espera los `rollout status`. Requiere secrets `KUBECONFIG_STAGING/PRODUCTION` + environments configurados (setup en `infrastructure/kubernetes/README.md`). Sin despliegue real todavía — pendiente de cluster. Los Dockerfiles siguen apuntando a los `.csproj` individuales, lo cual es independiente de la slnx.
- **`BuildingBlocks.Domain` está vacío** (stub); `BuildingBlocks.Contracts` no existe — no construir sobre la asunción de que tienen contenido real.
- **`infrastructure/kubernetes/` existe desde 2026-11-06** (Fase 2): Kustomize `base/` + overlays `staging` (namespace `recruitment-staging`, tag `latest`) y `production` (namespace `recruitment`, el CD fija tag SHA). Incluye Postgres en StatefulSet (decisión de aprendizaje — prod real: base gestionada), Secret `recruitment-secrets` creado manualmente (ver `secrets/README.md`), gateway nginx Ingress (`recruitment.local` → `/api/*` por servicio, catch-all → frontend) y Jobs de migración. Walkthrough completo en `infrastructure/kubernetes/README.md`.
- **Deuda de manifiestos resuelta (2026-12-01)**: el env compartido (JWT + CORS) vive en un **Component Kustomize** (`base/components/platform-env`, inyectado por patch JSON6902 a los 6 Deployments backend — el frontend se excluye por `labelSelector`); el ingress tiene **TLS + HSTS** (secret `recruitment-tls`, creación documentada en el README); y el seed corre como **Job** (`jobs/seed-demo-job.yaml`, a demanda, imagen `seed-demo` de `tools/SeedDemo/Dockerfile` publicada por el CD).
- **`.env` no se versiona** (está en `.gitignore`); existe `infrastructure/docker/.env.example` y `frontend/web-app/.env.example` como plantilla documentada para un clone fresco. El Dockerfile del frontend acepta las mismas variables como build-args (`ARG VITE_*`, defaults de desarrollo) para que el CD pueda parametrizarlas por entorno — la imagen de frontend quemaba URLs vacías antes de este cambio.
- **El frontend ahora tiene un punto de entrada único** (Fase 2): con el nginx Ingress, todas las `VITE_*_API_URL` pueden apuntar a `http://recruitment.local/api` (mismo origen → CORS innecesario). La imagen se construye con build-args por entorno (ver Fase 1).
- **Los 5 servicios validan JWT localmente con el mismo secreto simétrico compartido** (`Jwt:Key` idéntico) — para Kubernetes esto probablemente se convierte en un `Secret` compartido entre los 5 Deployments; no hay hoy ningún Identity Provider centralizado ni rotación de llaves.
- **Migraciones automáticas solo corren en Development** — hace falta decidir la estrategia real para Kubernetes (Job/initContainer, migración manual pre-deploy, etc.) antes de escribir los manifiestos.
- **La verificación end-to-end del stack completo vía `docker compose up` ya se hizo** (los 8 contenedores arrancan, health checks reales en verde, JWT válido entre servicios, usuario no-root confirmado, redes `backend-network`/`frontend-network` correctas). En el camino se corrigieron 3 problemas reales: `package-lock.json` del frontend desincronizado, fricción de `node:20-alpine` (musl) con el motor nativo de Tailwind v4 (se cambió a `node:24-slim`), y `PGADMIN_EMAIL` con un TLD `.local` que pgadmin rechaza. También se agregó `.dockerignore` (raíz + frontend), que no existía y hacía que el build context incluyera `node_modules`/`bin`/`obj`/`.git` completos.
- **`RegisterUserCommand` fuerza el rol `Candidate`** — no hay forma de crear un Recruiter vía API pública; probablemente haya que resolver esto antes de tener un flujo de seed/onboarding real en un ambiente desplegado.
- Unit tests, OpenTelemetry, Prometheus y Distributed Tracing están **explícitamente fuera de alcance** hasta ahora — si el plan de CI/CD asume gates de cobertura de tests o dashboards de métricas, hoy no hay nada de eso implementado, solo la intención declarada en el epic de infraestructura.
