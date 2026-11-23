# Sesión 2026-11-23 — Notificaciones al candidato (misma transacción)

> **Tipo**: Feature (eventos del dominio, v1 same-process)
> **Estado al cierre**: ✅ Backend **144/144** · Frontend build + 23/23 + format:check en verde

---

## 1. Contexto y decisión de mecanismo

El candidato no se enteraba cuando su aplicación avanzaba (`Reviewing`, `Interviewing`, `Offered`…). La decisión clave: **todos los eventos del ciclo de vida de Applications nacen Y se consumen dentro de candidate-service** → la notificación se escribe **en la misma transacción** que el cambio de estado (atomicidad por construcción, cero infraestructura nueva, testeable sin Docker). El outbox/broker queda como v2 documentada para cuando los eventos crucen procesos (p.ej. interview-service → notificaciones).

## 2. Cambios realizados

### Backend
- **`Notification`** (dominio): {UserId destinatario, ApplicationId, Type, Message, IsRead, CreatedAt} + factory con guards + `MarkAsRead`. Constante `ApplicationStatusChanged`.
- **EF**: configuración + índice (UserId, CreatedAt) + migración `AddNotifications`; `NotificationRepository` (paged por usuario con unreadCount; `GetUnreadByUserIdAsync`).
- **`ApplicationTransitionHandlerBase`**: base de los 5 handlers de transición con `NotifyCandidateAsync` — resuelve el candidato, omite si el perfil no tiene `UserId` vinculado (correcto por diseño), agrega la notificación al mismo `UnitOfWork`.
- **Endpoints**: `GET /api/notifications/mine` (items + totalCount + **unreadCount**), `POST /{id}/read` (404 si es de otro usuario — no filtra ids ajenos), `POST /read-all`.
- **Incidente real encontrado**: `ExecuteUpdateAsync` (marcar-todas) **no lo soporta EF InMemory** → `InvalidOperationException` mapeado a 409 por el GlobalExceptionHandler. Reescrito provider-agnóstico (cargar + mutar + SaveChanges) — funciona en Npgsql e InMemory.

### Frontend
- `features/notifications/`: api, hooks (`useMyNotifications` con `refetchInterval` 30s — "push" simulado sin infraestructura), `NotificationBell` en el Navbar: badge con no-leídas, dropdown con marcar-al-leer + "Mark all read".
- `queryKeys.notifications`.

### Tests
- Unitarios: `OfferApplicationHandlerTests` actualizado a la firma nueva (4 deps) + 2 nuevos (notifica al dueño vinculado con mensaje correcto / omite perfil no vinculado). **36/36** candidate unitarios.
- Integración (4 nuevos): transición por recruiter → 1 no-leída con mensaje correcto; mark-read baja unread; read-all limpia; marcar la de OTRO usuario → 404. **20/20** candidate integración.

## 3. Verificación

`dotnet build` 0 warnings · **144/144 backend** · frontend build 0 errores + 23/23 + format:check.

## 4. Descubrimientos

1. **Provider-agnóstico por defecto**: operaciones EF v2 (ExecuteUpdate/ExecuteDelete) fallan silenciosamente en InMemory → 409 disfrazado (segunda vez que el exception handler "camouflage" una falla de infra; la primera fue el doble provider). Regla práctica registrada: en este repo, si corre en InMemory de tests, evitar APIs que InMemory no implemente.
2. El mensaje de notificación usa solo el estado ("Your application status changed to 'X'") — el frontend puede enriquecer con título de vacante usando sus propios datos.

## 5. Qué NO se hizo (y por qué)

- **Outbox + broker (RabbitMQ)** — v2 para eventos cross-service; requiere Docker para verlo correr.
- **Notificaciones a recruiters** (nueva aplicación recibida) — mismo mecanismo, sesión futura.
- **`RecentActivityFeed` global del dashboard** — requiere agregación cross-service.
- **Push real (SignalR/WebSockets)** — polling de 30s cubre la escala del proyecto.
