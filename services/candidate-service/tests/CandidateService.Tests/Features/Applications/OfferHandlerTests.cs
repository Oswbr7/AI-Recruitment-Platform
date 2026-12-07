using BuildingBlocks.Application.Common.Errors;
using CandidateService.Application.Features.Applications.GetApplicationOffer;
using CandidateService.Application.Features.Applications.RespondToOffer;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Enums;
using CandidateService.Domain.Repositories;
using Moq;
using OfferEntity = CandidateService.Domain.Entities.Offer;

namespace CandidateService.Tests.Features.Applications;

/// <summary>
/// RespondToOffer y GetApplicationOffer: propiedad (sub→candidato), 403 del
/// no dueño, oferta inexistente y respuesta aplicada.
/// </summary>
public class RespondToOfferHandlerTests
{
    private readonly Mock<IJobApplicationRepository> _applications = new();
    private readonly Mock<ICandidateRepository> _candidates = new();
    private readonly Mock<IOfferRepository> _offers = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private static (JobApplication App, Candidate Owner, OfferEntity Pending) Fixtures()
    {
        var owner = Candidate.Create("Dueña", "Perfil", "duena@example.com", userId: Guid.NewGuid());
        var app = JobApplication.Submit(owner.Id, Guid.NewGuid());
        app.StartReview();
        app.MoveToInterviewing();
        app.Offer();
        var offer = OfferEntity.Create(
            app.Id, 70000m, null, DateTime.UtcNow.AddDays(3), null, DateTime.UtcNow);
        return (app, owner, offer);
    }

    [Fact]
    public async Task Respond_OwnerAccepts_ReturnsAccepted()
    {
        var (app, owner, offer) = Fixtures();
        _applications.Setup(x => x.GetByIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(app);
        _candidates.Setup(x => x.GetByUserIdAsync(owner.UserId!.Value, It.IsAny<CancellationToken>())).ReturnsAsync(owner);
        _offers.Setup(x => x.GetActiveByApplicationIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(offer);

        var handler = new RespondToOfferCommandHandler(
            _applications.Object, _candidates.Object, _offers.Object, _unitOfWork.Object);

        var result = await handler.Handle(
            new RespondToOfferCommand(app.Id, owner.UserId!.Value, Accept: true),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Accepted", result!.Status);
        _offers.Verify(x => x.UpdateAsync(offer, It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Respond_NotOwner_ThrowsForbidden()
    {
        var (app, owner, offer) = Fixtures();
        var stranger = Candidate.Create("Otra", "Persona", "otra@example.com", userId: Guid.NewGuid());
        _applications.Setup(x => x.GetByIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(app);
        _candidates.Setup(x => x.GetByUserIdAsync(stranger.UserId!.Value, It.IsAny<CancellationToken>())).ReturnsAsync(stranger);
        _offers.Setup(x => x.GetActiveByApplicationIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(offer);

        var handler = new RespondToOfferCommandHandler(
            _applications.Object, _candidates.Object, _offers.Object, _unitOfWork.Object);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            handler.Handle(
                new RespondToOfferCommand(app.Id, stranger.UserId!.Value, Accept: true),
                CancellationToken.None));

        Assert.Equal(ErrorType.Forbidden, ex.Error.Type);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Respond_NoActiveOffer_ThrowsNotFound()
    {
        var (app, owner, _) = Fixtures();
        _applications.Setup(x => x.GetByIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(app);
        _candidates.Setup(x => x.GetByUserIdAsync(owner.UserId!.Value, It.IsAny<CancellationToken>())).ReturnsAsync(owner);
        _offers.Setup(x => x.GetActiveByApplicationIdAsync(app.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((OfferEntity?)null);

        var handler = new RespondToOfferCommandHandler(
            _applications.Object, _candidates.Object, _offers.Object, _unitOfWork.Object);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            handler.Handle(
                new RespondToOfferCommand(app.Id, owner.UserId!.Value, Accept: false),
                CancellationToken.None));

        Assert.Equal(ErrorType.NotFound, ex.Error.Type);
    }
}

public class GetApplicationOfferHandlerTests
{
    private readonly Mock<IJobApplicationRepository> _applications = new();
    private readonly Mock<ICandidateRepository> _candidates = new();
    private readonly Mock<IOfferRepository> _offers = new();

    [Fact]
    public async Task Handle_Manager_ReturnsLatestOffer()
    {
        var appId = Guid.NewGuid();
        var offer = OfferEntity.Create(
            appId, 50000m, null, DateTime.UtcNow.AddDays(5), null, DateTime.UtcNow);
        _offers.Setup(x => x.GetLatestByApplicationIdAsync(appId, It.IsAny<CancellationToken>())).ReturnsAsync(offer);

        var handler = new GetApplicationOfferQueryHandler(
            _applications.Object, _candidates.Object, _offers.Object);

        var result = await handler.Handle(
            new GetApplicationOfferQuery(appId, Guid.NewGuid(), IsManager: true),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(appId, result!.JobApplicationId);
    }

    [Fact]
    public async Task Handle_CandidateOwner_ReturnsOffer()
    {
        var owner = Candidate.Create("Dueña", "Perfil", "duena2@example.com", userId: Guid.NewGuid());
        var app = JobApplication.Submit(owner.Id, Guid.NewGuid());
        var offer = OfferEntity.Create(
            app.Id, 1m, null, DateTime.UtcNow.AddDays(5), null, DateTime.UtcNow);
        _applications.Setup(x => x.GetByIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(app);
        _candidates.Setup(x => x.GetByUserIdAsync(owner.UserId!.Value, It.IsAny<CancellationToken>())).ReturnsAsync(owner);
        _offers.Setup(x => x.GetLatestByApplicationIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(offer);

        var handler = new GetApplicationOfferQueryHandler(
            _applications.Object, _candidates.Object, _offers.Object);

        var result = await handler.Handle(
            new GetApplicationOfferQuery(app.Id, owner.UserId!.Value, IsManager: false),
            CancellationToken.None);

        Assert.NotNull(result);
    }

    [Fact]
    public async Task Handle_CandidateNotOwner_ThrowsForbidden()
    {
        var owner = Candidate.Create("Dueña", "Perfil", "duena3@example.com", userId: Guid.NewGuid());
        var stranger = Candidate.Create("Otra", "Persona", "otra2@example.com", userId: Guid.NewGuid());
        var app = JobApplication.Submit(owner.Id, Guid.NewGuid());
        _applications.Setup(x => x.GetByIdAsync(app.Id, It.IsAny<CancellationToken>())).ReturnsAsync(app);
        _candidates.Setup(x => x.GetByUserIdAsync(stranger.UserId!.Value, It.IsAny<CancellationToken>())).ReturnsAsync(stranger);

        var handler = new GetApplicationOfferQueryHandler(
            _applications.Object, _candidates.Object, _offers.Object);

        await Assert.ThrowsAsync<DomainException>(() =>
            handler.Handle(
                new GetApplicationOfferQuery(app.Id, stranger.UserId!.Value, IsManager: false),
                CancellationToken.None));
    }
}
