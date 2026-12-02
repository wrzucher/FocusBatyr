using System.Reflection;

namespace FocusBatyr;

/// <summary>A staff member that declares the facts it authors and can describe the role its projection-taking duties see. Computed entries use the staff member's type name as author.</summary>
public abstract class Staff
{
    /// <summary>Declares the duties this staff member authors. The store calls this during registration.</summary>
    public abstract void Declare(Duties duties);

    /// <summary>Describes the instruction, lenses and answer fields for this staff member's role during registration. The default leaves the member without a role.</summary>
    public virtual void DescribeRole(RoleBuilder role)
    {
    }
}

/// <summary>Collects the duties declared by one staff member during store registration.</summary>
public sealed class Duties
{
    internal List<FactDuty> Declarations { get; } = [];

    internal Duties()
    {
    }

    /// <summary>Selects the floor type on which subsequent duties write their computed facts and reuse fresh versions.</summary>
    public FloorDuties Per<TFloor>() where TFloor : IFloor => new(this, typeof(TFloor));
}

/// <summary>Declares automatic and asked duties on a selected floor type.</summary>
public sealed class FloorDuties
{
    private readonly Duties _duties;
    private readonly Type _floor;

    internal FloorDuties(Duties duties, Type floor)
    {
        _duties = duties;
        _floor = floor;
    }

    /// <summary>Declares an automatic duty whose return type or awaited result type determines its fact kind. The store resolves fact inputs before invoking the delegate and supplies scope, cancellation token and projection parameters when requested.</summary>
    /// <param name="compute">The delegate that produces the fact. A missing required input delays the duty until a later lookup, a missing optional input arrives as null, and an optional input of the result kind receives its previous version if available.</param>
    public FactDuty Fact(Delegate compute) => Add(compute, asked: false);

    /// <summary>Declares a duty that computes only when explicitly asked through <see cref="Scope.AskAsync{T}"/>. Ordinary fact reads can still use an existing version.</summary>
    /// <param name="compute">The delegate that produces the fact, with the same input and result rules as an automatic duty.</param>
    public FactDuty Asked(Delegate compute) => Add(compute, asked: true);

    private FactDuty Add(Delegate compute, bool asked)
    {
        var declaration = new FactDuty(_floor, compute, asked);
        _duties.Declarations.Add(declaration);
        return declaration;
    }
}

/// <summary>Configures the source, staleness and confirmation of a declared duty. Automatic resolution checks freshness at most once per turn and hides the previous version on the duty's floor when the duty returns null or a required input is missing.</summary>
public sealed class FactDuty
{
    private readonly Type _floor;
    private readonly Delegate _compute;
    private readonly bool _asked;
    private readonly List<StaleTrigger> _triggers = [];
    private string? _source;
    private TimeSpan? _period;
    private Delegate? _check;

    internal FactDuty(Type floor, Delegate compute, bool asked)
    {
        _floor = floor;
        _compute = compute;
        _asked = asked;
    }

    /// <summary>Sets the source recorded on fact versions computed by this duty.</summary>
    public FactDuty From(string source)
    {
        _source = source;
        return this;
    }

    /// <summary>Makes a version stale once more than the specified period has elapsed since computation or confirmation, measured by the store's clock.</summary>
    public FactDuty StaleAfter(TimeSpan period)
    {
        _period = period;
        return this;
    }

    /// <summary>Makes a version stale when a newer fact of the specified kind or line of the specified stream is recorded on the duty's floor or an ancestor. A known trigger floor outside that chain causes an error at the freshness check.</summary>
    public FactDuty StaleWhen<T>() => AddTrigger(typeof(T), null);

    /// <summary>Makes a version stale after a newer line by the exact speaker on the duty's floor or an ancestor. A known trigger floor outside that chain causes an error at the freshness check.</summary>
    public FactDuty StaleWhen<TStream>(string speaker) => AddTrigger(typeof(TStream), speaker);

    private FactDuty AddTrigger(Type kind, string? speaker)
    {
        _triggers.Add(new(kind, speaker));
        return this;
    }

    /// <summary>Checks a stale version before recomputing it. A true result records a confirmation and keeps the version fresh.</summary>
    /// <param name="check">A delegate returning a Boolean directly or asynchronously. A non-Boolean result or a projection parameter is an error at store creation.</param>
    public FactDuty ConfirmWith(Delegate check)
    {
        _check = check;
        return this;
    }

    internal Duty Build(string author, RoleDefinition? role)
    {
        var compute = new Handler(_compute);
        var kind = compute.ResultType;
        var context = $"Author {author}, kind {kind.Name}, floor {_floor.Name}";
        if (kind.IsValueType || kind == typeof(Task) || kind == typeof(void))
        {
            throw new InvalidOperationException($"{context}: the duty must return a fact.");
        }

        if (compute.Inputs.Any(input => input.Type == kind && !input.Optional))
        {
            throw new InvalidOperationException($"{context}: the previous {kind.Name} must be optional.");
        }

        var check = _check is null ? null : new Handler(_check);
        if (check is not null && check.ResultType != typeof(bool))
        {
            throw new InvalidOperationException($"{context}: confirmation must return a Boolean.");
        }

        if (check is { NeedsProjection: true })
        {
            throw new InvalidOperationException($"{context}: confirmation cannot take a Projection.");
        }

        var dutyRole = compute.NeedsProjection ? role : null;
        var answer = dutyRole?.AnswerFor(kind) ?? [];
        return new(kind, _floor, author, compute, _asked, _source, _period, [.. _triggers], check, dutyRole, answer);
    }
}

internal sealed record Duty(
    Type Kind,
    Type Floor,
    string Author,
    Handler Compute,
    bool Asked,
    string? Source,
    TimeSpan? Period,
    StaleTrigger[] Triggers,
    Handler? Check,
    RoleDefinition? Role,
    IReadOnlyList<AnswerField> Answer)
{
    internal IEnumerable<Handler> Handlers => Check is null ? [Compute] : [Compute, Check];
}

internal sealed record StaleTrigger(Type Kind, string? Speaker);

internal sealed record Input(Type Type, bool Optional)
{
    internal bool IsFact => Type != typeof(Scope) && Type != typeof(CancellationToken) && Type != typeof(Projection);
}

internal sealed class Handler
{
    private readonly Delegate _delegate;
    private readonly Type _returnType;

    internal Handler(Delegate handler)
    {
        _delegate = handler;
        _returnType = handler.Method.ReturnType;
        ResultType = _returnType.IsGenericType &&
            (_returnType.GetGenericTypeDefinition() == typeof(Task<>) ||
             _returnType.GetGenericTypeDefinition() == typeof(ValueTask<>))
            ? _returnType.GetGenericArguments()[0]
            : _returnType;

        var signature = handler.GetType().GetMethod("Invoke")!.GetParameters();
        var methodParameters = handler.Method.GetParameters();
        var offset = methodParameters.Length - signature.Length;
        var nullability = new NullabilityInfoContext();
        Inputs = signature.Select((parameter, index) =>
        {
            var annotation = offset >= 0 && methodParameters[index + offset].ParameterType == parameter.ParameterType
                ? methodParameters[index + offset]
                : parameter;
            return new Input(parameter.ParameterType, nullability.Create(annotation).ReadState == NullabilityState.Nullable);
        }).ToArray();
    }

    internal Type ResultType { get; }
    internal Input[] Inputs { get; }
    internal bool NeedsProjection => Inputs.Any(input => input.Type == typeof(Projection));

    internal async Task<object?> RunAsync(object?[] arguments)
    {
        var result = _delegate.DynamicInvoke(arguments);
        if (result is not null && _returnType != ResultType)
        {
            var task = result as Task ?? (Task)_returnType.GetMethod(nameof(ValueTask<int>.AsTask))!.Invoke(result, null)!;
            await task;
            return task.GetType().GetProperty("Result")!.GetValue(task);
        }

        return result;
    }
}
