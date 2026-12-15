namespace FocusBatyr;

internal sealed class OperationFacts(FactOperation operation, ProviderCall? caller = null) : IFacts
{
    public async Task<T?> ReadAsync<T>(CancellationToken ct) where T : class =>
        (await ReadEntryAsync<T>(ct))?.Value;

    public async Task<Entry<T>?> ReadEntryAsync<T>(CancellationToken ct) where T : class =>
        Wrap<T>((await Read<T>(all: false, compute: false, ct)).Entries.FirstOrDefault());

    public async Task<IReadOnlyList<Entry<T>>> ReadAllAsync<T>(CancellationToken ct) where T : class =>
        Array.AsReadOnly((await Read<T>(all: true, compute: false, ct)).Entries.Select(operation.Entry<T>).ToArray());

    public async Task<T?> ResolveAsync<T>(CancellationToken ct) where T : class =>
        (T?)(await Read<T>(all: false, compute: true, ct)).Entries.FirstOrDefault()?.Value;

    public async Task<T> ResolveRequiredAsync<T>(CancellationToken ct) where T : class =>
        (await ResolveRequiredEntryAsync<T>(ct)).Value;

    public async Task<Entry<T>> ResolveRequiredEntryAsync<T>(CancellationToken ct) where T : class
    {
        var result = await Read<T>(all: false, compute: true, ct);
        return Wrap<T>(result.Entries.FirstOrDefault()) ?? throw operation.Missing(typeof(T), result.Missing!);
    }

    public Task<IReadOnlyList<Entry<T>>> GetAllAsync<T>(CancellationToken ct) where T : class =>
        ReadAllAsync<T>(ct);

    private Entry<T>? Wrap<T>(StoredEntry? entry) where T : class =>
        entry is null ? null : operation.Entry<T>(entry);

    private Task<FactResolution> Read<T>(bool all, bool compute, CancellationToken ct) =>
        operation.ReadAsync(typeof(T), all, compute, caller,
            ct.CanBeCanceled ? ct : caller?.Token ?? operation.Token);
}
