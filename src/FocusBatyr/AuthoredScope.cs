namespace FocusBatyr;

/// <summary>A scope handle that supplies the author for named writes.</summary>
public sealed class AuthoredScope
{
    private readonly Scope _scope;
    private readonly string _author;

    internal AuthoredScope(Scope scope, string author)
    {
        _scope = scope;
        _author = author;
    }

    /// <summary>Writes a named fact to the current floor with the bound author and returns its new version's ID.</summary>
    public Task<EntryId> SetAsync<T>(Fact<T> fact, T value, CancellationToken ct = default) where T : class =>
        _scope.SetAsync(fact, value, _author, ct);

    /// <summary>Opens a direct child floor with the same author.</summary>
    public AuthoredScope Then<TFloor>(string key) where TFloor : IFloor =>
        new(_scope.Then<TFloor>(key), _author);

    /// <summary>Opens the next sequential child floor of the specified type with the same author.</summary>
    public async Task<AuthoredScope> NextAsync<TFloor>(CancellationToken ct = default) where TFloor : IFloor =>
        new(await _scope.NextAsync<TFloor>(ct), _author);

    /// <summary>Returns a handle with the same author for the chain ending at the specified floor type.</summary>
    /// <exception cref="InvalidOperationException">The floor type is absent from the chain.</exception>
    public AuthoredScope At<TFloor>() where TFloor : IFloor =>
        new(_scope.At<TFloor>(), _author);
}
