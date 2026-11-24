# Sesión 2026-11-23 — IA Etapa 1: AI Insights de vacante con Ollama

> **Tipo**: Feature de IA (etapa 1 del plan `docs/ai-roadmap.md`) + cimiento LLM
> **Estado al cierre**: ✅ Backend **157/157** (114 unitarios + 43 integración) · Frontend build + 23/23 + format:check · build 0 warnings
> **Lo que falta para "verlo funcionar" en vivo**: instalar Ollama + `ollama pull llama3.2` (comandos en `docs/ai-roadmap.md` y abajo)

---

## 1. Qué se construyó

El cimiento de IA del proyecto **y** su primer feature visible:

- **`ILlmClient`** (abstracción en `Application/Abstractions/AI`): `CompleteAsync(systemPrompt, userPrompt)`. Es la costura que hace todo testeable: `FakeLlmClient` en tests, `OllamaLlmClient` en producción, OpenAI después cambiando la implementación.
- **`AiOptions`** (Options pattern + fail-fast): `Enabled` (**default false** — sin Ollama todo sigue funcionando y CI nunca depende de un LLM vivo), `BaseUrl` (localhost:11434), `Model` (llama3.2), `TimeoutSeconds` (120 — los modelos locales tardan ~30-60s).
- **`OllamaLlmClient`** (Infrastructure): POST a `/api/chat` con `format: "json"` (JSON estricto por diseño del modelo) + timeout vía `CancellationToken` enlazado. Registrado como typed HttpClient con BaseAddress desde options.
- **`JobInsight`** (aggregate, cache regenerable): {JobId único, Summary, RequiredSkills[], SeniorityEstimate, InterviewFocus[], Model, CreatedAt} — migración `AddJobInsights`. Los arrays se guardan como JSON en columnas texto (provider-agnóstico: Npgsql + InMemory).
- **CQRS + endpoints**: `POST /api/jobs/{id}/ai-insights` (genera/regenera: upsert) y `GET /api/jobs/{id}/ai-insights` (lee la cache). IA deshabilitada → 409 con instrucciones; JSON inválido del LLM → 409 con mensaje claro.
- **`AiInsightsCard`** en el detalle de vacante: estados vacío/generando("el modelo está pensando")/resultado (tags de skills, seniority, focos, modelo)/error con instrucciones + Regenerar.

### Decisión de Clean Architecture encontrada en la implementación
`IOptions<T>` (Microsoft.Extensions.Options) **no está disponible en la capa Application** — el handler recibe `AiOptions` directamente y DI lo registra como singleton del valor. Si no, Application dependería del framework de options (fuga de infraestructura hacia el centro).

### El prompt (código versionado en el handler)

- **System**: "Eres un asistente de reclutamiento técnico experto. Analizas vacantes y devuelves SOLO JSON válido (sin markdown, sin texto adicional) con EXACTAMENTE estas claves: summary (resumen en 2-3 frases), requiredSkills (array de strings), seniorityEstimate (uno de EntryLevel/Junior/MidLevel/Senior/Lead/Executive), interviewFocus (array de 3-5 temas)."
- **User**: título, departamento, ubicación, nivel requerido y descripción de la vacante.
- Parser: `System.Text.Json` estricto; falta `summary` → 409 ("devolvió JSON sin summary").

## 2. Tests (9 nuevos — todo con Fake, sin LLM vivo)

- **Unitarios (5)**: AI deshabilitada → excepción con instrucciones; vacante no existe → null; JSON válido → persiste con campos parseados; JSON inválido → 409 claro; insight existente → se reemplaza (delete+add).
- **Integración (4)**: generar → 200 con summary/skills/seniority/model + GET devuelve la cache (sin re-llamar al LLM); regenerar reemplaza; vacante no existe → 404; **AI deshabilitada → 409 con "AI" en el cuerpo** (el factory sin `Ai:Enabled` prueba el default).

## 3. Verificación

| Comando | Resultado |
|---|---|
| `dotnet build AIRecruitmentPlatform.slnx` | ✅ 0 warnings, 0 errores |
| `dotnet test` | ✅ **157/157** (114 unitarios + 43 integración) |
| `npm run build` / `test` / `format:check` | ✅ 0 errores · 23/23 · limpio |

## 4. Para verlo funcionar en vivo (tu parte)

```bash
# 1. Instalar Ollama: https://ollama.com/download (app Windows)
# 2. Descargar el modelo (una vez):
ollama pull llama3.2
# 3. Verificar:
curl http://localhost:11434/api/tags
# 4. Activar en services/job-service/src/JobService.Api/appsettings.Development.json:
#    "Ai": { "Enabled": true, "BaseUrl": "http://localhost:11434", "Model": "llama3.2", "TimeoutSeconds": 120 }
# 5. Levantar el stack (docker compose up -d --build), abrir una vacante en el
#    detalle y dar "Generate AI insights" — el primer llamado tarda ~30-60s.
```

## 5. Descubrimientos

1. **`format: "json"` de Ollama** es la feature que hace esto robusto: el modelo se compromete a JSON sintácticamente válido; el parser solo valida el schema. Sin él, cada respuesta sería una apuesta.
2. El `Enabled=false` por defecto es la decisión que permite todo lo demás: CI sin Ollama, tests deterministas, y la feature activa solo donde hay un modelo corriendo.

## 6. Qué NO se hizo (y por qué)

- **Test live contra Ollama real** — requiere el modelo instalado (tu parte, §4); los tests con Fake cubren todo el contrato.
- **Etapa 2 (skills estructuradas)**, **E3 (CV parsing)**, **E4 (matching v2 con comparativa)** — siguientes sesiones del roadmap.
- **Restricción del endpoint por rol** — generar insights es seguro para cualquier autenticado (solo lee y llama al LLM local); si se quiere limitar costos de modelo, es una decisión de política aparte.
