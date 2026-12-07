# Cerrando un proyecto: ofertas, routing de modelos y una auditoría de permisos

> Sesión: `docs/sessions/2026-12-07-ultimos-toques-offers-routing-metricas-permisos.md`

Cuatro temas de esta sesión comparten una misma idea: **los "últimos toques"
de un proyecto son decisiones que antes se aplazaban con un "ya se hará"**.
Veremos por qué cada uno importa y las trampas técnicas de cada uno.

## 1. La entidad que completaba el dominio (Offers)

El pipeline ATS tenía un estado `Offered`… que no guardaba nada. Una máquina
de estados cuyo estado final no persiste datos es una promesa rota: la UI
mostraba "Offered" pero no había salario, expiración ni forma de que el
candidato respondiera.

Diseñar `Offer` como agregado propio (y no como columnas dentro de
`JobApplication`) deja la máquina de estados intacta: la aplicación sigue
viviendo su ciclo, y la oferta es un HECHO aparte con su propio ciclo de
vida (Pending → Accepted/Declined/Rescinded). Lección de modelado: **cuando
un "estado" empieza a pedir datos propios (salario, expiración, mensaje) y
actores distintos (el candidato responde, la empresa rescinde), es una
entidad disfrazada**.

### La trampa de la UNIQUE filtrada

"Una sola oferta activa por aplicación" suena a índice único filtrado:

```csharp
builder.HasIndex(x => x.JobApplicationId).IsUnique().HasFilter("[Status] = 'Pending'");
```

NO hacerlo aquí, y la razón es didáctica: **EF Core InMemory ignora los
filtros de índice**. La unicidad se aplicaría a TODAS las filas y una segunda
oferta histórica (tras rescindir la primera) violaría el índice en los tests
de integración. La regla "una activa por aplicación" se valida en el handler
(`GetActiveByApplicationIdAsync` → 409), el mismo patrón que ya usaba
`ExistsActiveForCandidateAndJobAsync`. Las constraints de base de datos son
la última línea de defensa; la primera es el dominio, y a veces la primera
es la única que los tests pueden ejercitar.

## 2. Routing de modelos: el gateway cumple su promesa

La consolidación del ai-service prometía "un solo punto para modelo,
reintentos, costos". El routing por tarea es la entrega de esa promesa:
`Ai:Models:{Tarea}` decide qué modelo responde cada tarea, con fallback al
modelo por defecto.

Dos decisiones de contrato valen la pena:

- **La tarea viaja como string, no como enum numérico.** Los defaults de
  serialización JSON no incluyen conversión de enums a string; mandar el
  número acoplaría el contrato a los valores del enum. El gateway hace
  `Enum.TryParse` case-insensitive y lo desconocido cae en `General` —
  **nunca un 400 por un campo de enrutamiento**: degradar a graceful es
  mejor que rechazar.
- **El routing se aplica en el último salto** (`OllamaLlmClient`), no en los
  consumidores. Así el mismo código funciona cuando el servicio habla con
  Ollama directo (desarrollo) o a través del gateway (producción), y la
  configuración vive donde se ejecuta el modelo.

## 3. Métricas de negocio: contar lo que importa

`http_server_request_duration` dice que el endpoint respondió; no dice que
el negocio avanzó. Los contadores de dominio (`applications.transitions`,
`llm.completions` con el modelo resuelto) son la versión medible del "¿está
funcionando?" — y `llm.completions` con tag `model` es literalmente el
inventario de costos de IA prometido en el roadmap.

Detalles de diseño:

- **Un Meter compartido** (`AIRecruitment.Business`): el `service.name` del
  recurso OTel ya distingue al emisor; no hace falta un meter por servicio.
- **Los handlers reciben el contador como parámetro opcional**: la DI siempre
  lo provee en producción; los tests unitarios que construyen handlers a
  mano pasan `null` y quedan desacoplados. Es un compromiso honesto entre
  inyectabilidad y ergonomía de tests.
- **`MeterListener` permite asertar incrementos reales** con sus tags, no
  solo "el servicio resuelve" — el equivalente a mockear el reloj en tests
  de tiempo.

## 4. La auditoría de permisos: 72 endpoints, una tabla de decisiones

Tres categorías, y la clave está en la tercera:

1. **Gestión** → `RequireRole(Admin, Recruiter)` explícito (~56 endpoints).
2. **Portal legítimo** → genérico: el catálogo de vacantes (el candidato
   navega y aplica) y el gateway LLM (cualquier usuario autenticado usa IA).
3. **Self-scoped** → genérico *con verificación de propiedad*: la
   autorización real no es el rol sino la resolución `sub → candidato`. Un
   rol `Candidate` en el claim NO basta: si el endpoint recibe un `candidateId`
   o `applicationId`, hay que demostrar que ese recurso es del caller.

La auditoría encontró **dos brechas reales en la categoría 3**: Submit
(cualquier candidato podía aplicar con el `candidateId` de otro) y Withdraw
(podía retirar aplicaciones ajenas). El patrón de cierre ya existía en el
código (los endpoints `/mine`): pasar `UserId` + `IsManager` al comando y
resolver la propiedad en el handler, lanzando `DomainException` con
`ErrorType.Forbidden` → 403 vía el `GlobalExceptionHandler`. Repetir el
patrón existente es siempre mejor que inventar uno nuevo.

Y el detalle operativo que cierra el círculo: `RequireAuthorization()` sin
rol era tan fácil de escribir que se escribió 72 veces. Después de la
auditoría quedan 17 genéricos — **cada uno con una razón documentada** — y
eso es la diferencia entre "autenticado" y "autorizado".
