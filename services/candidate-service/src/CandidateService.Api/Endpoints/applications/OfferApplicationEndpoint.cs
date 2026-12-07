using CandidateService.Application.Features.Applications.Common;
using CandidateService.Application.Features.Applications.Offer;
using BuildingBlocks.Application.Common.Http;
using MediatR;

namespace CandidateService.Api.Endpoints.Applications;

public sealed class OfferApplicationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/applications/{id:guid}/offer", Handle)
            .WithName("OfferApplication")
            .WithTags("Applications")
            .RequireAuthorization(policy => policy.RequireRole("Admin", "Recruiter"));
    }

    private static async Task<IResult> Handle(
        Guid id,
        OfferApplicationRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var response = await sender.Send(
            new OfferApplicationCommand(
                id,
                request.SalaryAmount,
                request.SalaryCurrency,
                request.ExpiresAt,
                request.Message),
            cancellationToken);

        if (response is null)
            return Results.NotFound(Result.Failure("Application not found."));

        return Results.Ok(Result<ApplicationResponse>.Ok(response));
    }
}

public sealed record OfferApplicationRequest(
    decimal? SalaryAmount,
    string? SalaryCurrency,
    DateTime? ExpiresAt,
    string? Message);
