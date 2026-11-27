# Sesión 2026-11-27 — IA Etapa 5: ai-service + búsqueda semántica con pgvector

> **Tipo**: Feature de IA (etapa 5) + **nacimiento del sexto microservicio**
> **Estado al cierre**: ✅ Backend **194/194** · Frontend build + 27/27 + format:check · **LIVE semántica verificada** (coseno real 0.719 vs 0.558)

---

## 1. Qué se construyó

La etapa que el criterio de arquitectura marcó como el trigger del `ai-service`: la primera feature de IA con **estado propio** (un vector store) — BuildingBlocks es librería, no dueña de datos.

### ai-service (sexto microservicio, plantilla estándar de 4 proyectos)
- **Dominio**: `DocumentEmbedding` {SourceType ("candidate"|"job"), SourceId, Text, Embedding (float[768]), UpdatedAt} — el dominio maneja `float[]` y la conversión a `Pgvector.Vector` vive en EF (centro sin acoplar a la librería).
- **pgvector**: `Pgvector.EntityFrameworkCore` + `UseVector()` en Npgsql + columna `vector(768)` + la migración crea la extensión automáticamente (`HasPostgresExtension("vector")`). Compose y k8s cambian la imagen a `pgvector/pgvector:pg17` (drop-in de postgres:17).
- **Embeddings**: `IEmbeddingClient` + `OllamaEmbeddingClient` contra `/api/embed` con **`nomic-embed-text` (768 dims)** — los modelos de chat (llama3.2) NO generan embeddings en este setup; el dedicado es el camino estándar. `AiOptions.EmbeddingModel` nuevo.
- **Endpoints**: `POST /api/search/index` (el caller envía los textos — mismo patrón que el rerank, sin llamadas inter-servicios; upsert por (tipo,id), tope 100/lote, truncado 2000 chars) y `GET /api/search?q=&sourceType=&limit=` (top-K por similitud coseno con SQL crudo `<=>`).
- **Infra completa**: Dockerfile (con migrations bundle), compose (puerto 5005, env `Ai__BaseUrl: http://host.docker.internal:11434` — Ollama corre en el HOST), k8s (deployment+service+job+ingress `/api/search`+secret `AI_CONNECTION_STRING`), matrices ci/cd, `VITE_AI_API_URL` en frontend.

### Frontend
- **`SemanticSearchPage`** (`/search`, Admin/Recruiter): botón "Index candidates" (empuja los textos compuestos de los perfiles), caja de búsqueda en lenguaje natural, resultados con **% de similitud coseno** (semáforo) y link al detalle. Nav entry con icono Search.

## 2. Tests (8 nuevos)

- **Unitarios (6)**: index (vacío → 409, nuevos → add+save, existente → update sin add), search (query vacía → 409, embed+search, clamp de limit a 20).
- **Integración (2)**: index→search **encuentra por significado** (el perfil backend gana al frontend para "backend docker containers") con un fake de embeddings **semántico de juguete** (vectores por tokens normalizados) y un fake store con **coseno real en C#**; 401 sin token.
- **Live (curl)**: `nomic-embed-text` real — "backend developer con docker" vs perfil backend **0.719**, vs frontend **0.558**: separación semántica correcta.
- **Gotcha reaplicado**: el doble provider EF (faltaba `IDbContextOptionsConfiguration`) → 409 disfrazado; y el modelo con `Vector` no lo soporta InMemory → `IUnitOfWork` no-op en el factory (el contexto nunca se materializa).

## 3. Verificación

| Comando | Resultado |
|---|---|
| `dotnet test` | ✅ **194/194** (141 unitarios + 53 integración) |
| `npm run build` / `test` / `format:check` | ✅ 0 errores · 27/27 · limpio |
| Live Ollama embeddings | ✅ separación semántica 0.719 vs 0.558 |
| pgvector real (SQL `<=>`) | ⏳ pendiente de Docker (smoke test integral) |

## 4. Qué NO se hizo (y por qué)

- **Indexación automática al crear/editar** candidatos/vacantes — hoy es manual ("Index candidates"); la automática requiere eventos (outbox/broker — la v2 de notificaciones) o hooks en los handlers de los otros servicios llamando al ai-service (la primera llamada inter-servicios, que sigue deliberadamente pendiente).
- **Búsqueda semántica de vacantes** — el endpoint ya acepta `sourceType=job`; falta solo el botón de indexación de vacantes en la UI (mecánico).
- **El SQL de pgvector verificado en vivo** — requiere el stack Docker (pendiente del smoke test integral); la lógica está cubierta por el fake con coseno real.
- **Embeddings de llama3.2** — no soportados por este servidor Ollama; `nomic-embed-text` (dedicado, 768 dims) es la decisión correcta y estándar.
