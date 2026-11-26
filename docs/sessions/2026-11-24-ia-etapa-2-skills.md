# Sesión 2026-11-24 — IA Etapa 2: Skills estructuradas + matching con dimensión de IA

> **Tipo**: Feature de IA (etapa 2 del plan `docs/ai-roadmap.md`) + refactor del cimiento
> **Estado al cierre**: ✅ Backend **168/168** · Frontend build + **27/27** + format:check · **LIVE verificada con Ollama** (2/2 tests, extracción real en 4.3s)

---

## 1. Qué se construyó

Las skills dejan de ser texto libre y se convierten en **dato estructurado** extraído por IA — la dimensión que el matching esperaba desde su diseño:

### Refactor previo: el cimiento sube a BuildingBlocks
Con DOS servicios necesitando IA, `ILlmClient`/`AiOptions`/`OllamaLlmClient` se movieron a BuildingBlocks + `AddPlatformAi(configuration)` (DI idéntica en ambos servicios). Es lo que "extraer después" prometía en la Etapa 1 — sin crear un sexto servicio.

### Skills en ambos lados del matching
- **`Job.Skills` y `Candidate.Skills`** (`List<string>` con `HasConversion` a JSON texto — provider-agnóstico; migraciones `AddJobSkills`/`AddCandidateSkills`) + métodos de dominio `SetSkills` (reemplazo de instancia → EF detecta el cambio).
- **Extracción con IA**: `POST /api/jobs/{id}/extract-skills` y `POST /api/candidates/{id}/extract-skills`. Handlers con prompt específico por entidad + **sanitización determinística**: trim, distinct case-insensitive, ≤50 chars, tope 20. AI deshabilitada → 409.
- **DTOs**: `JobResponse`/`CandidateResponse` exponen `skills`.

### Matching v2 (cliente, como estaba diseñado)
Nueva dimensión **skills (peso 20)**: solapamiento **Jaccard** × 20 (case-insensitive), neutral (10) si falta en algún lado. Re-pesado total a 100: location 20 / experience 20 / salary 15 / pipeline 15 / keywords 10 / skills 20. El breakdown de la página muestra las 6 dimensiones.

### Frontend
- `SkillsSection` compartida (tags + botón "Extract with AI" con estado "leyendo…").
- Detalle de vacante: skills bajo la descripción. Detalle de candidato: **reemplaza el `PlaceholderSection "Skills"`** (el "coming soon" se vuelve real).
- Extract buttons con toasts de éxito/error (409 → "IA no habilitada").

## 2. Tests

- **Unitarios (8 nuevos)**: extract handlers en ambos servicios — AI deshabilitada, no encontrado, sanitización (dedupe case-insensitive, trim, vacías fuera), **tope 20** (25 skills → 20), JSON inválido → 409.
- **Integración (2 nuevos)**: extract → persistido → GET lo devuelve, en ambos servicios (candidate con factory IA nueva).
- **Matching (4 nuevos/actualizados)**: skills máximas (Jaccard=1), sin solapamiento (0), neutral (ausentes), y **las skills cambian el ranking** (el punto de toda la etapa).
- **Live (1 nuevo, opt-in)**: extracción real con Ollama → array no vacío, tope 20 cumplido. **2/2 live** (insights + skills) en 30s.

## 3. Verificación

| Comando | Resultado |
|---|---|
| `dotnet test` | ✅ **168/168** (123 unitarios + 45 integración) |
| `npm run build` / `test` / `format:check` | ✅ 0 errores · 27/27 · limpio |
| Live Ollama (`OLLAMA_TESTS=1`) | ✅ 2/2 (extracción real: 7 skills en 4.3s) |

## 4. Descubrimientos

1. **El Fake del LLM sirvió ambos contratos** agregando la clave `skills` al JSON fijo (los parsers ignoran claves extra) — un fake, dos features.
2. **El `PlaceholderSection "Skills"` existía desde antes** como "coming soon" — la Etapa 2 lo convirtió en real, cerrando un círculo del roadmap visible.
3. **Jaccard es la medida correcta para skills**: simétrica, normalizada, y explicable ("2 de 4 skills en común").

## 5. Qué NO se hizo (y por qué)

- **Matching en backend** — sigue en cliente (E4 del roadmap: moverlo + re-ranking LLM + comparativa contra este baseline v2).
- **Skills en el seed** — la extracción en el seed requeriría Ollama corriendo; documentado como opción `SEED_AI=1` futura.
- **Edición manual de skills** — la extracción cubre el caso; la edición manual es una mejora de UI posterior.
- **E3 (CV parsing)** — siguiente etapa: `StorageOptions` + extracción de PDF/DOCX + IA estructurando el perfil completo (no solo skills).
