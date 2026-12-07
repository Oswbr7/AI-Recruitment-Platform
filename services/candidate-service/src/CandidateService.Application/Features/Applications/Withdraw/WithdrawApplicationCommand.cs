using CandidateService.Application.Features.Applications.Common;
using MediatR;

namespace CandidateService.Application.Features.Applications.Withdraw;

/// <summary>
/// El candidato se retira (o un manager retira en gestión). Propiedad
/// (auditoría de permisos 2026-12-01): si el caller NO es manager, la
/// aplicación debe ser SUYA (resolución sub→candidato).
/// </summary>
public sealed record WithdrawApplicationCommand(
    Guid Id,
    Guid UserId,
    bool IsManager)
    : IRequest<ApplicationResponse?>;
