using CandidateService.Domain.Entities;

namespace CandidateService.Domain.Repositories;

public interface IOfferRepository
{
    Task AddAsync(Offer offer, CancellationToken cancellationToken);

    Task<Offer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// La oferta activa (Pending) de una aplicación, si existe. Una sola por
    /// aplicación en vuelo (la valida el handler antes de crear — sin UNIQUE
    /// filtrado: EF InMemory ignoraría el filtro y rompería la restricción
    /// para ofertas históricas).
    /// </summary>
    Task<Offer?> GetActiveByApplicationIdAsync(Guid jobApplicationId, CancellationToken cancellationToken);

    /// <summary>La oferta más reciente de una aplicación (cualquier estado).</summary>
    Task<Offer?> GetLatestByApplicationIdAsync(Guid jobApplicationId, CancellationToken cancellationToken);

    Task UpdateAsync(Offer offer, CancellationToken cancellationToken);
}
