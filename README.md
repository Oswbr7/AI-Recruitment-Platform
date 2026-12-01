# AI Recruitment Platform

Plataforma de reclutamiento (ATS) construida como **microservicios .NET 10** + **frontend React 19/TypeScript** + **IA local con Ollama**. Su propósito es didáctico: implementar y aprender en producción los patrones que usa un sistema real — Clean Architecture, CQRS, Vertical Slice, Domain-Driven Design táctico, Docker, CI/CD, Kubernetes y observabilidad.

## Módulos

| Servicio | Puerto | Responsabilidad |
|---|---|---|
| `auth-service` | 5000 | Login/registro (JWT + refresh tokens), usuarios, recuperación de contraseña |
| `job-service` | 5001 | Vacantes (+ skills, AI insights) |
| `candidate-service` | 5002 | Candidatos (+ CV upload/parsing, aplicaciones, matching) |
| `company-service` | 5003 | Empresas (+ contactos) |
| `interview-service` | 5004 | Entrevistas (+ feedback, generador de preguntas) |
| `ai-service` | 5005 | **Gateway LLM único** + embeddings/pgvector (búsqueda semántica) |
| `frontend` | 5173 | SPA React (Vite + nginx) |
| `postgres` | 5432 | Un contenedor (imagen **pgvector**), una base de datos por servicio |
| `pgadmin` | 5050 | Administración de Postgres |
| Ollama | 11434 | LLM local (llama3.2 + nomic-embed-text) — corre en el host, fuera del compose |

El **Dashboard** no tiene backend propio: agrega en el cliente datos de los demás módulos con TanStack Query.

## Arquitectura

```
frontend (React 19 + Vite + TS, TanStack Query/Table, RHF + Zod, Zustand)
   │  HTTP + JWT Bearer con refresh (en K8s: un único ingress /api/*)
   ▼
┌─────────┬─────────┬─────────┬─────────┬─────────┬─────────┐
│ auth    │ job     │candidate│ company │interview│ ai      │   Minimal APIs (.NET 10)
│ service │ service │ service │ service │ service │ service │   CQRS + MediatR + FluentValidation
│  Api    │  Api    │  Api    │  Api    │  Api    │  Api    │   Entidades ricas + Value Objects
│  App    │  App    │  App    │  App    │  App    │  App    │   EF Core + Repository + UnitOfWork
│  Domain │  Domain │  Domain │  Domain │  Domain │  Domain │
│  Infr.  │  Infr.  │  Infr.  │  Infr.  │  Infr.  │  Infr.  │
└────┬────┴────┬────┴────┬────┴────┬────┴────┬────┴────┬────┘
     └─────────┴─────────┴────┬────┴─────────┴─────────┘
              BuildingBlocks  │  (compartidos)              │
     ┌────────────────────────┼─────────────────────────────┘
     ▼                        ▼
 Postgres 17 (pgvector)   Ollama (LLM local)
                          ▲ los consumidores llaman al ai-service
                            (gateway), nunca a Ollama directo
```

Transversal (en `building-blocks/` y activo en los 6 servicios): Serilog con Correlation ID, health checks (`/health`, `/live`, `/ready`), **OpenTelemetry + Prometheus (`/metrics`)**, Options con validación fail-fast, CORS, rate limiting, compresión, security headers, manejo de errores RFC7807 unificado (`DomainException`) y Swagger con JWT. Detalle completo en **[`docs/architecture.md`](docs/architecture.md)**.

## Funcionalidad

- **ATS completo**: vacantes, candidatos, empresas, entrevistas con feedback, y **pipeline de aplicaciones** (máquina de estados Applied→Reviewing→Interviewing→Offered con terminales Rejected/Withdrawn).
- **Roles**: Admin / Recruiter / Candidate (primer usuario registrado = Admin; gestión de roles en UI admin). Vistas por rol: los candidatos ven "Mis aplicaciones" y su perfil; recruiters/admins gestionan el pipeline.
- **Notificaciones in-app** (campana con badge) ante cambios de estado de aplicaciones.
- **IA con Ollama local** (todo verificado en vivo): AI Insights de vacante, extracción de skills (vacante y candidato), **CV upload + parsing** (PDF/DOCX → perfil), **matching determinístico explicable + re-ranking con IA**, generador de preguntas de entrevista, resumen de feedback por candidato y **búsqueda semántica** (embeddings en pgvector).
- **Auth completo**: access token 1h + refresh token 7d con rotación, recuperación de contraseña (token de un solo uso), cambio de contraseña.

## Stack

- **Backend**: .NET 10 · Minimal APIs · MediatR (CQRS) · FluentValidation · EF Core 10 + Npgsql + pgvector · Serilog · OpenTelemetry
- **IA**: Ollama (llama3.2 chat + nomic-embed-text embeddings) tras un gateway propio (`ai-service`)
- **Frontend**: React 19 · Vite 8 · TypeScript · Tailwind 4 · TanStack Query v5 / Table · React Hook Form + Zod · Zustand · Recharts · Axios
- **Infra**: Docker + docker-compose · GitHub Actions (CI/CD + deploy) · GHCR · Kubernetes (Kustomize + nginx Ingress + TLS) · kind · Prometheus (métricas) · S3 (provider de storage para CVs, opcional)
- **Calidad**: xUnit + Moq (291 tests backend: unitarios + integración con WebApplicationFactory) · vitest + Testing Library (40 tests frontend) · coverlet con gate de cobertura en CI (50%)

## Cómo empezar (desarrollo local)

**Prerequisitos**: .NET SDK 10 (`global.json` fija 10.0.301), Node 24+, Docker Desktop. Para las funciones de IA: [Ollama](https://ollama.com) con `ollama pull llama3.2` y `ollama pull nomic-embed-text` (sin Ollama todo lo demás funciona; la IA se activa por config `Ai:Enabled`).

```bash
# 1. Clonar y preparar variables de entorno
cp infrastructure/docker/.env.example infrastructure/docker/.env
cp frontend/web-app/.env.example frontend/web-app/.env

# 2. Levantar toda la plataforma (Postgres, pgadmin, 6 servicios, frontend)
docker compose -f infrastructure/docker/docker-compose.yaml up -d --build

# 3. (Opcional) Poblar la plataforma con datos de demostración
dotnet run --project tools/SeedDemo
#    Crea usuarios (admin@demo.local / Demo123!, recruiter y candidate),
#    3 empresas, 4 vacantes publicadas, 6 candidatos, 4 entrevistas y 5
#    aplicaciones en distintos estados del pipeline. Idempotente.

# 4. Verificar
curl http://localhost:5000/health/ready          # auth-service (los demás: 5001-5005)
curl http://localhost:5000/metrics               # métricas Prometheus (todos los servicios)
open http://localhost:5173                       # frontend
open http://localhost:5000/swagger               # Swagger (uno por servicio, solo en Development)
```

Las migraciones EF se aplican automáticamente al arrancar en `Development`. Credenciales: cualquier registro vía `POST /api/auth/register` crea un usuario (rol `Candidate`; el primero es `Admin`) y `POST /api/auth/login` devuelve `{accessToken, refreshToken, expiresAt, user}`.

> El frontend en modo desarrollo (`npm run dev` en `frontend/web-app`) también funciona contra el compose levantado, usando su propio `.env`.

## Tests

```bash
dotnet test AIRecruitmentPlatform.slnx -c Release   # backend: 291 tests (unitarios + integración)
cd frontend/web-app && npm run test                 # frontend: 40 tests (vitest + Testing Library)
```

Ambos gates corren en CI, junto con un **gate de cobertura** (`tools/coverage/check-coverage.js`, umbral 50% de líneas — cobertura real actual: 58.2%). Los tests de integración usan `WebApplicationFactory` + EF InMemory (sin Docker). Las verificaciones con LLM real son opt-in (`OLLAMA_TESTS=1`).

## Kubernetes

Manifiestos Kustomize (`base/` + overlays `staging`/`production`), Postgres en StatefulSet, migraciones como Job (EF migrations bundle), gateway nginx Ingress con **TLS + HSTS**, **Component Kustomize** para el env compartido (JWT/CORS) y **Job de seed** a demanda. Walkthrough completo en **[`infrastructure/kubernetes/README.md`](infrastructure/kubernetes/README.md)**. En resumen:

```bash
kind create cluster --config infrastructure/kubernetes/kind-config.yaml
# …ingress-nginx, secret, cert TLS, imágenes… (pasos detallados en el README de kubernetes/)
kubectl apply -k infrastructure/kubernetes/overlays/staging
kubectl apply -f infrastructure/kubernetes/jobs/seed-demo-job.yaml   # seed opcional
```

## CI/CD

| Workflow | Trigger | Qué hace |
|---|---|---|
| [`ci.yml`](.github/workflows/ci.yml) | PR/push a `main`/`develop` | Path filtering por job: build+test backend (con gate de cobertura), lint+format+test+build frontend, build de las 8 imágenes Docker (sin push, con cache) |
| [`cd.yml`](.github/workflows/cd.yml) | push a `main` | Publica las 8 imágenes a GHCR con tags `<sha>` + `latest` |
| [`deploy.yml`](.github/workflows/deploy.yml) | push a `main` / tag `v*` / manual | Despliega a K8s: `staging` (automático), `production` (tag + approval). Render `kubectl kustomize` con tags SHA, reset de Jobs de migración, rollout status |

Setup del cluster y environments documentado en `infrastructure/kubernetes/README.md`.

## Estructura del repositorio

```
├── services/                  # 6 microservicios (Api/Application/Domain/Infrastructure)
├── building-blocks/           # BuildingBlocks.Application/Domain/Infrastructure + Tests
├── frontend/web-app/          # React + Vite (13 features: auth, jobs, candidates, companies,
│                              #   interviews, applications, matching, search, users, settings…)
├── tools/                     # SeedDemo (+ tests) · coverage (gate de cobertura CI)
├── infrastructure/
│   ├── docker/                # docker-compose.yaml, init-db, .env.example
│   └── kubernetes/            # Kustomize (base + components + overlays) + jobs/ + kind-config
├── docs/
│   ├── architecture.md        # ⚠️ Estado real del repo (referencia para planificar)
│   ├── ai-roadmap.md          # Plan de IA por etapas (E1-E5 ejecutadas)
│   ├── sessions/              # Worklog por sesión de trabajo (contexto + cambios + verificación)
│   ├── learn/                 # Documentos educativos: el POR QUÉ de cada decisión
│   └── frontend-tech-debt.md  # Deuda vigente verificada
├── .github/workflows/         # CI/CD + deploy
├── AIRecruitmentPlatform.slnx # Solución (42 proyectos: servicios, building blocks, tests, tools)
└── AGENTS.md                  # Convenciones de trabajo (humanos e IAs)
```

## Convenciones del proyecto

- **Central Package Management**: versiones de paquetes solo en `Directory.Packages.props`.
- **Documentación viva**: cada sesión de trabajo deja worklog en `docs/sessions/` y actualiza `docs/architecture.md` si cambia la estructura. Ver `AGENTS.md`.
- **Sin secretos en el repo**: solo `.env.example`; los secretos de K8s se crean manualmente (ver `infrastructure/kubernetes/secrets/README.md`).
- **Errores unificados**: los handlers lanzan `DomainException(Error)`; `GlobalExceptionHandler` mapea a HTTP (400/401/403/404/409).

## Roadmap

- [x] Microservicios (6) con Clean Architecture + CQRS
- [x] Frontend por features con agregación de dashboard en cliente
- [x] Infraestructura transversal (logging, health, errores, rate limit, seguridad)
- [x] Dockerización end-to-end verificada
- [x] CI con path filtering + CD de imágenes a GHCR + **deploy automatizado a K8s (staging/prod)**
- [x] Manifiestos Kubernetes (Kustomize, migraciones, gateway, TLS+HSTS, Component, Job de seed) — *smoke test en kind pendiente*
- [x] Tests: 291 backend (unitarios + integración) + 40 frontend + gate de cobertura en CI
- [x] Roles Admin/Recruiter/Candidate + UI de administración + seed de demo
- [x] Pipeline ATS de aplicaciones + notificaciones + edición de perfil
- [x] **IA por etapas**: insights, skills, CV parsing, matching v2, ai-service + pgvector, preguntas de entrevista, resumen de feedback, gateway LLM consolidado
- [x] Auth completo: refresh tokens con rotación + recuperación de contraseña
- [x] Observabilidad: OpenTelemetry + Prometheus (`/metrics`) · Storage S3 opcional para CVs
- [ ] Smoke tests con Docker: flujo completo + kind + primer deploy real + pgvector/S3/Prometheus en vivo
- [ ] Ofertas (entidad Offer con salario/expiración) · routing de modelos por tarea en el gateway · métricas de negocio custom
