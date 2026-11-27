# Sesión 2026-11-24 — IA Etapa 4: Re-ranking de matching con IA medido contra el baseline

> **Tipo**: Feature de IA (etapa 4 del plan `docs/ai-roadmap.md`)
> **Estado al cierre**: ✅ Backend **186/186** · Frontend build + 27/27 + format:check · **LIVE verificada** (rerank real 12.2s, ranking correcto)

---

## 1. Qué se construyó

La promesa original del proyecto cumplida de punta a punta: **IA medible contra baseline determinístico**. El matching v2 (cliente, 6 dimensiones) sigue siendo el baseline; la IA ahora re-rankea el top-N y la UI compara ambos órdenes lado a lado.

### Decisión de arquitectura clave
El endpoint vive en **candidate-service** (dueño de los perfiles reales) y el cliente **envía los datos de la vacante que ya tiene** — así se evita la primera llamada HTTP entre servicios (esa decisión queda para el ai-service de la E5, como está documentado en el criterio de extracción). El backend carga los perfiles REALES desde su BD (no confía en datos del cliente para los candidatos).

### Backend
- `RerankCandidatesCommand { Job, CandidateIds }` → `RerankResult { Items[], Model }` por candidato: `{candidateId, fullName, headline, aiRank, aiScore, reason}`.
- `GetByIdsAsync` nuevo en el repositorio (carga batch de perfiles).
- Prompt compacto: vacante (título, descripción ≤500 chars, skills, nivel, ubicación) + por candidato (id, nombre, headline, años, top-10 skills, resumen ≤150 chars). Tope 10 candidatos (contexto del modelo local).
- **Sanitización defensiva**: ids inventados por el LLM se filtran; duplicados se ignoran; scores fuera de 0-100 se anulan; **los candidatos que el LLM omite se agregan al final** ("Sin evaluación de la IA") — nunca se pierde un candidato.

### Frontend
- Botón "Re-rank top 10 with AI" en MatchingPage (estado "AI ranking… (~60s)").
- **`RerankComparison`**: tabla comparativa — AI rank, candidato, rank determinístico, **delta (↑verde/↓rojo/=)**, AI score y la razón de la IA. Botón "Back to deterministic".

## 2. El hallazgo live (prompt engineering real)

La primera corrida live: el modelo **rankeó perfectamente** (Fullstack 90 > Backend 80 > Frontend 60) pero emitió **tres claves `"ranking"` duplicadas** en vez de un array — JSON sintácticamente válido que `System.Text.Json` resuelve tomando la última clave (perdiendo 2 de 3 entradas). Los modelos locales a veces hacen esto.

**Dos defensas aplicadas**:
1. **Prompt reforzado** ("UN solo objeto con UNA única clave ranking cuyo valor es UN array… NO repitas la clave") → segunda corrida: array único, ranking correcto (Ana 100 > Maria 90 > Luis 70), 12.2s.
2. **La sanitización defensiva ya diseñada** (append-missing) degradaba con gracia incluso sin el fix — el candidato omitido no se perdía.

Lección registrada: con modelos locales pequeños, el prompt es código que se depura como código.

## 3. Tests (7 nuevos)

- **Unitarios (6)**: AI deshabilitada, lista vacía, sin candidatos encontrados (null), ranking ordenado con razones y modelo, **omisión → append al final sin perderlo**, **ids inventados filtrados**.
- **Integración (1)**: el fake LLM lee los ids del propio prompt (regex) y devuelve un ranking invertido — prueba el ciclo completo carga→prompt→parse→orden sin LLM vivo.
- **Live (curl ×2)**: ranking correcto con razones; el hallazgo del JSON duplicado y su fix.

## 4. Verificación

| Comando | Resultado |
|---|---|
| `dotnet test` | ✅ **186/186** (135 unitarios + 51 integración) |
| `npm run build` / `test` / `format:check` | ✅ 0 errores · 27/27 · limpio |
| Live Ollama (rerank real) | ✅ ranking correcto con razones en 12.2s |

## 5. Qué NO se hizo (y por qué)

- **Llamada HTTP entre servicios** (job-service ↔ candidate-service) — evitada por diseño (el cliente ya tiene la vacante); la comunicación inter-servicios llega con el ai-service de la E5.
- **Rerank de más de 10 candidatos** — límite del contexto del modelo local; paginación de rerank es feature posterior (o señal para un modelo mayor).
- **Persistir el resultado del rerank** — es una comparación efímera por diseño (el baseline persistente es el determinístico); guardar reranks históricos sería feature de análisis posterior.
- **E5 (embeddings/búsqueda semántica)** — la etapa que dispara el ai-service (criterio ya documentado en el roadmap).
