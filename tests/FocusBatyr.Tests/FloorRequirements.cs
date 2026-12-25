using System.Reflection;
using System.Reflection.Emit;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class FloorRequirements
{
    /// <summary>
    /// F1. `Scope.Open` opens a root floor under the root scope and an `IFloor&lt;TParent&gt;` under its declared
    /// parent.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public async Task Floors_open_under_their_declared_parents()
    {
        // A dealer has a company, a client, and a turn.
        using var services = Dealership.BuildServices();
        var root = services.GetRequiredService<Scope>();

        // The dealer opens the floors in order and records the first reply.
        var company = root.Open(new Company("showroom"));
        var client = company.Open(new Client("inquiry"));
        var turn = client.Open(new Turn("first"));
        var reply = await turn.Desk(Roles.Consultant).PutAsync(new Answer("The showroom opens at nine."));

        // The reply is on the opened turn.
        Assert.Equal(reply.Id, (await turn.GetAsync<Answer>())?.Id);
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

    /// <summary>
    /// F6. `ScopeAddress.Floors` lists the short floor names and keys from the top floor down.
    /// `ScopeAddress.ToString` gives the canonical address using those names and keys.
    /// </summary>
    [FactAttribute]
    [Requirement<ScopeAddress>(nameof(ScopeAddress.Floors))]
    public async Task The_address_uses_short_names_and_keys_from_top_to_bottom()
    {
        // The dealership opens a client file with a separator in its key.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var client = Dealership.OpenCompany(services).Open(new Client("buyer/returning"));

        // The manager records the client's preference.
        await client.Desk(Roles.Manager).PutAsync(new Preference("Blue"));

        // The store gets the same address components the dealership opened.
        var address = Assert.Single(store.Saves).Floor;
        Assert.Equal(new[] { new FloorAddress("Company", "showroom"), new FloorAddress("Client", "buyer/returning") }, address.Floors);
        Assert.Equal("Company:showroom/Client:buyer%2Freturning", address.ToString());
    }

    /// <summary>
    /// F7. `AddFocusBatyr` rejects floor types with duplicate short names so that their `Scope.Open` addresses are
    /// unambiguous.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Open))]
    public void Registration_rejects_floor_types_with_the_same_short_name()
    {
        // An extension defines a client floor whose namespace differs from the showroom's client.
        var extension = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("ShowroomExtension"), AssemblyBuilderAccess.Run);
        var type = extension.DefineDynamicModule("Floors").DefineType("Extension.Client", TypeAttributes.Public);
        type.AddInterfaceImplementation(typeof(IFloor));
        var key = type.DefineMethod("get_Key", MethodAttributes.Public | MethodAttributes.Virtual, typeof(string), Type.EmptyTypes);
        var body = key.GetILGenerator();
        body.Emit(OpCodes.Ldstr, "extension");
        body.Emit(OpCodes.Ret);
        type.DefineMethodOverride(key, typeof(IFloor).GetProperty(nameof(IFloor.Key))!.GetMethod!);
        type.CreateType();

        // The dealership tries to register both floor types.
        var error = Assert.Throws<FocusException>(() =>
            new ServiceCollection().AddFocusBatyr(typeof(Dealership).Assembly, extension));

        // The conflict identifies the short name.
        Assert.Contains(nameof(Client), error.Message);
    }

    /// <summary>
    /// F8. `Scope.GetAsync` returns null for an absent floor type. `Desk.PutAsync` rejects an `IFloor` value with
    /// `FocusException` and saves nothing.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task Floor_values_are_absent_and_cannot_be_saved_as_facts()
    {
        // The dealership has opened a turn for one client.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);

        // The consultant looks up the client and tries to write a floor value through an object key.
        var read = await turn.GetAsync<Client>();
        await Assert.ThrowsAsync<FocusException>(() =>
            turn.Desk(Roles.Consultant).PutAsync(new FactKey<object>("ClientProfile"), new Client("buyer")));

        // The floor did not yield a fact and no floor value reached storage.
        Assert.Null(read);
        Assert.Empty(store.Saves);
    }
}
