namespace CandidateService.Domain.Entities;

/// <summary>
/// Notificación para un usuario (destinatario = UserId de auth-service).
/// v1: solo eventos del ciclo de vida de Applications, escritos en la
/// MISMA transacción que el cambio de estado (atómico por construcción —
/// productor y consumidor viven en candidate-service). Cuando los eventos
/// crucen procesos (p.ej. interview-service), esta tabla se convierte en
/// consumer de un outbox/broker (v2 documentada).
/// </summary>
public class Notification
{
    public const string ApplicationStatusChanged = "ApplicationStatusChanged";

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public Guid? ApplicationId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public bool IsRead { get; private set; }

    public DateTime CreatedAt { get; private set; }

    private Notification() { }

    private Notification(
        Guid userId,
        Guid? applicationId,
        string type,
        string message)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        ApplicationId = applicationId;
        Type = type;
        Message = message;
        IsRead = false;
        CreatedAt = DateTime.UtcNow;
    }

    public static Notification Create(
        Guid userId,
        Guid? applicationId,
        string type,
        string message)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId is required.", nameof(userId));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Message is required.", nameof(message));

        return new Notification(userId, applicationId, type, message);
    }

    public void MarkAsRead()
    {
        IsRead = true;
    }
}
