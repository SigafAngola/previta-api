namespace Previta.Application.Billing.Ports;

public interface IPaymentProofStore
{
    Task StoreAsync(Guid id, ReadOnlyMemory<byte> contents, CancellationToken cancellationToken);

    Task<Stream> OpenReadAsync(Guid id, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
