using CandidateService.Application.Features.Applications.Common;
using MediatR;

namespace CandidateService.Application.Features.Applications.Offer;

/// <summary>
/// Transición a Offered + creación de la oferta con salario/expiración/mensaje.
/// </summary>
public sealed record OfferApplicationCommand(
    Guid Id,
    decimal? SalaryAmount,
    string? SalaryCurrency,
    DateTime? ExpiresAt,
    string? Message)
    : IRequest<ApplicationResponse?>;
