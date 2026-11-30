# Sesión 2026-11-27 — IA E5+: Generador de preguntas de entrevista

> **Tipo**: Feature de IA (commit 1 de 2 de la sesión doble)
> **Estado al cierre**: ✅ Backend **201/201** · Frontend build + 27/27 + format:check · **LIVE verificada** (generación real 39s)

---

## Qué se construyó

- **interview-service es el tercer servicio con IA** (`AddPlatformAi` — el criterio de consolidación del ai-service se acerca: 3 consumidores con prompts distintos).
- **`InterviewQuestionSet`** (dominio, cache regenerable por entrevista — patrón JobInsight) + migración `AddInterviewQuestionSets` + repositorio.
- **`POST /api/interviews/{id}/questions`** (genera/regenera) + **`GET`** (cache): el backend carga la entrevista real (título/tipo/stage/duración) y el cliente envía enriquecimiento opcional (headline+skills del candidato, título+skills de la vacante — que la vista ya tiene cargados; patrón rerank, sin inter-servicios).
- **Sanitización**: tope 10 preguntas; categorías normalizadas a Technical/Behavioral/Culture y dificultades a Easy/Medium/Hard (case-insensitive, fallback ante valores inventados por el modelo — el test cubre "Alien"→Technical y "HARD"→Hard); set vacío → 409.
- **Frontend**: `InterviewQuestionsCard` en el detalle de entrevista — generar/regenerar ("el modelo está preparando las preguntas…"), agrupadas por categoría con badges de dificultad (semáforo) y footer con el modelo usado.

## Tests (7 nuevos)

- **Unitarios (5)**: disabled, no interview, parse+normalización de categorías/dificultades, cache replace, set vacío → 409.
- **Integración (1)**: generar → cache → GET con fake LLM.
- **Live (1, opt-in)**: generación real con Ollama — verde en 39s.

## Verificación

`dotnet test` **201/201** · frontend build + 27/27 + format:check limpio.
