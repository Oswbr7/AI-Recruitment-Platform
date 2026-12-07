using CandidateService.Application.Features.Applications.Common;
using MediatR;

namespace CandidateService.Application.Features.Applications.RespondToOffer;

/// <summary>
/// El candidato responde la oferta activa de SU aplicación. El UserId se
/// resuelve del JWT en el endpoint (jamás del body) y el handler verifica la
/// propiedad sub→candidato. No hay bypass de manager: la empresa rescinde,
/// el candidato responde.
/// </summary>
public sealed record RespondToOfferCommand(
    Guid ApplicationId,
    Guid UserId,
    bool Accept)
    : IRequest<OfferResponse?>;
