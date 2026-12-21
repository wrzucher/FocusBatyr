using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class FloorRequirements
{
    /// <summary>F1. `Scope.Open` opens a root floor under the root scope and an `IFloor&lt;TParent&gt;` under its declared parent.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Floors_open_under_their_declared_parents()
    {
        // A dealer has a company, a client, and a turn.
        using var services = Dealership.BuildServices();
        var root = services.GetRequiredService<Scope>();

        // The dealer opens the floors in order.
        var company = root.Open(new Company("showroom"));
        var client = company.Open(new Client("inquiry"));
        var turn = client.Open(new Turn("first"));

        // Each floor carries its own identity.
        Assert.Equal("showroom", (await company.GetAsync<Company>())?.Value?.Key);
        Assert.Equal("inquiry", (await client.GetAsync<Client>())?.Value?.Key);
        Assert.Equal("first", (await turn.GetAsync<Turn>())?.Value?.Key);
    }

    /// <summary>F2. `Scope.Open` throws `FocusException` when asked to open a child floor under a different parent type.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public void A_turn_cannot_open_under_the_company()
    {
        // A dealer has opened the company floor.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);

        // Someone tries to open a turn before opening a client.
        var error = Assert.Throws<FocusException>(() => company.Open(new Turn("first")));

        // The error identifies the misplaced turn.
        Assert.Contains(nameof(Turn), error.Message);
    }

    /// <summary>
    /// F3. After `Scope.Open`, `Scope.GetAsync` on a descendant returns the ancestor floor itself as a fact of the floor's
    /// type, with its original key.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_turn_reads_its_client_floor_as_a_fact()
    {
        // The dealer opens a visit for a specific client.
        using var services = Dealership.BuildServices();
        var client = new Client("returning-buyer");
        var turn = Dealership.OpenCompany(services).Open(client).Open(new Turn("first"));

        // The consultant's turn reads the client identity.
        var currentClient = await turn.GetAsync<Client>();

        // The identity is the opened client, with its original key.
        Assert.Same(client, currentClient?.Value);
        Assert.Equal("returning-buyer", currentClient?.Value?.Key);
    }

    /// <summary>
    /// F4. `Scope.GetAsync` reads a fact on the current floor or an ancestor floor. An ancestor or a sibling cannot read a
    /// fact written only on the current floor.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task Facts_are_visible_on_their_floor_and_below()
    {
        // The showroom has two clients. One client has an open turn.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("buyer"));
        var neighbor = company.Open(new Client("another-buyer"));
        var turn = client.Open(new Turn("first"));

        // The client shares a preference, and the turn reads it.
        var preference = await client.Desk(Roles.Customer).PutAsync(new Preference("Electric"));
        var current = await client.GetAsync<Preference>();
        var inherited = await turn.GetAsync<Preference>();

        // The preference stays within the original client's scope.
        Assert.Equal(preference.Id, current?.Id);
        Assert.Equal(preference.Id, inherited?.Id);
        Assert.Null(await company.GetAsync<Preference>());
        Assert.Null(await neighbor.GetAsync<Preference>());
    }

    /// <summary>
    /// F5. After reopening a floor with `Scope.Open` using the same floor type and key under the same parent, a read
    /// through the reopened scope returns the fact written through the original scope.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Reopening_the_same_turn_reads_its_previous_facts()
    {
        // The consultant records an answer in a client's first turn.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        var first = client.Open(new Turn("first"));
        var answer = await first.Desk(Roles.Consultant).PutAsync(new Answer("The hatchback is available."));

        // The supervisor opens the same turn independently.
        var reopened = client.Open(new Turn("first"));
        var stored = await reopened.GetAsync<Answer>();

        // The supervisor sees the original answer.
        Assert.Equal(answer.Id, stored?.Id);
        Assert.Null(await client.Open(new Turn("second")).GetAsync<Answer>());
    }
}
