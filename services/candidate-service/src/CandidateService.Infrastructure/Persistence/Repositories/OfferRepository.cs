using CandidateService.Domain.Entities;
using CandidateService.Domain.Enums;
using CandidateService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CandidateService.Infrastructure.Persistence.Repositories;

public class OfferRepository : IOfferRepository
{
    private readonly ApplicationDbContext _context;

    public OfferRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Offer offer, CancellationToken cancellationToken)
    {
        await _context.Offers.AddAsync(offer, cancellationToken);
    }

    public async Task<Offer?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _context.Offers
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<Offer?> GetActiveByApplicationIdAsync(
        Guid jobApplicationId,
        CancellationToken cancellationToken)
    {
        return await _context.Offers
            .FirstOrDefaultAsync(
                x => x.JobApplicationId == jobApplicationId && x.Status == OfferStatus.Pending,
                cancellationToken);
    }

    public async Task<Offer?> GetLatestByApplicationIdAsync(
        Guid jobApplicationId,
        CancellationToken cancellationToken)
    {
        return await _context.Offers
            .Where(x => x.JobApplicationId == jobApplicationId)
            .OrderByDescending(x => x.OfferedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task UpdateAsync(Offer offer, CancellationToken cancellationToken)
    {
        _context.Offers.Update(offer);
        return Task.CompletedTask;
    }
}
