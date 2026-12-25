namespace FocusBatyr;

/// <summary>Reads visible facts and produces rows for one display.</summary>
public interface IProjection<T>
{
    /// <summary>Gets the cancellation token of the viewing desk.</summary>
    CancellationToken Token { get; }

    /// <summary>Observes a source for subsequent rows, including an absent slot.</summary>
    Task<Fact<TSource>?> ReadAsync<TSource>(FactKey<TSource> key);

    /// <summary>Reads the current series in order. Cite individual versions when showing rows.</summary>
    Task<IReadOnlyList<Fact<TSource>>> ReadAllAsync<TSource>(FactKey<TSource> key);

    /// <summary>Reads the selected versions in order. Each row must cite the versions it uses.</summary>
    Task<IReadOnlyList<Fact<TSource>>> ReadManyAsync<TSource>(
        FactKey<TSource> key, IReadOnlyList<FactRef> selected);

    /// <summary>Displays a row with all single reads so far and the cited series entries.</summary>
    void Show(T value, params FactRef[] sources);
}
