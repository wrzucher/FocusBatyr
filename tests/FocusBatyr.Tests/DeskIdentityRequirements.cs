using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DeskIdentityRequirements
{
    /// <summary>K14. Each call to `Scope.Desk` gives `Desk.Id` a new `Guid`, even for the same specialist.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Id))]
    public void Returning_to_the_same_specialist_opens_a_desk_with_a_new_id()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);

        // Act
        var first = turn.Desk(Roles.Consultant);
        var next = turn.Desk(Roles.Consultant);

        // Assert
        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(first.Id, next.Id);
    }

    /// <summary>K15. `Desk.Id` stays the same for the lifetime of the desk.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.Id))]
    public void The_desk_keeps_its_id_through_cancellation()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var desk = turn.Desk(Roles.Consultant);
        var id = desk.Id;

        // Act
        desk.Cancel();

        // Assert
        Assert.Equal(id, desk.Id);
    }
}
