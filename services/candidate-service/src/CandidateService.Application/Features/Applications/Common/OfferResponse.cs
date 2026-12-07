using OfferEntity = CandidateService.Domain.Entities.Offer;

namespace CandidateService.Application.Features.Applications.Common;

public sealed class OfferResponse
{
    public Guid Id { get; init; }

    public Guid JobApplicationId { get; init; }

    public decimal? SalaryAmount { get; init; }

    public string SalaryCurrency { get; init; } = string.Empty;

    public DateTime ExpiresAt { get; init; }

    public string? Message { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTime OfferedAt { get; init; }

    public DateTime? RespondedAt { get; init; }
}

public static class OfferResponseExtensions
{
    public static OfferResponse ToResponse(this OfferEntity offer) =>
        new()
        {
            Id = offer.Id,
            JobApplicationId = offer.JobApplicationId,
            SalaryAmount = offer.SalaryAmount,
            SalaryCurrency = offer.SalaryCurrency,
            ExpiresAt = offer.ExpiresAt,
            Message = offer.Message,
            Status = offer.Status.ToString(),
            OfferedAt = offer.OfferedAt,
            RespondedAt = offer.RespondedAt,
        };
}
