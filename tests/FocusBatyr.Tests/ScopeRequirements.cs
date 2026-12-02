using Xunit;

namespace FocusBatyr.Tests;

public sealed partial class ScopeRequirements
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ScopeStore Store(Action<Duties> declare, TimeProvider? time = null) =>
        new([new Cataloger(declare)], time);

    private sealed class Cataloger(Action<Duties> declare) : Staff
    {
        public override void Declare(Duties duties) => declare(duties);
    }

    private sealed class Registrar(Action<Duties> declare) : Staff
    {
        public override void Declare(Duties duties) => declare(duties);
    }

    private sealed class Museum : IFloor;
    private sealed class Exhibit : IFloor;
    private sealed class Turn : IFloor;
    private sealed class Annex : IFloor;
    private sealed class VisitorLog : IStream<Exhibit>;
    private sealed record Label(string Text);
    private sealed record Artifact(string Material);
    private sealed record Lighting(int Level);
    private sealed record Guidebook(string Text);
    private sealed record Admission(int Seats);
    private sealed record Reply(int Number);
}
