# FocusBatyr

Facts for AI agents: where they live, how long they hold, and who sees what.

An agent answering a client needs facts from many places: the company's hours, the client's profile, the
stage of the deal, the stock for this question. Some hold for a day, some for the whole case, some for one
turn. Each role in the agent needs a different slice of them, in its own words. FocusBatyr keeps that in one
place:

- **Scopes.** Facts sit on nested floors — company, user, case, turn. A lower floor sees everything above it;
  the nearest value wins.
- **Duties.** Each fact has one author and a lifetime: computed once per turn, per case or per company, and
  re-checked when it goes stale.
- **Focus.** Each role sees facts only through its lenses. The library hands the role a projection; your code
  calls the model. What the role was shown is recorded, so you debug by what actually went in.

No model client, no storage, no orchestration inside: those stay in your product.

## Install

```powershell
dotnet add package FocusBatyr --prerelease
```

## Example

Floors, streams and facts are your types:

```csharp
public sealed class Company : IFloor;
public sealed class Case : IFloor;
public sealed class Turn : IFloor;
public sealed class Chat : IStream<Case>;   // the conversation lives on the case

public sealed record ClientQuery(string Car);
public sealed record StockReport(string Car, bool InStock);
public sealed record DealStage(string Summary);
```

A staff member declares the facts it authors. Code calls code; a role calls your model with its projection:

```csharp
public sealed class Storekeeper(Warehouse warehouse) : Staff
{
    public override void Declare(Duties duties) => duties.Per<Turn>()
        .Fact((ClientQuery query) => warehouse.Check(query.Car))
        .From("erp://stock");
}

public sealed class StageAssessor(MyModel model) : Staff
{
    public override void DescribeRole(RoleBuilder role) => role
        .Instruction("Name the current stage of the deal.")
        .LensInInstruction<DealStage>("Previous stage", stage => stage.Summary)
        .Stream<Chat>(chat => chat.Actor("client", ActorPosition.Counterpart).Others(ActorPosition.Self))
        .Field(nameof(DealStage.Summary), "The stage in one sentence");

    public override void Declare(Duties duties) => duties.Per<Case>()
        .Fact((DealStage? previous, Projection view, CancellationToken ct) => model.AskAsync<DealStage>(view, ct))
        .StaleWhen<Chat>("client");
}
```

Staff is registered once; turns are only opened:

```csharp
var store = new ScopeStore([new Storekeeper(warehouse), new StageAssessor(model)]);
var deal = store.Open<Company>("almaty").Then<Case>("deal-42");

var turn = deal.Then<Turn>();
turn.Say<Chat>("client", "Is a Camry in stock today?");
turn.Set(new ClientQuery("Toyota Camry"), source: "test");

var stage = await turn.GetAsync<DealStage>();   // once per case, again only after the client writes
var stock = await turn.GetAsync<StockReport>(); // once per turn
```

Why a fact is what it is — its inputs, what each role was shown, who confirmed it:

```csharp
Console.WriteLine(store.FormatDecisionTree(turn.Entry<DealStage>()!.Id));
```

`Projection` contains the role's instruction, instruction cards, context cards, positioned stream lines,
answer fields, and lists of absent kinds and streams. If the entry has an `EpisodeId`, pass that ID to
`store.Episode(id)` to read the recorded projection.

## Status

Preview. The API changes without notice until 1.0. Requirements the library keeps are in
[docs/requirements.md](docs/requirements.md); each is one test.

## License

MIT
