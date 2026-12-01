# Sesión 2026-12-01 — Infra: observabilidad (OTel+Prometheus), S3 para CVs, deuda K8s

## Contexto

El usuario pidió ejecutar **todos los pendientes de infraestructura** de la lista:
(18) OpenTelemetry + Prometheus, (19) deuda de manifiestos K8s (Component
Kustomize, HSTS con TLS, Job de seed), (20) provider S3 para los CVs.

## Verificación previa

- `kubectl kustomize` renderizaba los overlays (26+ objetos) antes de tocar nada.
- El bloque de env compartido (JWT ×3 + CORS) estaba duplicado literalmente en
  los 6 manifiestos de servicio — verificado con sed sobre los 6 archivos.
- El frontend Deployment **no tiene `env:`** — relevante para el patch (ver hallazgos).
- Versiones NuGet consultadas: OTel 1.21.0 (Prometheus.AspNetCore solo existe
  en beta: `1.21.0-beta.1`), AWSSDK.S3 4.1.3.1.
- Docker Desktop sigue detenido → la verificación live de `/metrics` se hizo
  corriendo auth-service localmente con config dummy (sin DB).

## Cambios realizados

### 19 — Deuda de manifiestos K8s

- `base/components/platform-env/kustomization.yaml` (**nuevo**): Component
  Kustomize con patch JSON6902 (append `env/-`) que inyecta JWT ×3 + CORS a
  los Deployments. `labelSelector: "app notin (frontend)"` porque el frontend
  no tiene `env[]` y el append fallaría ("doc is missing path").
- Los 6 `base/*-service.yaml`: eliminadas las 4 vars duplicadas (24 líneas
  → 1 componente). Las vars `Ai:*` y `ConnectionStrings` quedan por servicio
  (difieren de verdad).
- `base/kustomization.yaml`: `components: [components/platform-env]`.
- `base/ingress.yaml`: `spec.tls` (secret `recruitment-tls`) + annotations
  HSTS (`hsts`, `hsts-max-age: 31536000`, `hsts-include-subdomains`).
- `tools/SeedDemo/Dockerfile` (**nuevo**): sdk build → `dotnet/runtime:10.0`
  (consola, no ASP.NET).
- `jobs/seed-demo-job.yaml` (**nuevo**): Job a demanda (NO en la kustomization
  base) con env DNS del cluster + credenciales admin desde el secret
  (`SEED_ADMIN_EMAIL`/`SEED_ADMIN_PASSWORD`, añadidas a `secrets/README.md`
  y al example).
- `.github/workflows/cd.yml`: `seed-demo` añadido a la matriz de imágenes.
- `infrastructure/kubernetes/README.md`: secciones TLS+HSTS (openssl
  autofirmado + `kubectl create secret tls`) y Seed como Job.

### 20 — Provider S3 para CVs

- `Directory.Packages.props`: `AWSSDK.S3` 4.1.3.1 (centralizado).
- `Options/StorageOptions.cs`: +`BucketName` (requerido si Provider="s3").
- `Storage/S3FileStorage.cs` (**nuevo**): `PutObjectAsync`/`GetObjectAsync`
  con clave `{ownerId}/{archivo-sanitizado}`; 404 → `null`; credenciales por
  la cadena por defecto de AWS (env vars / instance profile).
- `Storage/StorageExtensions.cs`: `AddPlatformStorage` ahora es config-driven
  (`Storage:Provider`: "local" default → LocalFileStorage; "s3" → S3FileStorage
  + `IAmazonS3` singleton). Antes siempre registraba LocalFileStorage.
- `building-blocks/BuildingBlocks.Tests/` (**proyecto nuevo** en la slnx):
  hogar de tests de infra compartida. `S3FileStorageTests` (4 tests, Moq sobre
  `IAmazonS3` — ningún test toca AWS real).

### 18 — OpenTelemetry + Prometheus

- `Directory.Packages.props`: OTel 1.21.0 (Hosting, AspNetCore, Http, Runtime,
  OTLP exporter) + Prometheus.AspNetCore `1.21.0-beta.1`.
- `Options/ObservabilityOptions.cs` (**nuevo**): `OtlpEndpoint` (null = sin
  exporter de trazas) y `PrometheusEnabled` (default true).
- `Observability/ObservabilityExtensions.cs` (**nuevo**):
  `AddPlatformObservability(serviceName)` — métricas ASP.NET Core + HttpClient
  + runtime (GC/threadpool), exporter Prometheus si habilitado; trazas
  ASP.NET Core + HttpClient, exporter OTLP **solo si hay endpoint**.
- `WebApplicationBuilderExtensions`: llama `AddPlatformObservability` (los 6
  servicios lo heredan sin tocar sus Program.cs). Eliminado el comentario
  obsoleto "StorageOptions unused placeholder" (ya es real desde la Etapa 3).
- `WebApplicationExtensions`: `MapPrometheusScrapingEndpoint().AllowAnonymous()`
  cuando `PrometheusEnabled` (el scraper no lleva JWT; en prod se restringe
  por red/ingress).
- `BuildingBlocks.Tests/Observability/ObservabilityExtensionsTests.cs`: 3 tests
  (con/sin OTLP, Prometheus deshabilitado — los providers siempre resuelven).

## Verificación post-cambio

- `kubectl kustomize` staging y production: OK; `JWT_KEY` aparece ×6
  (inyectado por el componente), `hsts` ×3 + `secretName: recruitment-tls`
  presentes en el ingress renderizado.
- Seed job: YAML válido (js-yaml).
- `dotnet build AIRecruitmentPlatform.slnx -c Release`: 0 warnings, 0 errores.
- **Live `/metrics`** (auth-service local, env Integration, config dummy,
  `--no-launch-profile`): `/health/live` Healthy; histograma
  `http_server_request_duration_seconds` con labels reales
  (route/method/status); `dotnet_gc_collections_total` por generación y
  `dotnet_thread_pool_queue_length` tras añadir RuntimeInstrumentation.
- `dotnet test AIRecruitmentPlatform.slnx -c Release`: **291/291** (284 + 7
  nuevos de BuildingBlocks.Tests).

## Hallazgos para la siguiente sesión

- **Kustomize JSON6902 `env/-` requiere que el array exista**: el append falla
  con "doc is missing path" en recursos sin `env:` (el frontend). Solución:
  `labelSelector` en el target del patch.
- **`dotnet run` aplica `launchSettings.json`** (fuerza Development y corre las
  migraciones contra la DB): para verificaciones locales con otra config usar
  `--no-launch-profile` + env vars.
- La primera verificación live falló dos veces por config faltante
  (CorsOptions.ValidateOnStart) — el Options pattern con fail-fast hace que el
  arranque exija TODA la config, incluso para un smoke de métricas. Es el
  comportamiento deseado, pero hay que pasarla completa.
- `OpenTelemetry.Exporter.Prometheus.AspNetCore` solo existe en beta (1.21.0-beta.1);
  es el paquete oficial para exponer /metrics desde ASP.NET Core.
- Prometheus server + dashboards Grafana NO se instalaron (sin Docker) — el
  endpoint /metrics queda listo para scrapear cuando haya cluster.

## Qué NO se hizo y por qué

- **Prometheus/Grafana/OTel collector en compose/k8s**: requiere Docker y es
  despliegue, no código; /metrics queda verificado y listo.
- **MinIO en compose para probar S3 localmente**: mismo motivo (Docker). Los
  tests usan `IAmazonS3` mockeado; el camino real se validará en el smoke test.
- **Métricas de negocio custom** (counters de aplicaciones, entrevistas…):
  la instrumentación automática cubre HTTP/runtime; las de dominio son una
  sesión propia si se quieren.
