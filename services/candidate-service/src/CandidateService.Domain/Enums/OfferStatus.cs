namespace CandidateService.Domain.Enums;

/// <summary>
/// Ciclo de vida de una oferta sobre una aplicación: pendiente de respuesta
/// del candidato → aceptada/declinada (por el candidato) o rescindida (por
/// la empresa, que entonces suele Reject la aplicación).
/// </summary>
public enum OfferStatus
{
    Pending = 0,
    Accepted = 1,
    Declined = 2,
    Rescinded = 3,
}
