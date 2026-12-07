using BuildingBlocks.Application.Common.Errors;

namespace CandidateService.Application.Features.Applications.Common;

/// <summary>
/// Errores de dominio de Applications/Offers (estilo unificado de la
/// plataforma: DomainException(Error) → GlobalExceptionHandler → HTTP).
/// </summary>
public static class ApplicationErrors
{
    public static readonly Error OfferAlreadyActive = new(
        "Applications.OfferAlreadyActive",
        "This application already has an active offer.",
        ErrorType.Conflict);

    public static readonly Error NotOfferOwner = new(
        "Applications.NotOfferOwner",
        "You can only respond to offers on your own applications.",
        ErrorType.Forbidden);

    public static readonly Error NotOwnApplication = new(
        "Applications.NotOwnApplication",
        "You can only act on your own applications.",
        ErrorType.Forbidden);

    public static readonly Error OfferNotFound = new(
        "Applications.OfferNotFound",
        "No offer found for this application.",
        ErrorType.NotFound);
}
