using Previta.Domain.Identity;

namespace Previta.Application.Identity.Ports;

/// <summary>Porta de persistência do agregado User.</summary>
public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<User?> GetByEmailAsync(EmailAddress email, CancellationToken cancellationToken);

    void Add(User user);
}
