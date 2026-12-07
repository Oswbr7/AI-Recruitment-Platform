using CandidateService.Domain.Enums;

namespace CandidateService.Domain.Entities;

/// <summary>
/// Oferta sobre una aplicación en estado Offered. Completaba el pipeline ATS
/// (2026-12-01): antes la transición a Offered no persistía nada.
/// Invariantes: una sola oferta Pending por aplicación (la valida el handler
/// con ExistsActiveByApplicationIdAsync — la única restricción UNIQUE sería
/// filtrada y EF InMemory la ignoraría); no se responde una oferta que ya
/// no está Pending ni una expirada.
/// </summary>
public class Offer
{
    public const string DefaultCurrency = "USD";

    public Guid Id { get; private set; }

    public Guid JobApplicationId { get; private set; }

    public decimal? SalaryAmount { get; private set; }

    public string SalaryCurrency { get; private set; } = DefaultCurrency;

    public DateTime ExpiresAt { get; private set; }

    public string? Message { get; private set; }

    public OfferStatus Status { get; private set; }

    public DateTime OfferedAt { get; private set; }

    public DateTime? RespondedAt { get; private set; }

    private Offer() { }

    private Offer(
        Guid jobApplicationId,
        decimal? salaryAmount,
        string salaryCurrency,
        DateTime expiresAt,
        string? message)
    {
        Id = Guid.NewGuid();
        JobApplicationId = jobApplicationId;
        SalaryAmount = salaryAmount;
        SalaryCurrency = salaryCurrency;
        ExpiresAt = expiresAt;
        Message = message;
        Status = OfferStatus.Pending;
        OfferedAt = DateTime.UtcNow;
    }

    public static Offer Create(
        Guid jobApplicationId,
        decimal? salaryAmount,
        string? salaryCurrency,
        DateTime expiresAt,
        string? message,
        DateTime now)
    {
        if (jobApplicationId == Guid.Empty)
            throw new ArgumentException("JobApplicationId is required.", nameof(jobApplicationId));

        if (salaryAmount is < 0)
            throw new ArgumentException("Salary cannot be negative.", nameof(salaryAmount));

        if (expiresAt <= now)
            throw new ArgumentException("ExpiresAt must be in the future.", nameof(expiresAt));

        return new Offer(
            jobApplicationId,
            salaryAmount,
            string.IsNullOrWhiteSpace(salaryCurrency) ? DefaultCurrency : salaryCurrency.Trim().ToUpperInvariant(),
            expiresAt,
            message);
    }

    /// <summary>El candidato acepta. La aplicación sigue en Offered (es el final feliz del pipeline).</summary>
    public void Accept(DateTime now) => Respond(OfferStatus.Accepted, now);

    /// <summary>El candidato declina; la aplicación queda en Offered y la empresa decide después.</summary>
    public void Decline(DateTime now) => Respond(OfferStatus.Declined, now);

    /// <summary>La empresa retira la oferta pendiente (la aplicación pasa a Rejected aparte).</summary>
    public void Rescind(DateTime now)
    {
        if (Status != OfferStatus.Pending)
            throw new InvalidOperationException(
                $"Cannot rescind an offer in '{Status}' status. Only 'Pending' offers can.");

        Status = OfferStatus.Rescinded;
        RespondedAt = now;
    }

    private void Respond(OfferStatus to, DateTime now)
    {
        if (Status != OfferStatus.Pending)
            throw new InvalidOperationException(
                $"This offer is already '{Status}' and can no longer be responded to.");

        if (now > ExpiresAt)
            throw new InvalidOperationException(
                "This offer has expired and can no longer be responded to.");

        Status = to;
        RespondedAt = now;
    }
}
