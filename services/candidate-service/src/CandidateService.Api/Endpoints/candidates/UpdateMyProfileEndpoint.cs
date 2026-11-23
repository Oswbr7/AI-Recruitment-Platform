using System.Security.Claims;
using BuildingBlocks.Application.Common.Http;
using CandidateService.Application.Features.Candidates.GetCandidates;
using CandidateService.Application.Features.Candidates.GetMyProfile;
using CandidateService.Application.Features.Candidates.Update;
using MediatR;

namespace CandidateService.Api.Endpoints.Candidates;

/// <summary>
/// Edita el perfil candidato del usuario autenticado (sub del JWT → perfil).
/// Campos ausentes conservan su valor actual. El candidato edita SOLO lo
/// suyo por construcción; la edición por id (PUT /api/candidates/{id}) es
/// vista de gestión, restringida a Admin/Recruiter.
/// </summary>
public sealed class UpdateMyProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("/api/candidates/me", Handle)
            .WithName("UpdateMyProfile")
            .WithTags("Candidates")
            .RequireAuthorization();
    }

    private static async Task<IResult> Handle(
        UpdateMyProfileRequest request,
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub")
                ?? throw new InvalidOperationException("El JWT no contiene el claim 'sub'."));

        var profile = await sender.Send(new GetMyProfileQuery(userId), cancellationToken);

        if (profile is null)
            return Results.NotFound(Result.Failure("Candidate profile not found."));

        var response = await sender.Send(
            new UpdateCandidateCommand(
                profile.Id,
                request.FirstName ?? profile.FirstName,
                request.LastName ?? profile.LastName,
                request.Email ?? profile.Email,
                request.Phone ?? profile.Phone,
                request.Location ?? profile.Location,
                request.Headline ?? profile.Headline,
                request.Summary ?? profile.Summary,
                profile.LinkedInUrl,
                profile.GithubUrl,
                profile.PortfolioUrl,
                profile.CurrentCompany,
                profile.CurrentPosition,
                profile.YearsOfExperience,
                profile.ExpectedSalary,
                profile.Currency),
            cancellationToken);

        return Results.Ok(Result<CandidateResponse>.Ok(response!, "Profile updated."));
    }
}

public sealed record UpdateMyProfileRequest(
    string? FirstName,
    string? LastName,
    string? Email,
    string? Phone,
    string? Location,
    string? Headline,
    string? Summary);
