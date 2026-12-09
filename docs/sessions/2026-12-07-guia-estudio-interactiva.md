# Sesión 2026-12-07 (noche) — Guía de estudio interactiva

## Contexto

El usuario pidió una guía de estudio propia en HTML: explicación completa del
proyecto (módulos, comunicación, decisiones, IA, patrones) con ejemplos,
diagramas y un diagrama interactivo. Decidido: **un solo archivo
autocontenido**, en español con tecnicismos en inglés.

## Cambios realizados

- `docs/guia-estudio/index.html` (**único archivo**, ~1430 líneas, cero
  dependencias externas — CSS + JS + SVG inline, funciona con doble clic y
  offline).
- 18 secciones: cómo usarla, visión ATS, **diagrama de arquitectura
  interactivo** (10 nodos clicables con ficha: qué hace, endpoints,
  decisiones; enlaces con tooltip de qué viaja por ellos), los 6
  microservicios con sus decisiones, **máquina de estados del pipeline
  animada** (transiciones + terminales + oferta aceptar/declinar), cómo se
  comunican, **8 tarjetas «¿Por qué…?» expandibles** (Clean Architecture,
  CQRS, Minimal API, DomainException, Options fail-fast, UoW, DTO, dashboard
  en cliente, DB-per-service), seguridad (modelo de 2 capas + auditoría de
  72 endpoints), IA (puerto ILlmClient, format:"json", caché regenerable),
  las 7 features como línea de evolución, **simulación de embeddings en
  canvas** (coseno animado + SQL real pgvector), **gateway LLM paso a paso**
  (8 pasos), frontend, BuildingBlocks + observabilidad, CI/CD (con la lección
  del pipeline que nunca corre), testing (los 4 trucos documentados), línea
  temporal del proyecto (12 hitos expandibles) y glosario (23 términos).
- Interactividad (vanilla JS): panel del diagrama, steppers de estados y de
  secuencia, canvas animado con requestAnimationFrame, scrollspy con
  IntersectionObserver y buscador de secciones en el nav lateral.

## Verificación post-cambio

- Balance de tags HTML validado (parser propio): sin errores, stack vacío.
- Sintaxis JS validada con `node --check` sobre el script extraído: OK.
- Todos los anchors del nav resuelven a ids existentes (check automático).
- El HTML se abre directo en el navegador (sin servidor).

## Qué NO se hizo y por qué

- No se usó Mermaid ni CDN: romperían el modo offline y la interactividad
  fina del diagrama (SVG dibujado a mano con data-node + panel).
- No se añadió al CI ni se formateó con Prettier: es contenido didáctico en
  `docs/` (igual que los .md); la carpeta está excluida del gate por ser
  docs-only en los path filters.
