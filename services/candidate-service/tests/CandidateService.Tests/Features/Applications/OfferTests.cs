using CandidateService.Domain.Enums;
using OfferEntity = CandidateService.Domain.Entities.Offer;

namespace CandidateService.Tests.Features.Applications;

/// <summary>
/// Offer: invariantes del ciclo de vida — creación (expiración futura, salario
/// no negativo, moneda default), respuesta única, expiración y rescisión.
/// </summary>
public class OfferTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    [Fact]
    public void Create_Valid_PendingWithDefaults()
    {
        var offer = OfferEntity.Create(
            Guid.NewGuid(), 90000m, null, Now.AddDays(7), null, Now);

        Assert.Equal(OfferStatus.Pending, offer.Status);
        Assert.Equal("USD", offer.SalaryCurrency);
        Assert.Null(offer.RespondedAt);
    }

    [Fact]
    public void Create_CurrencyNormalizesToUpper()
    {
        var offer = OfferEntity.Create(
            Guid.NewGuid(), null, " eur ", Now.AddDays(1), null, Now);

        Assert.Equal("EUR", offer.SalaryCurrency);
    }

    [Fact]
    public void Create_ExpiredAtInPast_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            OfferEntity.Create(Guid.NewGuid(), null, null, Now.AddMinutes(-1), null, Now));
    }

    [Fact]
    public void Create_NegativeSalary_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            OfferEntity.Create(Guid.NewGuid(), -1m, null, Now.AddDays(1), null, Now));
    }

    [Fact]
    public void Accept_SetsAcceptedAndRespondedAt()
    {
        var offer = OfferEntity.Create(
            Guid.NewGuid(), 1m, null, Now.AddDays(7), null, Now);

        offer.Accept(Now.AddHours(1));

        Assert.Equal(OfferStatus.Accepted, offer.Status);
        Assert.NotNull(offer.RespondedAt);
    }

    [Fact]
    public void Respond_Twice_Throws()
    {
        var offer = OfferEntity.Create(
            Guid.NewGuid(), 1m, null, Now.AddDays(7), null, Now);

        offer.Accept(Now.AddHours(1));

        Assert.Throws<InvalidOperationException>(() => offer.Decline(Now.AddHours(2)));
    }

    [Fact]
    public void Accept_AfterExpiry_Throws()
    {
        var expiresAt = Now.AddHours(1);
        var offer = OfferEntity.Create(Guid.NewGuid(), 1m, null, expiresAt, null, Now);

        Assert.Throws<InvalidOperationException>(() => offer.Accept(expiresAt.AddSeconds(1)));
    }

    [Fact]
    public void Rescind_Pending_SetsRescinded()
    {
        var offer = OfferEntity.Create(Guid.NewGuid(), 1m, null, Now.AddDays(7), null, Now);

        offer.Rescind(Now.AddHours(2));

        Assert.Equal(OfferStatus.Rescinded, offer.Status);
        Assert.NotNull(offer.RespondedAt);
    }

    [Fact]
    public void Rescind_AfterResponse_Throws()
    {
        var offer = OfferEntity.Create(Guid.NewGuid(), 1m, null, Now.AddDays(7), null, Now);
        offer.Decline(Now.AddHours(1));

        Assert.Throws<InvalidOperationException>(() => offer.Rescind(Now.AddHours(2)));
    }
}
