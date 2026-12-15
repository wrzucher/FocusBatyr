namespace FocusBatyr;

internal sealed class ViewFacts<TView> : IFacts<TView> where TView : IView
{
    private readonly ScopeStore? _store;
    private readonly FloorNode? _chain;
    private readonly FactOperation? _operation;
    private readonly ProviderCall? _caller;

    internal ViewFacts(ScopeStore store, FloorNode chain) => (_store, _chain) = (store, chain);

    internal ViewFacts(FactOperation operation, ProviderCall caller) => (_operation, _caller) = (operation, caller);

    public async Task<T?> ReadAsync<T>(CancellationToken ct) where T : class =>
        (await ReadEntryAsync<T>(ct))?.Value;

    public Task<Entry<T>?> ReadEntryAsync<T>(CancellationToken ct) where T : class =>
        SingleAsync<T>(compute: false, required: false, ct);

    public Task<IReadOnlyList<Entry<T>>> ReadAllAsync<T>(CancellationToken ct) where T : class =>
        AllAsync<T>(compute: false, ct);

    public async Task<T?> ResolveAsync<T>(CancellationToken ct) where T : class =>
        (await SingleAsync<T>(compute: true, required: false, ct))?.Value;

    public async Task<T> ResolveRequiredAsync<T>(CancellationToken ct) where T : class =>
        (await ResolveRequiredEntryAsync<T>(ct)).Value;

    public async Task<Entry<T>> ResolveRequiredEntryAsync<T>(CancellationToken ct) where T : class =>
        (await SingleAsync<T>(compute: true, required: true, ct))!;

    public Task<IReadOnlyList<Entry<T>>> GetAllAsync<T>(CancellationToken ct) where T : class =>
        AllAsync<T>(compute: true, ct);

    public Task<IReadOnlyList<Text>> ReadTextsAsync(CancellationToken ct) => TextsAsync(compute: false, ct);

    public Task<IReadOnlyList<Text>> ResolveTextsAsync(CancellationToken ct) => TextsAsync(compute: true, ct);

    private Task<Entry<T>?> SingleAsync<T>(bool compute, bool required, CancellationToken ct) where T : class =>
        RunAsync<Entry<T>?>(compute, ct, async (operation, episode, token) =>
        {
            var projection = operation.View(typeof(TView)).Require(typeof(T));
            var result = await operation.ProjectAsync(projection, all: false, compute, _caller, episode, token);
            if (result.Entries.Count != 0)
            {
                var shown = result.Entries[0];
                return operation.Entry(shown.Source, (T)shown.Value);
            }

            return required ? throw operation.Missing(typeof(T), result.Missing!) : null;
        });

    private Task<IReadOnlyList<Entry<T>>> AllAsync<T>(bool compute, CancellationToken ct) where T : class =>
        RunAsync<IReadOnlyList<Entry<T>>>(compute, ct, async (operation, episode, token) =>
        {
            var projection = operation.View(typeof(TView)).Require(typeof(T));
            var result = await operation.ProjectAsync(projection, all: true, compute, _caller, episode, token);
            return Array.AsReadOnly(result.Entries.Select(shown => operation.Entry(shown.Source, (T)shown.Value)).ToArray());
        });

    private Task<IReadOnlyList<Text>> TextsAsync(bool compute, CancellationToken ct) =>
        RunAsync(compute, ct, (operation, episode, token) =>
            operation.TextsAsync(typeof(TView), [], compute, _caller, episode, token));

    private Task<TResult> RunAsync<TResult>(bool compute, CancellationToken ct,
        Func<FactOperation, Episode?, CancellationToken, Task<TResult>> read)
    {
        if (_operation is not null)
        {
            return read(_operation, _caller!.Episode, ct.CanBeCanceled ? ct : _caller.Token);
        }

        return _store!.RunOperationAsync(_chain!, async operation =>
        {
            var episode = compute ? new Episode(typeof(TView)) : null;
            try
            {
                return await read(operation, episode, ct);
            }
            finally
            {
                _store.RecordEpisode(episode);
            }
        }, ct);
    }
}
