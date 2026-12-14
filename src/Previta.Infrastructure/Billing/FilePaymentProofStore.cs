using Previta.Application.Billing.Ports;

namespace Previta.Infrastructure.Billing;

internal sealed class FilePaymentProofStore(string storagePath) : IPaymentProofStore
{
    private readonly string _storagePath = Path.GetFullPath(storagePath);

    public async Task StoreAsync(Guid id, ReadOnlyMemory<byte> contents, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_storagePath);
        var temporaryPath = Path.Combine(_storagePath, $"{id:N}.{Guid.CreateVersion7():N}.tmp");
        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(contents, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, GetPath(id));
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public Task<Stream> OpenReadAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stream stream = new FileStream(GetPath(id), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = GetPath(id);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string GetPath(Guid id) => Path.Combine(_storagePath, $"{id:N}.proof");
}
