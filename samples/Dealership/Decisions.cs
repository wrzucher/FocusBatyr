using FocusBatyr;

public sealed class Inquiry : IFloor;

public sealed class Attempt : IFloor<Inquiry>;

[LivesOn<Inquiry>]
public sealed record Question(string Message);

[LivesOn<Inquiry>]
public sealed record PreviousOffer(string Model);

public sealed record Car(string Model, bool Available);

[LivesOn<Inquiry>]
public sealed record Inventory(IReadOnlyList<Car> Cars);

[Local]
public sealed record Candidates(IReadOnlyList<string> Models);

[LivesOn<Inquiry>]
public sealed record Promotion(string Terms)
{
    public const string ZeroInterest = "Interest-free financing is available.";
}

[LivesOn<Inquiry>, StaleBehavior(StaleBehavior.Cascade)]
public sealed record Offer(string Previous, IReadOnlyList<string> Recommendations);

[LivesOn<Attempt>]
public sealed record Feedback(string Instruction);

[LivesOn<Attempt>]
public sealed record Draft(string Answer);

[LivesOn<Attempt>]
public sealed record Review(Feedback? Remark);

public sealed class Warehouse
{
    [Provides]
    public Candidates Find(Inventory inventory) =>
        new(inventory.Cars.Where(car => car.Available).Select(car => car.Model).ToArray());

    [Provides]
    public Offer Recommend(PreviousOffer previous, Candidates candidates)
    {
        var picks = candidates.Models
            .OrderByDescending(model => model == previous.Model)
            .Take(5)
            .ToArray();

        return new Offer(previous.Model, picks);
    }
}

public sealed class ConsultantCards
{
    [Projects<Consultant>(Order = -1)]
    public Text<Question> Show(Question question) => new(question.Message);

    [Projects<Consultant>]
    public Text<Offer> Show(Offer offer)
    {
        // The consultant sees one suggestion even when the warehouse found several.
        var first = offer.Recommendations.FirstOrDefault();
        if (first == offer.Previous)
            return new($"{offer.Previous} is still available.");

        var alternative = first is null
            ? "There are no alternatives today."
            : $"We can offer {first} instead.";

        return new($"{offer.Previous} is no longer available. {alternative}");
    }

    [Projects<Consultant>]
    public Text<Promotion> Show(Promotion promotion) => new(promotion.Terms);

    [Projects<Consultant>]
    public Text<Feedback> Show(Feedback feedback) => new(feedback.Instruction);
}

public sealed class Consultant : IView
{
    [Provides<Consultant>]
    public Draft Reply(IReadOnlyList<Text> cards)
    {
        var availability = cards.OfType<Text<Offer>>().SingleOrDefault()?.Value;
        if (availability is null)
            return new Draft("I can't confirm availability yet.");

        // Simulate a model that makes an unsupported claim on the first attempt.
        var answer = cards.OfType<Text<Feedback>>().Any()
            ? availability
            : $"{availability} {Promotion.ZeroInterest}";

        return new Draft(answer);
    }
}

public sealed class Supervisor
{
    [Provides]
    public async Task<Review> Check(IFacts facts)
    {
        var draft = await facts.ReadEntryAsync<Draft>()
            ?? throw new InvalidOperationException("There is no draft to review.");
        var shown = draft.ShownCards
            ?? throw new InvalidOperationException("The original consultant cards were not recorded.");

        var claimed = draft.Value.Answer.Contains(Promotion.ZeroInterest, StringComparison.Ordinal);
        var supported = shown.Any(card =>
            card.FactType == typeof(Promotion) && card.Text == Promotion.ZeroInterest);

        return claimed && !supported
            ? new Review(new Feedback("Financing was not confirmed. Reply about availability only."))
            : new Review(null);
    }
}
