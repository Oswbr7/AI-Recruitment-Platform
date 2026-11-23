# Sesión 2026-11-23 — Edición de perfil de candidato

> **Tipo**: Feature + cierre de brecha de seguridad
> **Estado al cierre**: ✅ Backend **148/148** · Frontend build + 23/23 + format:check en verde · build 0 warnings

---

## 1. Contexto y hallazgo

La tarjeta de perfil en "Mis aplicaciones" era de solo lectura. Al planear, se verificó el endpoint de edición existente y apareció **otra brecha paralela**: `PUT /api/candidates/{id}` tenía `RequireAuthorization()` genérico — cualquier autenticado podía editar cualquier candidato. Mismo patrón ya cerrado en `GET /api/users` (batería) y `GET /api/applications` (mis aplicaciones).

## 2. Cambios realizados

### Backend
- **`PUT /api/candidates/me`**: resuelve `sub → candidato` (404 si no existe) y **reutiliza el slice `UpdateCandidate` existente** con el id resuelto — cero código de dominio nuevo; el endpoint solo adapta identidad. Campos ausentes en el body **conservan su valor actual** (merge hecho en el endpoint con los datos del perfil, no en el cliente).
- **`PUT /api/candidates/{id}` → `RequireRole("Admin", "Recruiter")`** (edición por id = vista de gestión, espejo de las dos decisiones anteriores).
- **Tests de integración (4 nuevos)**: PUT /me edita lo propio y preserva campos ausentes; PUT /me sin perfil → 404; Candidate en PUT /{otroId} → 403; Recruiter en PUT /{id} → 200 con cambio persistido.

### Frontend
- `myProfileApi.updateMine` (PUT /candidates/me) + `useUpdateMyProfile` (invalida `candidates.me`).
- **`EditMyProfileForm`**: RHF + Zod, precargado desde el perfil (todos los campos editables incluidos phone/location/headline/summary).
- `MyApplicationsPage`: botón "Edit" en la tarjeta de perfil → formulario inline (toggle `editing`), guardar → toast + volver a la tarjeta. La tarjeta ahora muestra también Location.

## 3. Verificación

| Comando | Resultado |
|---|---|
| `dotnet build AIRecruitmentPlatform.slnx` | ✅ 0 warnings, 0 errores |
| `dotnet test` | ✅ **148/148** (24/24 candidate integración) |
| `npm run build` / `test` / `format:check` | ✅ 0 errores · 23/23 · limpio |

## 4. Descubrimientos

1. **Tercera brecha del mismo tipo cerrada** (GET /users → GET /applications → PUT /candidates): el patrón "autenticado ≠ autorizado" sigue apareciendo donde nadie revisó con lentes de roles. Regla práctica registrada: cualquier endpoint con `RequireAuthorization()` genérico que toque datos de terceros merece audit de `RequireRole`.
2. El endpoint /me como **adaptador de identidad sobre slices existentes** (sin nuevo dominio) es el patrón más barato para operaciones "propias": sub → entidad → comando existente.

## 5. Qué NO se hizo (y por qué)

- **Edición de los campos extendidos** (links, experiencia, salario esperado) desde /me — el formulario cubre los campos del perfil básico; el resto sigue disponible para recruiters por PUT /{id}.
- **Auditoría sistemática de los endpoints restantes con RequireAuthorization() genérico** — queda como deuda de seguridad registrada (la regla práctica del §4 la pesca).
