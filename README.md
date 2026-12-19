# FocusBatyr

Scoped facts, lazy providers, and typed view projections for AI agents.

An agent answering a user works with facts of different lifetimes: prototype defaults, company guides, deal state, turn-specific answers. Different parts of the system — a consultant model, a supervisor model, a manager's UI screen — look at the same chain of facts through different projections. FocusBatyr manages three things:

- **Scopes.** Nested floors declared as types (`Prototype → Company → Case → Turn`). Mutations target the scope's floor; reads walk up the chain, nearest floor wins.
- **Facts and providers.** DI providers (`[Provides]`) compute facts for a floor (`[LivesOn<TFloor>]`) or a requesting call (`[Local]`). FocusBatyr records the inputs to each result. Floor facts support expiration, explicit staleness, cascade staleness (`StaleBehavior.Cascade`), confirmation, and retraction.
- **Views and projections.** A view (`IView`) sees only the facts projected for it via `[Projects<TView>]` methods in DI (or `.AllowAsIs`). Providers with `[Provides<TView>]` combine known typed parameters with an open `IReadOnlyList<Text>` for `0..N` remaining text-projected facts — recording every shown input in an episode.

Your application supplies the model client, templates, persistent storage and orchestration.

## Install

```powershell
dotnet add package FocusBatyr --prerelease
```

The sample uses `[Local]`, `Entry<T>.ShownCards` and the `Resolve…` method names from this checkout. The `0.2.0-preview.4` package uses `Get…` for active requests and predates both features.

## Run the dealership sample

From a checkout with the .NET 10 SDK, run the [dealership example](samples/Dealership/Program.cs).
The example uses local data and deterministic decisions. It needs no model key or database.

```powershell
dotnet run --project samples/Dealership
```

In [Decisions.cs](samples/Dealership/Decisions.cs), the warehouse recommends an alternative to a car that has sold.
The consultant adds an unsupported financing claim. The promotion is confirmed just before review.
The supervisor rejects the claim because the first draft could not have relied on that confirmation.
Only the second attempt sees the promotion and the feedback.

Run `dotnet run --project samples/Dealership -- --no-warehouse` to remove the warehouse registration.
The consultant receives no offer card and says that availability is unknown.

### Private inputs to a decision

The sample warehouse filters inventory into `[Local] Candidates`. Its `Recommend` method receives
those candidates as a parameter and returns an `Offer` on the inquiry. The consultant sees
one suggestion through the offer projection. Look for `Warehouse.Find` in the printed trace.

- Use `[Local]` for a single value that belongs to the requesting call. Parameters and `IFacts`
  can reuse it within that call and its nested local calls. A direct `ResolveAsync` returns
  the value for one operation. A later `ReadAsync` cannot retrieve it.
- Use `[LivesOn<TFloor>]` for a result that should remain available on a floor. Its provider
  starts with that floor's data and its own local area.
- `Cascade` on `Offer` follows its private inputs back to the inventory. Updating inventory
  invalidates the offer. Old entries remain available by ID for explanations.

### Checking an earlier decision

A draft contains just the answer. FocusBatyr keeps the original text cards with the result version.
The supervisor uses `facts.ReadEntryAsync<Draft>()` to check the stored draft without asking for a new answer.
For an older version, use its ID.

```csharp
var draft = await store.GetEntryAsync<Draft>(draftId);
var shown = draft.ShownCards ?? throw new InvalidOperationException("Missing original cards.");
foreach (var card in shown)
    Console.WriteLine($"{card.FactType.Name} [{card.Source.Value}] {card.Text}");
```

- `draft.InputIds` lists each fact version ID once, including typed inputs and facts the provider read repeatedly.
- `draft.ShownCards` preserves every text card in the order the provider received it during that call,
  including repeated cards. The calling client tracks which cards belong to each attempt.
  Reading them runs no providers or projections. A view provider that saw no text has an empty list.
  Direct writes, providers without a view and entries read through a projection have null `ShownCards`.
- `scope.As<TView>().ReadTextsAsync()` renders the facts currently available to another view.
  It cannot reconstruct the earlier display. If a client filters cards before sending them
  to a model, record that request separately.
- The application opens a separate attempt for the correction and passes the feedback explicitly.
  The supervisor can still check the first attempt against the cards it had at the time.

## Integrating with your own services

The snippets below assume your application supplies the database, template and model clients.

### 1. Declare floors, views, and facts

```csharp
public sealed class Prototype : IFloor;
public sealed class Company : IFloor<Prototype>;
public sealed class Case : IFloor<Company>;
public sealed class Turn : IFloor<Case>;

public sealed class Consultant : IView;
public sealed class ManagerScreen : IView;
public sealed class Classifier : IView;

[LivesOn<Prototype>] public sealed record ConsultantGuide(string Text);
[LivesOn<Company>] public sealed record DealerPromo(string Banner);
[LivesOn<Case>, Accumulates] public sealed record ChatLine(string Speaker, string Content);
[LivesOn<Case>] public sealed record RawPhone(string Number);
[LivesOn<Case>] public sealed record ClientConsent(bool SharePhone);
[LivesOn<Case>, StaleBehavior(StaleBehavior.Cascade)]
public sealed record ConfirmedPhone(string Number);
[LivesOn<Case>] public sealed record DealStage(string Summary);
[LivesOn<Company>] public sealed record CompanyTopic(string Name);
[LivesOn<Case>] public sealed record ClientQuery(string Car);
[LivesOn<Case>, StaleBehavior(StaleBehavior.Cascade)]
public sealed record StockReport(string Car, bool InStock, decimal Price);
[LivesOn<Turn>] public sealed record Reply(string Text);
```

External types that cannot carry attributes can be configured fluently via `.Kind<T>(...)`.

### 2. Write projections in DI (`[Projects<TView>]`)

Visibility is governed by facts: `Consultant` has no projection for `RawPhone`, only for `ConfirmedPhone`. Projection methods request only the parameters they need (the fact itself, `Key<TFloor>`, `CancellationToken`), sync or async, and can be shared across explicit views by stacking attributes:

```csharp
public sealed class DealerProjections(TemplateStore templates)
{
    [Projects<Consultant>]
    public async ValueTask<Text<StockReport>> StockAsync(
        StockReport stock,
        Key<Company> company,
        CancellationToken ct)
    {
        var tpl = await templates.GetAsync(company.Value, "StockReport", ct);
        return new Text<StockReport>(tpl.Format(stock));
    }

    [Projects<Consultant>(Order = 1)]
    [Projects<ManagerScreen>]
    public Text<DealStage> Stage(DealStage stage) =>
        new($"Stage: {stage.Summary}");

    [Projects<Consultant>(Order = 2)]
    public Text<DealerPromo> Promo(DealerPromo promo) =>
        new($"Promo: {promo.Banner}");

    [Projects<Consultant>]
    public Text<ChatLine> Chat(ChatLine line) =>
        new($"{line.Speaker}: {line.Content}");
}
```

Register projections in code with `.Project<TView, TFact, TShown>()` and view providers with `.Provide<TView, TFloor, TFact>()`. A provider delegate receives the operation's `IServiceProvider`, `IFacts<TView>`, the fact's home floor `Key<TFloor>`, and a `CancellationToken`.

### 3. Write fact providers (`[Provides]` and `[Provides<TView>]`)

Code providers (`[Provides]`) receive raw facts. View providers (`[Provides<TView>]`) receive every input through `TView`'s projections — taking known inputs as typed parameters and any remaining text-projected facts as `IReadOnlyList<Text>`:

```csharp
public sealed class ContactGate
{
    [Provides]
    public ConfirmedPhone? GatePhone(RawPhone phone, ClientConsent consent) =>
        consent.SharePhone ? new ConfirmedPhone(phone.Number) : null;
}

public sealed class Warehouse(ErpClient erp)
{
    [Provides]
    public Task<StockReport?> CheckAsync(ClientQuery query, CancellationToken ct) =>
        erp.FindAsync(query.Car, ct);
}

public sealed class ConsultantModel(MyChatClient chat)
{
    [Provides<Consultant>]
    public async Task<Reply> AnswerAsync(
        ConsultantGuide guide,                   // passed as-is (.AllowAsIs)
        ConfirmedPhone? phone,                   // null when absent or withdrawn
        Text<StockReport>? stock,                // explicit projected fact
        IReadOnlyList<Text> otherFacts,          // 0..N remaining Text<T> facts (DealStage, DealerPromo, ...)
        IReadOnlyList<Text<ChatLine>> dialogue,  // requested explicitly — not duplicated in otherFacts
        CancellationToken ct)
    {
        return new Reply(await chat.CompleteAsync(guide, phone, stock, otherFacts, dialogue, ct));
    }
}
```

Generic providers can serve several fact kinds by registering a closed service for each kind.

```csharp
public sealed class BookClassifier<TFact>(IAiClient ai) where TFact : class
{
    [Provides<Classifier>]
    public Task<TFact> ClassifyAsync(IFacts<Classifier> facts, Key<Turn> turn, CancellationToken ct) =>
        ai.ClassifyAsync<TFact>(facts, turn, ct);
}
```

### 4. Wire up and run a turn

`AddFocusBatyr` discovers attributed methods on registered services and learns their views from the attributes and fluent declarations. The first resolution of `ScopeStore` uses the final service collection and validates the configuration. Assembly scanning remains available through the `…FromAssemblyOf` methods.

```csharp
services.AddFocusBatyr(focus => focus
    .FloorsFromAssemblyOf<Prototype>()
    .FactsFromAssemblyOf<Reply>()
    .AllowAsIs<Consultant, ConsultantGuide>()
    .AllowAsIs<Consultant, ConfirmedPhone>());

services.AddScoped<ContactGate>();
services.AddScoped<Warehouse>();
services.AddScoped<ConsultantModel>();
services.AddScoped<DealerProjections>();
services.AddScoped<BookClassifier<CompanyTopic>>();
services.AddScoped<BookClassifier<DealStage>>();
```

```csharp
var proto = store.Open<Prototype>("car-dealer");
await proto.SetAsync(new ConsultantGuide("Default dealer guide"), author: "seed", ct);

var almaty = proto.Then<Company>("almaty");
await almaty.SetAsync(new ConsultantGuide("Almaty dealer guide"), author: "admin", ct); // overrides Prototype
await almaty.SetAsync(new DealerPromo("0% installment this week"), author: "marketing", ct);

var deal = almaty.Then<Case>("deal-42");
await deal.SetAsync(new ChatLine("client", "Is a Camry in stock today?"), author: "telegram", ct);
await deal.SetAsync(new ClientQuery("Toyota Camry"), author: "parser", ct);
await deal.StaleAsync<DealStage>(author: "chat", ct); // no-op on home floor when DealStage is absent

var turn = await deal.NextAsync<Turn>(ct);
Entry<Reply> reply = await turn.ResolveRequiredEntryAsync<Reply>(ct);

// Passive reading for UI without triggering providers or LLMs:
IFacts<ManagerScreen> screen = turn.As<ManagerScreen>();
IReadOnlyList<Text> cards = await screen.ReadTextsAsync(ct);

// Full causal trace and shown projections:
Console.WriteLine(await store.ExplainAsync(reply.Id, ct));
```

## Reading and resolving facts

Use `ReadAsync<T>()` or `ReadTextsAsync()` to inspect stored facts. Reads can return stale data.
Use `ResolveAsync<T>()` or `ResolveTextsAsync()` when missing or stale facts should trigger their providers.
A fresh fact is reused. `ResolveRequiredAsync<T>()` and `ResolveRequiredEntryAsync<T>()` throw when the fact is unavailable.

Accumulating kinds have no provider. Both `ReadAllAsync<T>()` and `GetAllAsync<T>()` read stored entries.
On a view, `GetAllAsync<T>()` also records the projected inputs in an episode.

### Migrating from earlier previews

| Previous call | Current call |
| --- | --- |
| `GetAsync<T>()` | `ResolveAsync<T>()` |
| `GetRequiredAsync<T>()` | `ResolveRequiredAsync<T>()` |
| `GetRequiredEntryAsync<T>()` | `ResolveRequiredEntryAsync<T>()` |
| `GetTextsAsync()` | `ResolveTextsAsync()` |

## Named facts

Use `Fact<T>` when several facts share a CLR value type. A named fact needs no kind or provider registration.
Names are nonblank and case-sensitive. The first write binds the name to its value type within the store.
Writes target the current floor, while passive reads select the nearest visible entry. A missing entry returns
null, and an empty string is present.

```csharp
var draft = new Fact<string>("Draft");
var caption = new Fact<string>("Caption");

await turn.SetAsync(caption, "Glazed stoneware", "registrar");
var editor = turn.WithAuthor("Editor");
var id = await editor.SetAsync(draft, "A bowl from the ceramics gallery");
var now = await turn.ReadEntryAsync(draft);
var original = await store.GetEntryAsync(draft, id);
```

Each write gets a new `EntryId`, including repeated writes of the same text by the same author.
Use the fact handle and ID together to retrieve the original value and author after a replacement.
`WithAuthor` creates a separate write handle and carries its author through `Then`, `NextAsync`, and `At`.
Read through the original `Scope`.

Call `AcceptAsync(fact, id)` on the receiving scope to make an exact named entry from one of its direct children active.
The accepted entry keeps its ID, author, and creation floor. You can select an earlier version by ID, and later child
writes leave that selection in place. Children with their own active entry still read their local version.

Complete independent work before writing to a shared store. In this example, `PrepareDraftAsync` is an application
method that returns draft text without accessing the store. Write the results sequentially, then accept the selected
IDs returned by those writes in caller order. For the same name, the last accepted ID wins.

```csharp
var prepared = await Task.WhenAll(
    PrepareDraftAsync("morning", ct),
    PrepareDraftAsync("afternoon", ct));

var morning = deal.Then<Turn>("morning");
var afternoon = deal.Then<Turn>("afternoon");
var morningId = await morning.SetAsync(draft, prepared[0], "cataloger", ct);
var afternoonId = await afternoon.SetAsync(draft, prepared[1], "editor", ct);

EntryId[] selected = [afternoonId, morningId];
foreach (var selectedId in selected)
    await deal.AcceptAsync(draft, selectedId, ct);
```

## Status

Preview (`0.2.0-preview.*`). The API may change until `1.0`. Guarantees are specified in [docs/requirements.md](docs/requirements.md); each requirement maps 1:1 to an automated test.

See the [generated API reference](docs/api/index.md) for member summaries and links to requirement tests.

## License

MIT
