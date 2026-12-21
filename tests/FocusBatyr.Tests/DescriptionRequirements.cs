using System.Reflection;
using System.Reflection.Emit;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DescriptionRequirements
{
    /// <summary>
    /// D1. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a class-based fact on the floor
    /// declared by its class's `[LivesOn&lt;TFloor&gt;]` attribute.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_class_attribute_places_messages_on_the_client_floor()
    {
        // The dealer opens a turn for a client whose messages live on the client floor.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        var turn = client.Open(new Turn("first"));

        // The buyer writes a message in the turn.
        var message = await turn.Desk(Roles.Customer).PutAsync(new Message("Is there financing?"));

        // The client floor already has the same message.
        Assert.Equal(message.Id, (await client.GetAsync<Message>())?.Id);
    }

    /// <summary>
    /// D2. After `AddFocusBatyr` scans a supplied assembly, `Desk.PutAsync` places a named fact on the floor declared by
    /// the `[LivesOn&lt;TFloor&gt;]` attribute on its `FactKey&lt;T&gt;` field.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_key_field_attribute_places_the_website_on_the_company_floor()
    {
        // The sales office opens a section for its showroom.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var showroom = company.Open(new Showroom("main"));

        // The manager sets the company's site from the showroom.
        var website = await showroom.Desk(Roles.Manager)
            .PutAsync(DealerFacts.Website, new Uri("https://dealer.example"));

        // The company can read the site under the named key.
        Assert.Equal(website.Id, (await company.GetAsync(DealerFacts.Website))?.Id);
    }

    /// <summary>
    /// D3. `Desk.PutAsync` keeps only the latest current fact for an undescribed fact on the writing desk's floor. The
    /// fact is visible to nobody on an automatically assembled desk.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task An_undescribed_fact_keeps_one_value_at_the_writers_floor_and_stays_off_automatic_desks()
    {
        // The company keeps an undescribed preference at the client floor.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var client = company.Open(new Client("buyer"));
        var desk = client.Desk(Roles.Customer);

        // The buyer revises the preference.
        await desk.PutAsync(new Preference("Red"));
        var revised = await desk.PutAsync(new Preference("Blue"));

        // The client has one current preference, available through a direct scope read.
        Assert.Equal(revised.Id, Assert.Single(await client.GetAllAsync<Preference>()).Id);
        Assert.Null(await company.GetAsync<Preference>());
        Assert.Empty(await client.Desk(Roles.Consultant).GetAllAsync());
        Assert.Empty(await desk.GetAllAsync());
    }

    /// <summary>
    /// D4. `Scope.Declare` applies the nearest description's supplied settings and takes omitted settings from the
    /// descriptions above it, including attributes discovered at registration.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Declare))]
    public async Task The_nearest_description_overrides_only_supplied_settings()
    {
        // Messages accumulate at the client floor. Two descriptions narrow who sees them.
        using var services = Dealership.BuildServices();
        var client = Dealership.OpenClient(services);
        client.Declare(nameof(Message), seenBy: [Roles.Supervisor]);
        var turn = client.Open(new Turn("first"));
        turn.Declare(nameof(Message), seenBy: [Roles.Consultant]);

        // The buyer sends two messages in the turn.
        var buyer = turn.Desk(Roles.Customer);
        var first = await buyer.PutAsync(new Message("I need a compact car."));
        var second = await buyer.PutAsync(new Message("Automatic transmission, please."));

        // Both messages live on the client floor, and the turn's visibility setting wins.
        Assert.Equal(new[] { first.Id, second.Id }, (await client.GetAllAsync<Message>()).Select(fact => fact.Id));
        Assert.Equal(second.Id, (await turn.Desk(Roles.Consultant).GetAsync<Message>())?.Id);
        Assert.Empty(await turn.Desk(Roles.Supervisor).GetAllAsync());
    }

    /// <summary>
    /// D5. `Scope.Declare` can describe a new named fact with no attributed declaration, so a desk can write it by key and
    /// read it according to that description.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Declare))]
    public async Task A_scope_can_describe_a_new_named_fact()
    {
        // The dealer introduces a handover note at the start of the turn.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var handover = new FactKey<string>("HandoverNote");
        turn.Declare(handover.Name, seenBy: [Roles.Consultant]);

        // The supervisor leaves the new note for the consultant.
        var written = await turn.Desk(Roles.Supervisor).PutAsync(handover, "Ask for the preferred delivery date.");
        var read = await turn.Desk(Roles.Consultant).GetAsync(handover);

        // The consultant sees the note described for this turn.
        Assert.Equal(written.Id, read?.Id);
        Assert.Equal("Ask for the preferred delivery date.", read?.Value);
    }

    /// <summary>D6. `Scope.Declare` throws `FocusException` on a second description of the same fact on the same floor.</summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Declare))]
    public void The_same_fact_cannot_be_declared_twice_on_a_floor()
    {
        // The dealer configures the answer's audience for one turn.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        turn.Declare(nameof(Answer), seenBy: [Roles.Consultant]);

        // A second page tries to configure the answer on that same turn.
        var error = Assert.Throws<FocusException>(() => turn.Declare(nameof(Answer), seenBy: [Roles.Supervisor]));

        // The conflict identifies the answer.
        Assert.Contains(nameof(Answer), error.Message);
    }

    /// <summary>
    /// D7. With two attributed descriptions of the same fact in the assemblies supplied to `AddFocusBatyr`, resolving the
    /// root `Scope` throws `FocusException` under the same duplicate-description rule as `Scope.Declare`.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Declare))]
    public void Duplicate_attributed_descriptions_fail_when_resolving_the_root()
    {
        // A dealer extension describes a fact already described by the dealership.
        var extension = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("DealershipExtension"), AssemblyBuilderAccess.Run);
        var type = extension.DefineDynamicModule("Facts").DefineType("Extension.CompanyPromotion", TypeAttributes.Public);
        var attribute = typeof(AccumulatesAttribute).GetConstructor(Type.EmptyTypes)!;
        type.SetCustomAttribute(new CustomAttributeBuilder(attribute, []));
        type.CreateType();
        using var services = Dealership.BuildServices(extension);

        // The dealership starts with both descriptions registered.
        var error = Assert.Throws<FocusException>(() => services.GetRequiredService<Scope>());

        // The conflict identifies the duplicated promotion.
        Assert.Contains(nameof(CompanyPromotion), error.Message);
    }

    /// <summary>
    /// D8. Sibling turns can each use `Scope.Declare` to set different descriptions for the same fact. Declaring settings
    /// on a subsequent turn leaves the first turn's settings in effect on that turn.
    /// </summary>
    [FactAttribute]
    [Requirement<Scope>(nameof(Scope.Declare))]
    public async Task A_later_turn_can_declare_a_new_audience_without_changing_the_first_turn()
    {
        // The manager announces a promotion before two turns begin.
        using var services = Dealership.BuildServices();
        var company = Dealership.OpenCompany(services);
        var promotion = await company.Desk(Roles.Manager).PutAsync(new CompanyPromotion("Complimentary winter tires"));
        var client = company.Open(new Client("buyer"));
        var first = client.Open(new Turn("first"));
        first.Declare(nameof(CompanyPromotion), seenBy: [Roles.Supervisor]);

        // The dealer configures a different audience for the next turn.
        var next = client.Open(new Turn("second"));
        next.Declare(nameof(CompanyPromotion), seenBy: [Roles.Calculator]);

        // Both turns use their own audiences.
        Assert.Equal(promotion.Id, (await first.Desk(Roles.Supervisor).GetAsync<CompanyPromotion>())?.Id);
        Assert.Empty(await first.Desk(Roles.Calculator).GetAllAsync());
        Assert.Equal(promotion.Id, (await next.Desk(Roles.Calculator).GetAsync<CompanyPromotion>())?.Id);
        Assert.Empty(await next.Desk(Roles.Supervisor).GetAllAsync());
    }
}
