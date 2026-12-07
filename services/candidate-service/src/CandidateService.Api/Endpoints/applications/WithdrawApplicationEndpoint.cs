using System.Security.Claims;
using CandidateService.Application.Features.Applications.Common;
using CandidateService.Application.Features.Applications.Withdraw;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace CandidateService.Api.Endpoints.Applications;

public sealed class WithdrawApplicationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/applications/{id:guid}/withdraw", Handle)
            .WithName("WithdrawApplication")
            .WithTags("Applications")
            .RequireAuthorization();
    }

    private static async Task<IResult> Handle(
        Guid id,
        ClaimsPrincipal principal,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub")
                ?? throw new InvalidOperationException("El JWT no contiene el claim 'sub'."));

        var isManager = principal.IsInRole("Admin") || principal.IsInRole("Recruiter");

        var response = await sender.Send(
            new WithdrawApplicationCommand(id, userId, isManager),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Application not found."));

        return Results.Ok(Result<ApplicationResponse>.Ok(response));
    }
}
