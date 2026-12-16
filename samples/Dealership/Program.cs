using FocusBatyr;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddFocusBatyr(focus => focus
    .FloorsFromAssemblyOf<Inquiry>()
    .FactsFromAssemblyOf<Draft>());

if (!args.Contains("--no-warehouse"))
    services.AddScoped<Warehouse>();

services.AddScoped<ConsultantCards>();
services.AddScoped<Consultant>();
services.AddScoped<Supervisor>();

await using var provider = services.BuildServiceProvider();
var store = provider.GetRequiredService<ScopeStore>();
var inquiry = store.Open<Inquiry>("riverside-autos");
await inquiry.SetAsync(new Question("Is the blue sedan you offered yesterday still available?"), "customer");
await inquiry.SetAsync(new PreviousOffer("Blue Sedan"), "sales");
await inquiry.SetAsync(new Inventory([
    new Car("Blue Sedan", Available: false),
    new Car("Silver Hatch", Available: true),
    new Car("White Estate", Available: true)
]), "lot");

var first = await inquiry.NextAsync<Attempt>();
var draft = await first.ResolveRequiredEntryAsync<Draft>();
ShowDraft(1, draft);
if (await first.ReadAsync<Candidates>() is not null)
    throw new InvalidOperationException("The warehouse exposed its private candidates.");

// The promotion arrives after the draft. A fresh view would now support the claim.
await inquiry.SetAsync(new Promotion(Promotion.ZeroInterest), "finance");
Console.WriteLine($"New information after draft 1: {Promotion.ZeroInterest}");

var review = await first.ResolveRequiredEntryAsync<Review>();
if (review.Value.Remark is null)
{
    if (draft.Value.Answer.Contains(Promotion.ZeroInterest, StringComparison.Ordinal))
        throw new InvalidOperationException("Later evidence must not justify an earlier claim.");

    Console.WriteLine("Supervisor: Approved.");
    Console.WriteLine(await store.ExplainAsync(review.Id));
    return;
}

Console.WriteLine($"Supervisor: {review.Value.Remark.Instruction}");

var second = await inquiry.NextAsync<Attempt>();
await second.SetAsync(review.Value.Remark, "supervisor");
var revision = await second.ResolveRequiredEntryAsync<Draft>();
ShowDraft(2, revision);
var final = await second.ResolveRequiredEntryAsync<Review>();

var original = await store.GetEntryAsync<Draft>(draft.Id);
if (HasPromotion(original) || !HasPromotion(revision))
    throw new InvalidOperationException("Only the second draft should see the promotion.");

if (final.Value.Remark is not null ||
    revision.Value.Answer.Contains(Promotion.ZeroInterest, StringComparison.Ordinal))
    throw new InvalidOperationException("The correction must cover availability only.");

Console.WriteLine("Supervisor: Approved.");
Console.WriteLine();
Console.WriteLine("How the first review was reached");
Console.WriteLine(await store.ExplainAsync(review.Id));

static bool HasPromotion(Entry<Draft> draft) =>
    Cards(draft).Any(card => card.FactType == typeof(Promotion));

static IReadOnlyList<ShownCard> Cards(Entry<Draft> draft) =>
    draft.ShownCards ?? throw new InvalidOperationException("Missing original consultant cards.");

static void ShowDraft(int number, Entry<Draft> draft)
{
    Console.WriteLine();
    Console.WriteLine($"Attempt {number}");
    foreach (var card in Cards(draft))
        Console.WriteLine($"  {card.FactType.Name}: {card.Text}");

    Console.WriteLine($"Consultant: {draft.Value.Answer}");
}
