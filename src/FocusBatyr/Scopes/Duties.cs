using System.Reflection;

namespace FocusBatyr;

public abstract class Staff
{
    public abstract void Declare(Duties duties);

    public virtual void DescribeRole(RoleBuilder role)
    {
    }
}

public sealed class Duties
{
    internal List<FactDuty> Declarations { get; } = [];

    internal Duties()
    {
    }

    public FloorDuties Per<TFloor>() where TFloor : IFloor => new(this, typeof(TFloor));
}

public sealed class FloorDuties
{
    private readonly Duties _duties;
    private readonly Type _floor;

    internal FloorDuties(Duties duties, Type floor)
    {
        _duties = duties;
        _floor = floor;
    }

    public FactDuty Fact(Delegate compute) => Add(compute, asked: false);

    public FactDuty Asked(Delegate compute) => Add(compute, asked: true);

    private FactDuty Add(Delegate compute, bool asked)
    {
        var declaration = new FactDuty(_floor, compute, asked);
        _duties.Declarations.Add(declaration);
        return declaration;
    }
}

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

    public FactDuty From(string source)
    {
        _source = source;
        return this;
    }

    public FactDuty StaleAfter(TimeSpan period)
    {
        _period = period;
        return this;
    }

    public FactDuty StaleWhen<T>() => AddTrigger(typeof(T), null);

    public FactDuty StaleWhen<TStream>(string speaker) => AddTrigger(typeof(TStream), speaker);

    private FactDuty AddTrigger(Type kind, string? speaker)
    {
        _triggers.Add(new(kind, speaker));
        return this;
    }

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
