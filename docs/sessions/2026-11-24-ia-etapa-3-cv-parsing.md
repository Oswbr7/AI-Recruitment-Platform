# Sesión 2026-11-24 — IA Etapa 3: CV upload + parsing con IA

> **Tipo**: Feature de IA (etapa 3 del plan `docs/ai-roadmap.md`) + storage de archivos
> **Estado al cierre**: ✅ Backend **179/179** · Frontend build + 27/27 + format:check · **LIVE verificada** (parse real 14.2s)

---

## 1. Qué se construyó

El placeholder del Epic-006 (`StorageOptions`, "reserved for a future file/blob storage feature") por fin cobra vida, y la IA estructura perfiles completos desde CVs:

### Storage (BuildingBlocks)
- **`IFileStorage`** (abstracción en `BuildingBlocks.Application/Abstractions/Storage`) + **`LocalFileStorage`** (disco: `{LocalPath}/{ownerId}/{fileName}` con defensa contra path traversal) + `AddPlatformStorage` — S3/Blob quedan como providers futuros sin tocar handlers.
- `StorageOptions` reshapeado del placeholder: `Provider`, `LocalPath`, `MaxFileSizeMb`.

### CV en candidate-service
- **`Candidate.Cv*`** (FileName/ContentType/StorageKey/UploadedAt) + `AttachCv` + `ApplyCvProfile` (aplica headline/summary/experiencia/skills de la IA; **nombre y email NO se tocan** — identidad controlada por el usuario). Migración `AddCandidateCv`.
- **Extracción de texto** (`ICvTextExtractor`): PDF con **PdfPig** (el paquete correcto es `PdfPig` 0.1.16 — el ID viejo `UglyToad.PdfPig` está congelado en nuget) y DOCX con ZIP nativo (word/document.xml, tags→espacios).
- **Endpoints**: `POST /api/candidates/{id}/cv` (multipart, `DisableAntiforgery` porque la auth es JWT no cookies, validación PDF/DOCX + 10MB), `POST /{id}/cv/parse` (IA), `GET /{id}/cv` (descarga el original).
- **Parse con IA**: texto truncado a 6000 chars (contexto del modelo local), prompt estructurado {headline, summary, yearsOfExperience, skills}, sanitización de skills (tope 20, dedupe).

### Frontend
- **`CvSection`** en el detalle del candidato: upload (input file oculto), reemplazar, parsear con IA ("el modelo está leyendo el CV…"), descargar. Estados de carga con el spinner + mensaje del modelo pensando.

## 2. Tests (11 nuevos)

- **Extractor (3, en integración por la regla de referencias)**: DOCX roundtrip en memoria; **PDF generado programáticamente con xref calculado** (prueba el path real de PdfPig); formato no soportado → 409.
- **ParseCv unitarios (5)**: AI deshabilitada, sin candidato, sin CV (409 claro), parse válido aplica perfil **manteniendo identidad** (nombre/email intactos — la regla clave de la etapa), JSON inválido → 409.
- **Integración (2)**: flujo completo upload multipart → parse → perfil actualizado → download del archivo original; formato no soportado → 409. Storage aislado por factory en temp path.
- **Live (curl)**: el modelo real estructuró un CV en 14.2s (headline/summary/6 años/skills correctas).

## 3. Verificación

| Comando | Resultado |
|---|---|
| `dotnet test` | ✅ **179/179** (129 unitarios + 50 integración) |
| `npm run build` / `test` / `format:check` | ✅ 0 errores · 27/27 · limpio |
| Live Ollama (parse de CV real) | ✅ schema exacto en 14.2s |

## 4. Descubrimientos

1. **`UglyToad.PdfPig` está congelado en nuget.org** (solo 2 versiones viejas); el paquete vivo es `PdfPig`. Verificar el feed antes de fijar la versión en CPM ahorró un ciclo de NU1103.
2. **Minimal API + IFormFile exige antiforgery** por defecto en .NET 8+; con JWT Bearer (no cookies) la respuesta es `DisableAntiforgery()` — documentado en el endpoint.
3. El PDF de prueba con **xref calculado programáticamente** es la forma confiable de testear PdfPig sin fixtures binarios.

## 5. Qué NO se hizo (y por qué)

- **Providers S3/Blob** — la abstracción está; el provider local cubre dev/demo. Siguiente paso natural cuando haya deploy real.
- **Parse automático al subir** — upload y parse son pasos separados deliberadamente (el usuario decide cuándo gastar ~15-60s de modelo).
- **Multi-CV / historial de versiones** — un CV por candidato (reemplazo); versionado es feature posterior.
- **OCR para CVs escaneados** — el extractor cubre texto nativo; el mensaje de error ("¿escaneado como imagen?") guía el caso.
