using CandidateService.Application.Features.Applications.Common;
using CandidateService.Domain.Enums;
using MediatR;

namespace CandidateService.Application.Features.Applications.Submit;

/// <summary>
/// Un candidato aplica a una vacante. Propiedad (auditoría de permisos
/// 2026-12-01): si el caller NO es manager, el CandidateId del body debe ser
/// SU perfil (resolución sub→candidato); un manager (Admin/Recruiter, p.ej.
/// el SeedDemo) puede aplicar en nombre de cualquier candidato.
/// </summary>
public sealed record SubmitApplicationCommand(
    Guid CandidateId,
    Guid JobId,
    ApplicationSource? Source,
    string? CoverNote,
    Guid UserId,
    bool IsManager)
    : IRequest<ApplicationResponse?>;
