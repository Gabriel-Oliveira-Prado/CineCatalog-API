using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly CineCatalogDbContext _context;

    public UserRepository(CineCatalogDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetByIdAsync(Guid id) => await _context.Users.FindAsync(id);

    public Task<bool> IsNameTakenAsync(string name, Guid? exceptId)
    {
        var key = name.Trim().ToUpperInvariant();
        return _context.Users.AnyAsync(u => u.NameKey == key && (!exceptId.HasValue || u.Id != exceptId));
    }

    public async Task<User?> GetByEmailAsync(EmailAddress email)
    {
        return await _context.Users.FirstOrDefaultAsync(user => user.Email == email);
    }

    public async Task<User?> GetBySessionTokenHashAsync(string tokenHash)
    {
        return await _context.Users.SingleOrDefaultAsync(user => user.SessionTokenHash == tokenHash);
    }

    public async Task AddAsync(User user) => await _context.Users.AddAsync(user);

    public void Remove(User user)
    {
        // As relações de entrada saem na mesma transação que a conta.
        _context.RemoveRange(_context.Set<Follow>().Where(f => f.AuthorId == user.Id));
        _context.RemoveRange(_context.Set<ReviewReport>().Where(r => r.ReporterId == user.Id));
        _context.RemoveRange(_context.Set<ReviewReply>().Where(r => r.AuthorId == user.Id));
        foreach (var reply in _context.Set<ReviewReply>().Where(r => r.MentionId == user.Id)) reply.ClearMention();
        foreach (var review in _context.Reviews.Where(r => r.MentionId == user.Id)) review.SetMention(null);
        _context.Users.Remove(user);
    }
}
