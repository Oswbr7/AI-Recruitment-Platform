# Sesión 2026-12-01 — Auth completo + batería de calidad (7 commits)

> **Tipo**: Features de auth (3) + calidad (4)
> **Estado al cierre**: ✅ Backend **284/284** (+69 tests en la sesión) · Frontend **40/40** (+9) · 0 warnings · Cobertura de líneas **58.2%** con gate de 50% en CI

---

## Los 7 commits

| # | Commit | Contenido |
|---|---|---|
| 1 | `88b7741` | **Unificar estilo de errores**: `DomainException(Error)` en toda la plataforma; la monada `Common.Errors.Result` retirada (era de 0-bytes el DomainException original — scaffolding muerto); GlobalExceptionHandler mapea ErrorType→status; contrato HTTP idéntico (401/409/400) |
| 2 | `455f398` | **Refresh tokens**: access 1h (antes 8h) + refresh 7d con rotación (reuso→401), hash SHA-256 persistido, `POST /refresh` + `/logout`, interceptor frontend 401→refresh→retry con single-flight |
| 3 | `f4cacad` | **Recuperación de contraseña**: `PasswordResetToken` (1 uso, 1h), forgot anti-enumeración, reset, dev-mode explícito via flag (sin depender del ambiente — lección del factory manual que rompía register→login); las páginas `/forgot-password` (era fantasma desde el LoginForm) y `/reset-password` |
| 4 | `578e2eb` | **11 validators restantes** cubiertos (candidate 5, company 3, job 1, interview 2) — cada validator del proyecto tiene tests de su contrato |
| 5 | `2859f60` | **Testing Library**: primeros tests de componentes React — `DataTable` (loading/empty/rows/prioridad) y `ProtectedRoute` (guards de token y rol) con MemoryRouter |
| 6 | `d85c746` | **Coverlet bien configurado**: `coverlet.collector` + runsettings con Include explícito (la lección del intento fallido) + script de gate; **cobertura real medida: 58.2% de líneas**, umbral 50% en CI |
| 7 | (este) | **Tests del seed**: `SeedLogic` pura (NextTransitionVerb + PlanTransitions) extraída del walker de transiciones; 15 tests en `tools/SeedDemo.Tests` |

## Hallazgos de la sesión

1. **El scaffolding muerto sigue apareciendo**: `DomainException.cs` y `ErrorCodes.cs` eran archivos de **0 bytes** desde el Epic-001 — el patrón del Bloque 1 (stubs que parecen contenido) se repite; el grep de 0-bytes sigue siendo una herramienta útil.
2. **El dev-mode por flag explícito > por ambiente**: exponer el reset token con `Auth:ExposeResetTokenInResponse` (config) en vez de `IsDevelopment()` evitó chocar con las migraciones InMemory de los tests (Development dispara auto-migración, que InMemory no soporta). Lección: features dev-only deben activarse por config, no por ambiente.
3. **Herencia sobre duplicación en factories de test**: la DevModeFactory manual rompía register→login por una diferencia sutil; heredar de la factory probada (des-sellándola) lo resolvió en una línea.
4. **`client.request(config)` > `client(config)`**: las instancias axios son callables pero los mocks no; `.request()` es la forma testeable de reintentar.

## Estado del proyecto tras la sesión

- **Auth completo**: registro (primer usuario Admin) → login (access 1h + refresh 7d con rotación) → change-password → forgot/reset con dev-mode → logout con revocación. Estilo de errores unificado en toda la plataforma.
- **Cobertura con gate real en CI**: 58.2% de líneas medidas, umbral 50% — el CI falla si la cobertura baja.
- **Pirámide completa**: 284 backend (unidad + integración + validators + lógica pura) + 40 frontend (lógica + componentes).
