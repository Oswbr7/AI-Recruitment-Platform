# Frontend — deuda técnica vigente (revisión 2026-12-07: SOLO queda lo intencional)

> Reescrito tras los Bloques 1 y 2 (2026-11-02). El documento original (2026-07-23)
> listaba archivos vacíos y duplicados que ya fueron eliminados o conectados —
> ver "Resuelto" abajo. Segunda pasada 2026-11-06 (batería de deuda): se
> corrigieron entradas falsas y se resolvieron los items mecánicos.

## Resuelto (no acción requerida)

| Hallazgo original | Estado |
|---|---|
| Archivos vacíos/huérfanos en `shared/components` | ✅ Eliminados en Bloque 1 (18 archivos + carpeta `@/`) |
| `EmptyState`/`Loading` duplicados sin uso | ✅ Conectados al `DataTable` en Bloque 2 |
| 5 clientes Axios copiados | ✅ Unificados en `createApiClient` (Bloque 2) |
| `UiShowcasePage` en rutas de producción | ✅ Dev-only + lazy (Bloque 2) |
| `shadcn` como dependencia runtime | ✅ Movido a devDependencies (batería 2026-11-06) |
| Sin script `typecheck` / `engines.node` | ✅ `"typecheck": "tsc -b"` + `engines.node >= 24` (batería) |
| Password registro min 6 (backend 8... inversa) | ✅ Alineado a **min 8 en ambos lados** (batería) |
| `Sidebar.menu` legacy duplicado sin uso | ✅ Export eliminado; el menú real es `shared/constants/navigation.ts` (batería) |
| Sin Prettier / script `format` | ✅ Prettier instalado (`.prettierrc`: tabWidth 4, doble quote, printWidth 100), `.prettierignore` excluye `src/components/ui` (shadcn generado), scripts `format`/`format:check` + gate en CI (2026-11-06) |

## Corrección de entradas falsas (batería 2026-11-06)

- ~~`ExistsByTaxIdAsync` sin uso~~ — **falso positivo**: lo consumen
  `CreateCompanyValidator` y `UpdateCompanyValidator` (validación FluentValidation,
  arquitectura correcta). Se retira de la deuda.

## Pendiente (verificado 2026-12-07) — solo queda lo intencional

- **`PlaceholderSection.tsx`** — **intencional**: secciones "coming soon" en
  vistas de detalle (Skills/Experience/Education del candidato, Recruiters de
  empresa). No es deuda; es roadmap visible. Volverá a evaluarse cuando existan
  esas features.

## Resuelto en el cierre 2026-12-07 (broche de oro)

| Item | Estado |
|---|---|
| Barrels incompletos (`form/index.ts`) | ✅ Barrel completo (los 6 componentes); los imports directos existentes son válidos |
| `entity/` "sin uso" | ✅ **Entrada obsoleta**: 10 consumidores reales (EntitySheet en JobSheet, OfferSheet, CandidateForm, CompanyForm…) |
| oxlint type-aware | ✅ **Descartado explícitamente** (costo/beneficio malo al cierre; Prettier cubre formato, 2 reglas React cubren lo crítico) |
| `SessionService` | ✅ Eliminado: los 3 consumidores usan `useAuthStore` directo (`currentUserId` lee `user.id` del store, sin decodificar JWT); código legacy comentado borrado |
| Tests de componentes | ✅ Resuelto 2026-12-01 (Testing Library: DataTable + ProtectedRoute) |
| Bundle de 1.3 MB | ✅ Code-splitting por ruta (React.lazy en AppRouter) + `react-vendor` manualChunk: entry 102 kB + vendor 229 kB, páginas bajo demanda (la más pesada, Dashboard con Recharts, solo carga al entrar) |

> Nota: los warnings CS8618 del backend (antes listados aquí) se resolvieron el
> 2026-11-06 (`= string.Empty` en las props no-nulables de las 6 entidades) —
> el build del backend está en **0 warnings**.
