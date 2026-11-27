using AiService.Domain.Repositories;

namespace AiService.Infrastructure.Persistence;

public class UnitOfWork : IUnitOfWork
{
    private readonly AiServiceDbContext _context;

    public UnitOfWork(AiServiceDbContext context)
    {
        _context = context;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SaveChangesAsync(cancellationToken);
    }
}
