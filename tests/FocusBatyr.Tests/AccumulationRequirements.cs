using ControlBatyr.Requirements;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class AccumulationRequirements
{
    /// <summary>D9. `Scope.Accumulates` returns `true` for a fact type marked with `[Accumulates]`.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Accumulates))]
    public void An_attributed_message_accumulates()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);

        // Act
        var accumulates = turn.Accumulates(typeof(Message));

        // Assert
        Assert.True(accumulates);
    }

    /// <summary>D10. `Scope.Accumulates` returns `true` for a named fact whose `FactKey&lt;T&gt;` field is marked with `[Accumulates]`.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Accumulates))]
    public void Journal_entries_accumulate_by_their_named_key()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);

        // Act
        var accumulates = turn.Accumulates(DealerFacts.Journal);

        // Assert
        Assert.True(accumulates);
    }

    /// <summary>D11. `Scope.Accumulates` returns `true` for a fact declared with `many: true` on the current floor.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Accumulates))]
    public void A_remark_declared_with_many_true_accumulates()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Declare(DealerFacts.Remark.Name, many: true);

        // Act
        var accumulates = turn.Accumulates(DealerFacts.Remark);

        // Assert
        Assert.True(accumulates);
    }

    /// <summary>D12. `Scope.Accumulates` inherits the setting from a floor above when the local description omits `many`.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Accumulates))]
    public void A_turn_inherits_the_clients_accumulation_setting_for_remarks()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        client.Declare(DealerFacts.Remark.Name, many: true);
        var turn = client.Open(new Turn("first"));
        turn.Declare(DealerFacts.Remark.Name, seenBy: [Roles.Consultant]);

        // Act
        var accumulates = turn.Accumulates(DealerFacts.Remark);

        // Assert
        Assert.True(accumulates);
    }

    /// <summary>D13. `Scope.Accumulates` returns `false` when a local `many: false` overrides an inherited `true` setting.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Accumulates))]
    public void A_turn_can_disable_accumulation_for_messages()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Declare(nameof(Message), many: false);

        // Act
        var accumulates = turn.Accumulates(typeof(Message));

        // Assert
        Assert.False(accumulates);
    }

    /// <summary>D14. `Scope.Accumulates` returns `false` for an undescribed fact.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Accumulates))]
    public void An_undescribed_preference_does_not_accumulate()
    {
        // Arrange
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);

        // Act
        var accumulates = turn.Accumulates(typeof(Preference));

        // Assert
        Assert.False(accumulates);
    }
}
