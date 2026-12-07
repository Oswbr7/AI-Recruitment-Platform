using BuildingBlocks.Application.Common.Errors;
using CandidateService.Application.Features.Applications.Offer;
using CandidateService.Application.Features.Applications.Submit;
using CandidateService.Domain.Entities;
using CandidateService.Domain.Enums;
using CandidateService.Domain.Repositories;
using Moq;
using OfferEntity = CandidateService.Domain.Entities.Offer;

namespace CandidateService.Tests.Features.Applications;

public class SubmitApplicationHandlerTests
{
    private readonly Mock<ICandidateRepository> _candidates = new();
    private readonly Mock<IJobApplicationRepository> _applications = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private SubmitApplicationHandler CreateHandler() =>
        new(_candidates.Object, _applications.Object, _unitOfWork.Object);

    private static SubmitApplicationCommand Command() =>
        new(Guid.NewGuid(), Guid.NewGuid(), ApplicationSource.Manual, null, Guid.NewGuid(), IsManager: true);

    [Fact]
    public async Task Handle_CandidateNotFound_ReturnsNull()
    {
        _candidates.Setup(x => x.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Null(result);
        _applications.Verify(
            x => x.AddAsync(It.IsAny<JobApplication>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_ActiveApplicationAlreadyExists_ThrowsAndDoesNotPersist()
    {
        var command = Command();
        _candidates.Setup(x => x.ExistsAsync(command.CandidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _applications.Setup(x => x.ExistsActiveForCandidateAndJobAsync(
                command.CandidateId, command.JobId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateHandler().Handle(command, CancellationToken.None));

        _applications.Verify(
            x => x.AddAsync(It.IsAny<JobApplication>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_ValidCommand_PersistsAndReturnsResponse()
    {
        var command = Command();
        _candidates.Setup(x => x.ExistsAsync(command.CandidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        JobApplication? captured = null;
        _applications.Setup(x => x.AddAsync(It.IsAny<JobApplication>(), It.IsAny<CancellationToken>()))
            .Callback<JobApplication, CancellationToken>((app, _) => captured = app);

        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.NotNull(result);
        Assert.NotNull(captured);
        Assert.Equal(result!.Id, captured!.Id);
        Assert.Equal("Applied", result.Status);
        Assert.Equal(command.CandidateId, captured.CandidateId);

        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }
}

public class OfferApplicationHandlerTests
{
    private readonly Mock<IJobApplicationRepository> _applications = new();
    private readonly Mock<IOfferRepository> _offers = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ICandidateRepository> _candidates = new();
    private readonly Mock<INotificationRepository> _notifications = new();

    private OfferApplicationHandler CreateHandler() =>
        new(
            _applications.Object,
            _offers.Object,
            _unitOfWork.Object,
            _candidates.Object,
            _notifications.Object);

    private static JobApplication InterviewingApplication()
    {
        var app = JobApplication.Submit(Guid.NewGuid(), Guid.NewGuid());
        app.StartReview();
        app.MoveToInterviewing();
        return app;
    }

    [Fact]
    public async Task Handle_NotFound_ReturnsNull()
    {
        _applications.Setup(x => x.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JobApplication?)null);

        var result = await CreateHandler().Handle(
            new OfferApplicationCommand(Guid.NewGuid(), null, null, null, null), CancellationToken.None);

        Assert.Null(result);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_InterviewingApplication_OffersPersistsAndNotifiesCandidate()
    {
        var application = InterviewingApplication();
        _applications.Setup(x => x.GetByIdAsync(application.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(application);

        // El perfil del candidato ESTA vinculado a un usuario: recibe notificacion.
        var ownerId = Guid.NewGuid();
        _candidates.Setup(x => x.GetByIdAsync(application.CandidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Candidate.Create("Flujo", "Completo", "flujo@example.com", userId: ownerId));

        var result = await CreateHandler().Handle(
            new OfferApplicationCommand(application.Id, 85000m, "USD", null, "Welcome aboard!"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Offered", result!.Status);

        // La oferta se persiste con salario y default de expiracion (7 dias).
        _offers.Verify(
            x => x.AddAsync(
                It.Is<OfferEntity>(o =>
                    o.JobApplicationId == application.Id &&
                    o.SalaryAmount == 85000m &&
                    o.SalaryCurrency == "USD" &&
                    o.ExpiresAt > DateTime.UtcNow.AddDays(6) &&
                    o.Status == OfferStatus.Pending),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _applications.Verify(
            x => x.UpdateAsync(application, It.IsAny<CancellationToken>()),
            Times.Once);

        // La notificacion se agrega en la MISMA unidad de trabajo.
        _notifications.Verify(
            x => x.AddAsync(
                It.Is<Notification>(n =>
                    n.UserId == ownerId &&
                    n.ApplicationId == application.Id &&
                    n.Message.Contains("Offered")),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_ActiveOfferAlreadyExists_ThrowsConflict()
    {
        var application = InterviewingApplication();
        _applications.Setup(x => x.GetByIdAsync(application.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(application);

        _offers.Setup(x => x.GetActiveByApplicationIdAsync(application.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(OfferEntity.Create(
                application.Id, 1m, null, DateTime.UtcNow.AddDays(3), null, DateTime.UtcNow));

        await Assert.ThrowsAsync<DomainException>(() =>
            CreateHandler().Handle(
                new OfferApplicationCommand(application.Id, null, null, null, null),
                CancellationToken.None));

        // Nada se persiste.
        _offers.Verify(
            x => x.AddAsync(It.IsAny<OfferEntity>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_UnlinkedProfile_DoesNotNotify()
    {
        var application = InterviewingApplication();
        _applications.Setup(x => x.GetByIdAsync(application.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(application);

        // Perfil sin UserId vinculado: se omite la notificacion.
        _candidates.Setup(x => x.GetByIdAsync(application.CandidateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Candidate.Create("Sin", "Vinculo", "sin@example.com"));

        var result = await CreateHandler().Handle(
            new OfferApplicationCommand(application.Id, null, null, null, null), CancellationToken.None);

        Assert.NotNull(result);
        _notifications.Verify(
            x => x.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(
            x => x.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
