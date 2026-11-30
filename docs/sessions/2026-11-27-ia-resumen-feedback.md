# Sesión 2026-11-27 — IA E5+: Resumen de feedback por candidato

> **Tipo**: Feature de IA (commit 2 de 2 de la sesión doble)
> **Estado al cierre**: ✅ Backend **208/208** · Frontend build + 27/27 + format:check · **LIVE verificada** (resumen real 13s)

---

## Qué se construyó

- **`CandidateFeedbackSummary`** (dominio, cache regenerable por candidato) + migración + repositorio.
- **`IInterviewFeedbackRepository.GetByCandidateIdAsync`** — join Interview→Feedback: TODOS los feedbacks del candidato a través de sus entrevistas.
- **`POST /api/candidates/{candidateId}/feedback-summary`** (genera/regenera; 409 si no hay feedbacks) + **`GET`** (cache).
- **Prompt agregador**: scores (1-5) + comentarios + recomendación por entrevista → `{summary, strengths[], concerns[], overallRecommendation}` con la instrucción clave "basa la recomendación en el conjunto completo de evidencia, no en un solo feedback". `overallRecommendation` normalizada contra el enum `Recommendation` (fallback Neutral ante valores inventados — el test cubre "MaybeHire"→Neutral).
- **Frontend**: `FeedbackSummaryCard` en el detalle del candidato — resumen ejecutivo con badge de recomendación (semáforo de 5 niveles), fortalezas/preocupaciones en dos columnas, footer con feedbackCount + modelo.

## Tests (8 nuevos)

- **Unitarios (5)**: disabled, sin feedbacks → 409 claro, parse + recomendación normalizada (case-insensitive), fallback Neutral ante recomendación inventada, cache replace.
- **Integración (2)**: feedback real → generar → cache → GET; sin feedbacks → 409.
- **Live (curl)**: el modelo agregó 2 feedbacks reales y detectó la preocupación correcta del texto (optimización de queries PostgreSQL) con recomendación Hire — 13s.

## Verificación

`dotnet test` **208/208** · frontend build + 27/27 + format:check limpio.

## Estado de la sesión doble

| Commit | Feature | Tests |
|---|---|---|
| `06c83d0` | Generador de preguntas de entrevista | 7 nuevos |
| (este) | Resumen de feedback por candidato | 8 nuevos |
