using System.Reflection;

namespace FocusBatyr;

/// <summary>Describes what a staff member's role sees when its duty receives a projection.</summary>
public sealed class RoleBuilder
{
    private string? _source;
    private string? _instruction;
    private readonly List<FactLens> _lenses = [];
    private readonly List<StreamLens> _streams = [];
    private readonly Dictionary<string, string> _fields = new(StringComparer.Ordinal);

    internal RoleBuilder()
    {
    }

    /// <summary>Sets the role's recorded source URI, which defaults to a URI derived from the staff member's type name.</summary>
    public RoleBuilder Source(string uri)
    {
        _source = uri;
        return this;
    }

    /// <summary>Sets the instruction text supplied to the role, which defaults to empty text.</summary>
    public RoleBuilder Instruction(string text)
    {
        _instruction = text;
        return this;
    }

    /// <summary>Shows the newest visible fact of the kind as a context card, without computing or refreshing it. Empty or whitespace-only renderings produce no card.</summary>
    public RoleBuilder Lens<T>(string title, Func<T, string?> render) =>
        AddLens(title, render, inInstruction: false);

    /// <summary>Shows the newest visible fact of the kind as an instruction card, without computing or refreshing it. Empty or whitespace-only renderings produce no card.</summary>
    public RoleBuilder LensInInstruction<T>(string title, Func<T, string?> render) =>
        AddLens(title, render, inInstruction: true);

    private RoleBuilder AddLens<T>(string title, Func<T, string?> render, bool inInstruction)
    {
        _lenses.Add(new(typeof(T), title, value => render((T)value), inInstruction));
        return this;
    }

    /// <summary>Adds a lens that shows recorded stream lines in order and positions each speaker according to its configuration.</summary>
    public RoleBuilder Stream<TStream>(Action<StreamLensBuilder> configure)
    {
        var builder = new StreamLensBuilder();
        configure(builder);
        _streams.Add(builder.Build(typeof(TStream)));
        return this;
    }

    /// <summary>Describes a result property in the projection's answer fields. Store creation requires a nonblank description for each public readable instance property excluding indexers, and rejects unmatched descriptions.</summary>
    /// <param name="name">The case-sensitive property name.</param>
    /// <param name="description">The text supplied to the role for that answer property.</param>
    public RoleBuilder Field(string name, string description)
    {
        _fields[name] = description;
        return this;
    }

    internal RoleDefinition? Build(string author)
    {
        if (_source is null && _instruction is null && _lenses.Count == 0 && _streams.Count == 0 && _fields.Count == 0)
        {
            return null;
        }

        return new(author, _source ?? $"staff://{author}", _instruction ?? "", [.. _lenses], [.. _streams], new(_fields));
    }
}

/// <summary>Sets how a stream lens positions speakers in the role's projection. Speakers without a position are hidden by default.</summary>
public sealed class StreamLensBuilder
{
    private readonly Dictionary<string, ActorPosition> _actors = new(StringComparer.Ordinal);
    private ActorPosition _others = ActorPosition.Hidden;

    internal StreamLensBuilder()
    {
    }

    /// <summary>Assigns a position to an exact, case-sensitive speaker name. A hidden position omits that speaker's lines.</summary>
    public StreamLensBuilder Actor(string speaker, ActorPosition position)
    {
        _actors[speaker] = position;
        return this;
    }

    /// <summary>Sets the position for speakers without an explicit assignment, overriding the default hidden position.</summary>
    public StreamLensBuilder Others(ActorPosition position)
    {
        _others = position;
        return this;
    }

    internal StreamLens Build(Type stream) => new(stream, new(_actors), _others);
}

internal sealed record FactLens(Type Kind, string Title, Func<object, string?> Render, bool InInstruction);

internal sealed record StreamLens(Type Stream, Dictionary<string, ActorPosition> Actors, ActorPosition Others)
{
    internal ActorPosition Position(string speaker) => Actors.GetValueOrDefault(speaker, Others);
}

internal sealed record RoleDefinition(string Name, string Source, string Instruction, FactLens[] Lenses,
    StreamLens[] Streams, Dictionary<string, string> Fields)
{
    internal IReadOnlyList<AnswerField> AnswerFor(Type kind)
    {
        var properties = kind.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0)
            .Select(property => property.Name)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var answer = new List<AnswerField>();
        foreach (var property in properties)
        {
            if (!Fields.TryGetValue(property, out var description) || string.IsNullOrWhiteSpace(description))
            {
                throw new InvalidOperationException($"Role {Name} has no description for answer property {kind.Name}.{property}.");
            }

            answer.Add(new(property, description));
        }

        foreach (var field in Fields.Keys.Except(properties, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"Role {Name} describes missing answer property {kind.Name}.{field}.");
        }

        return answer.AsReadOnly();
    }
}
