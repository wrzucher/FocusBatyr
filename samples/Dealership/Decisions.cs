using FocusBatyr;

public sealed class Inquiry : IFloor;

public sealed class Attempt : IFloor<Inquiry>;

[LivesOn<Inquiry>]
public sealed record Question(string Message);

[LivesOn<Inquiry>]
public sealed record PreviousOffer(string Model);

[LivesOn<Inquiry>]
public sealed record Inventory(IReadOnlyList<string> Models);

[LivesOn<Inquiry>]
public sealed record Promotion(string Terms)
{
    public const string ZeroInterest = "Interest-free financing is available.";
}

[LivesOn<Attempt>]
public sealed record Offer(string Previous, string? Available);

[LivesOn<Attempt>]
public sealed record Feedback(string Instruction);

[LivesOn<Attempt>]
public sealed record Draft(string Answer, IReadOnlyList<Text> Shown);

[LivesOn<Attempt>]
public sealed record Review(Feedback? Remark);

public sealed class Warehouse
{
    [Provides]
    public Offer Select(PreviousOffer previous, Inventory inventory)
    {
        var available = inventory.Models.Contains(previous.Model)
            ? previous.Model
            : inventory.Models.FirstOrDefault();

        return new Offer(previous.Model, available);
    }
}

public sealed class ConsultantCards
{
    [Projects<Consultant>(Order = -1)]
    public Text<Question> Show(Question question) => new(question.Message);

    [Projects<Consultant>]
    public Text<Offer> Show(Offer offer)
    {
        if (offer.Available == offer.Previous)
            return new($"{offer.Previous} is still available.");

        var alternative = offer.Available is null
            ? "There are no alternatives today."
            : $"We can offer {offer.Available} instead.";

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
            return new Draft("I can't confirm availability yet.", cards);

        // Simulate a model that makes an unsupported claim on the first attempt.
        var answer = cards.OfType<Text<Feedback>>().Any()
            ? availability
            : $"{availability} {Promotion.ZeroInterest}";

        return new Draft(answer, cards);
    }
}

public sealed class Supervisor
{
    [Provides]
    public Review Check(Draft draft)
    {
        // This example checks just one claim against the promotion card shown with this draft.
        var claimed = draft.Answer.Contains(Promotion.ZeroInterest, StringComparison.Ordinal);
        var supported = draft.Shown.OfType<Text<Promotion>>()
            .Any(card => card.Value == Promotion.ZeroInterest);

        return claimed && !supported
            ? new Review(new Feedback("Financing was not confirmed. Reply about availability only."))
            : new Review(null);
    }
}
