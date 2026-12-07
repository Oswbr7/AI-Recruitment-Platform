using CandidateService.Application.Features.Applications.Common;
using MediatR;

namespace CandidateService.Application.Features.Applications.GetApplicationOffer;

/// <summary>
/// La oferta más reciente de una aplicación. Manager (Admin/Recruiter) la ve
/// siempre; un Candidate solo la de SUS aplicaciones (el handler resuelve la
/// propiedad sub→candidato con UserId).
/// </summary>
public sealed record GetApplicationOfferQuery(
    Guid ApplicationId,
    Guid UserId,
    bool IsManager)
    : IRequest<OfferResponse?>;
