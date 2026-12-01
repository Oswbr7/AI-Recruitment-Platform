# Plan de IA — Roadmap por etapas (2026-11-23, actualizado 2026-11-24)

> Documento de diseño. La implementación se ejecuta por etapas, cada una
> visible en la app y documentada con su worklog en `docs/sessions/`.
> Estado: **Etapa 1 LIVE VERIFICADA con Ollama local (llama3.2)**.

---

## Principio transversal

Cada feature de IA del proyecto cumple dos reglas (decisión de aprendizaje, no solo técnica):

1. **Baseline determinístico**: la IA mejora algo que ya funciona sin ella (el matching de
   `scoring.ts` es el baseline existente; cada etapa define el suyo). La IA es mejora medible,
   nunca caja negra obligatoria.
2. **Cliente LLM con interfaz mockeable**: los tests jamás dependen de un LLM vivo. Un `Fake`
   en tests, Ollama en producción, OpenAI después cambiando la implementación.

## Roadmap de etapas

| Etapa | Qué es | Qué se ve funcionando | Estado |
|---|---|---|---|
| **1. Cimiento LLM + AI Insights de vacante** | `ILlmClient` + Ollama; de la descripción de una vacante: resumen, skills requeridas, seniority estimada, focos de entrevista — persistido y regenerable | Tarjeta "AI Insights" en el detalle de vacante | ✅ **LIVE VERIFICADA** 2026-11-24 (llama3.2 local, ~11-19s por generación) |
| **2. Skills estructuradas** | Campo `skills` en candidato y vacante, poblado por IA desde el texto existente → matching gana dimensión real | Skills etiquetadas en perfiles + matching v2 (Jaccard, 6 dimensiones) | ✅ **LIVE VERIFICADA** 2026-11-24 (extracción real 4.3s, ranking cambia con skills) |
| **3. CV upload + parsing** | `StorageOptions` (preparado desde Epic-006): subir PDF/DOCX → extraer texto → IA estructura el perfil | "Subir CV" + "Parse with AI" en el detalle del candidato | ✅ **LIVE VERIFICADA** 2026-11-24 (parse real 14.2s, identidad preservada) |
| **4. Matching v2 en backend** | Re-ranking LLM del top-N en candidate-service (perfiles reales), comparado contra el baseline determinístico en la UI (delta por candidato + razones) | Botón "Re-rank with AI" + tabla comparativa det-vs-IA | ✅ **LIVE VERIFICADA** 2026-11-24 (ranking correcto 12.2s; hallazgo: claves duplicadas → prompt reforzado) |
| **5. ai-service + búsqueda semántica** | Sexto microservicio con vector store propio (pgvector 768 dims, nomic-embed-text): indexación por push + búsqueda por similitud coseno | Página "Semantic Search" con % de similitud | ✅ **LIVE VERIFICADA** 2026-11-27 (embeddings reales: 0.719 vs 0.558; SQL pgvector pendiente de Docker) |

---

## Etapa 1 — AI Insights de vacante (detalle aprobado)

### Decisiones tomadas (2026-11-23)

| Decisión | Valor | Alternativas descartadas |
|---|---|---|
| Proveedor LLM | **Ollama local** (`llama3.2` en `localhost:11434`) | OpenAI API (costos + key), Azure OpenAI |
| Primer feature | **AI Insights de vacante** — sin cambios de esquema en entidades existentes, el ciclo más corto para VER la IA funcionando | Resumen de candidato, CV parsing primero |
| Ubicación | **Dentro de job-service** con `ILlmClient` mockeable; extraer a `ai-service` después es mecánico y queda documentado | ai-service nuevo desde el día 1 (4 proyectos de scaffolding antes de ver nada) |
| `Ai:Enabled` default | **false** — sin Ollama el sistema sigue 100% funcional; tests nunca dependen de un LLM vivo | Enabled por defecto (rompería CI/tests sin Ollama) |

### Arquitectura

```
JobDetailView                    job-service
┌─────────────────┐              ┌──────────────────────────────────────┐
│ AI Insights card │  GET/POST    │ POST /api/jobs/{id}/ai-insights      │
│ [Generar]       │ ───────────> │   handler: prompt (title+desc+reqs)  │
│ [Regenerar]     │ <─────────── │   ILlmClient.CompleteAsync()         │
│ resumen/skills/ │   JobInsight │   parse JSON estricto -> JobInsight  │
│ seniority/focos │   (persistido)│   upsert + SaveChanges              │
└─────────────────┘              │ GET  /api/jobs/{id}/ai-insights      │
                                 └──────────┬───────────────────────────┘
                                            │ HTTP (localhost:11434/api/chat)
                                     ┌──────▼───────┐
                                     │ Ollama local │
                                     │ (llama3.2)   │
                                     └──────────────┘
```

### Componentes

1. **`AiOptions`** (Options pattern + fail-fast, espejo de `JwtOptions`): sección `Ai`
   { `Enabled` (false), `BaseUrl` (http://localhost:11434), `Model` (llama3.2), `TimeoutSeconds` (~120, los modelos locales tardan) }.
2. **`ILlmClient`** (`Application/Abstractions/AI`): `CompleteAsync(systemPrompt, userPrompt, ct)` —
   la abstracción que hace todo testeable (Fake en tests / Ollama en prod / OpenAI después).
3. **`OllamaLlmClient`** (`Infrastructure/Services`): POST a `/api/chat` con `format: "json"`
   (JSON estricto por diseño del modelo) + timeout desde options.
4. **`JobInsight`** (aggregate nuevo, tabla propia): {JobId único, Summary, RequiredSkills[],
   SeniorityEstimate, InterviewFocus[], Model, CreatedAt} — persistido = **patrón cache
   regenerable** (no re-generar cada vez).
5. **Handler**: construye el prompt (documentado completo en el worklog — prompting con caso real),
   llama al cliente, parsea con `System.Text.Json` estricto; JSON inválido →
   `InvalidOperationException` → 409 con mensaje claro. `Ai:Enabled=false` → 409 "AI no habilitada"
   con la instrucción de activación.
6. **Tests**: unitarios con Fake ILlmClient (parse OK, JSON inválido, job no existe) +
   integración con el fake inyectado por DI (generate → GET → regenerar reemplaza; disabled → 409)
   + **test live opt-in** (`OLLAMA_TESTS=1`) para la corrida real con Ollama.
7. **Frontend**: `AiInsightsCard` en el detalle de vacante — estados: vacío ("Generar insights"),
   pensando (spinner + "el modelo local está pensando…"), resultado (tags de skills, badge de
   seniority, focos), error (AI no habilitada → instrucciones), Regenerar.

### Setup local (paso manual del usuario, documentado)

```bash
# 1. Instalar Ollama para Windows: https://ollama.com/download
# 2. Descargar el modelo (una vez, ~2GB):
ollama pull llama3.2
# 3. Verificar que corre:
curl http://localhost:11434/api/tags
# 4. Activar la IA en job-service (appsettings.Development.json):
#    "Ai": { "Enabled": true, "BaseUrl": "http://localhost:11434", "Model": "llama3.2", "TimeoutSeconds": 120 }
```

### Prompt (referencia — el texto exacto vive en el worklog de la sesión de implementación)

- **System**: "Eres un asistente de reclutamiento técnico. Responde SOLO JSON válido con el
  schema: {summary: string, requiredSkills: string[], seniorityEstimate: string, interviewFocus: string[]}."
- **User**: título, departamento, descripción y requisitos de la vacante.

### Verificación de la etapa

- `dotnet build` 0 warnings + `dotnet test` completo (todo con Fake, sin Ollama requerido).
- Frontend build/test/format.
- **La corrida live con Ollama** (opt-in) es el momento "ver la IA funcionar": generar en la UI,
  observar el tiempo del modelo local, y comprobar que el resultado se persistió.

---

## Registro de decisiones futuras (cuando se ejecuten)

- E4/E5+: sus decisiones se documentarán en sus worklogs de sesión (`docs/sessions/`),
  manteniendo este documento como índice del camino.

## Cuándo extraer un `ai-service` (criterio de arquitectura, 2026-11-24)

> **ACTUALIZACIÓN 2026-11-30: criterio EJECUTADO (parcialmente).** Con 3 consumidores
> con prompts distintos (job/candidate/interview), el ai-service se consolidó como
> **gateway LLM**: `POST /api/llm/complete` + `AiServiceLlmClient` config-driven
> (`Ai:GatewayUrl`) con propagación del JWT del usuario. Los handlers y prompts no
> cambiaron — solo la línea de DI, como estaba documentado. El gateway habilita:
> routing de modelos por tarea, logging de costos, fallback de proveedores y rate
> limiting de IA (siguientes pasos naturales). Worklog: `docs/sessions/2026-11-30-ai-service-gateway.md`.

El cimiento vive en BuildingBlocks (`ILlmClient` + `AddPlatformAi` + `AddPlatformStorage`)
porque hoy es stateless y compartido sin duplicación. Se extraerá a un servicio dedicado
cuando ocurra el PRIMERO de estos triggers:

1. **E5 (embeddings/búsqueda semántica)** — la primera feature con estado propio
   (vector store + pipeline de indexación): BuildingBlocks es librería, no dueña de datos.
2. **3+ consumidores con prompts distintos** — los prompts se vuelven activo centralizado.
3. **Necesidades operativas del LLM**: rate limiting/costo, routing de modelos por tarea,
   caché de respuestas, fallbacks entre proveedores, escalado independiente.

La transición no toca consumidores: `OllamaLlmClient` se reemplaza por un
`AiServiceClient` (HTTP) en la misma línea de DI — el mismo patrón de la subida
a BuildingBlocks en la E2.
