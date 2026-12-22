using System.ComponentModel.DataAnnotations;
using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DecisionLimitRequirements
{
    /// <summary>
    /// L1. `Desk.PutAsync` saves a supervisor's remark with an allowed code and rejects a code outside the list by
    /// ordinal comparison. A refused write leaves the saved remark and store history unchanged.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_refused_code_cannot_replace_an_allowed_remark()
    {
        // The dealership allows price and delivery remarks.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Manager).PutAsync(new ViolationCodes(["price", "delivery"]));
        var supervisor = turn.Desk(Roles.Supervisor);
        var accepted = await supervisor.PutAsync(new CodedRemark("price", "Include the price."));
        var savesBeforeRefusal = store.Saves.Count;

        // The supervisor tries a code with different casing.
        var error = await Assert.ThrowsAsync<FocusException>(() =>
            supervisor.PutAsync(new CodedRemark("Price", "That spelling is outside the list.")));

        // The valid remark remains the only saved remark.
        Assert.Equal("CodedRemark.Code is 'Price', allowed: price, delivery.", error.Message);
        Assert.Equal(savesBeforeRefusal, store.Saves.Count);
        Assert.Equal(accepted.Id, (await turn.GetAsync<CodedRemark>())?.Id);
    }

    /// <summary>
    /// L2. When a supervisor writes a named remark through `Desk.PutAsync`, the desk can resolve its code list on
    /// demand. The decision records the exact list version in `Fact.BasedOn` even when the supervisor did not ask for
    /// it.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_named_remark_records_the_code_book_supplied_by_the_resolver()
    {
        // The dealership supplies its code book when a supervisor needs it.
        var resolver = new CodeBookResolver();
        using var services = new ServiceCollection()
            .AddSingleton<IFactResolver>(resolver)
            .AddFocusBatyr(typeof(Dealership).Assembly)
            .BuildServiceProvider();
        var turn = Dealership.OpenTurn(services);
        var supervisor = turn.Desk(Roles.Supervisor);
        var followUp = new FactKey<CodedRemark>("FollowUpRemark");

        // The supervisor writes a named remark straight away.
        var saved = await supervisor.PutAsync(followUp, new CodedRemark("delivery", "Confirm the date."));

        // The remark records the code book that the stockroom supplied.
        Assert.NotNull(resolver.Supplied);
        Assert.Equal(resolver.Supplied.Id, Assert.Single(saved.BasedOn).Id);
        Assert.Equal(saved.Id, (await turn.GetAsync(followUp))?.Id);
        Assert.False(supervisor.Token.IsCancellationRequested);
    }

    /// <summary>
    /// L3. If the source list is outside the supervisor's desk, `Desk.PutAsync` throws `FocusException` naming the
    /// supervisor and source fact.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_supervisor_cannot_use_a_code_book_outside_the_desk()
    {
        // A code book is on file, and the supervisor has an explicit desk for messages.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Manager).PutAsync(new ViolationCodes(["price"]));
        var supervisor = turn.Desk(Roles.Supervisor, typeof(Message));

        // The supervisor attempts to write a price remark.
        var error = await Assert.ThrowsAsync<FocusException>(() =>
            supervisor.PutAsync(new CodedRemark("price", "Include the price.")));

        // The error names the supervisor and the code book.
        Assert.Contains(supervisor.Who, error.Message);
        Assert.Contains(nameof(ViolationCodes), error.Message);
        Assert.Null(await turn.GetAsync<CodedRemark>());
    }

    /// <summary>
    /// L4. If a source list on the supervisor's desk is absent or has a null value, `Desk.PutAsync` throws
    /// `FocusException` naming the supervisor and source fact.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task An_absent_or_null_code_book_cannot_authorize_a_remark()
    {
        // The supervisor can see the code book when it is available.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var supervisor = turn.Desk(Roles.Supervisor);
        var remark = new CodedRemark("price", "Include the price.");

        // The supervisor first writes before a code book exists and later with an explicitly empty one.
        var absent = await Assert.ThrowsAsync<FocusException>(() => supervisor.PutAsync(remark));
        await turn.Desk(Roles.Manager).PutAsync<ViolationCodes>(null);
        var empty = await Assert.ThrowsAsync<FocusException>(() => turn.Desk(Roles.Supervisor).PutAsync(remark));

        // Both errors identify the missing list and its reader.
        Assert.All(new[] { absent, empty }, error =>
        {
            Assert.Contains(supervisor.Who, error.Message);
            Assert.Contains(nameof(ViolationCodes), error.Message);
        });
        Assert.Null(await turn.GetAsync<CodedRemark>());
    }

    /// <summary>
    /// L5. `Desk.PutAsync` can match a code against the named collection selected by
    /// `OneOfAttribute&lt;TSource&gt;.Collection`, using the single string property marked `[Key]` on each item.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_named_collection_supplies_codes_from_keyed_items()
    {
        // The sales office keeps allowed and retired codes together.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Manager).PutAsync(new ReviewLists(
            [new ViolationItem("price", "Missing price")],
            [new ViolationItem("discount", "Retired")]));
        var supervisor = turn.Desk(Roles.Supervisor, typeof(ReviewLists));

        // The supervisor tries one code from each collection.
        var accepted = await supervisor.PutAsync(new KeyedRemark("price"));
        var refused = await Assert.ThrowsAsync<FocusException>(() => supervisor.PutAsync(new KeyedRemark("discount")));

        // The named allowed collection supplies the codes.
        Assert.Equal(accepted.Id, (await turn.GetAsync<KeyedRemark>())?.Id);
        Assert.Contains("allowed: price", refused.Message);
    }

    /// <summary>
    /// L6. `Desk.PutAsync` validates a limited code on a nested object, including when the object refers back to
    /// itself.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_nested_limit_is_checked_even_when_details_can_refer_back_to_themselves()
    {
        // A review contains linked details for the same enquiry.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Manager).PutAsync(new ViolationCodes(["price"]));
        var supervisor = turn.Desk(Roles.Supervisor);
        var valid = new CodedDetail("price");
        valid.Next = valid;
        var invalid = new CodedDetail("price") { Next = new CodedDetail("discount") };

        // The supervisor files one review and tries a second with an invalid linked detail.
        var saved = await supervisor.PutAsync(new NestedReview(valid));
        var refused = await Assert.ThrowsAsync<FocusException>(() => supervisor.PutAsync(new NestedReview(invalid)));

        // The linked details were checked and the valid review remains on file.
        Assert.Contains("CodedDetail.Code", refused.Message);
        Assert.Equal(saved.Id, (await turn.GetAsync<NestedReview>())?.Id);
    }

    /// <summary>L7. `Desk.PutAsync` validates limited decision properties on items inside a collection.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task Every_remark_in_a_batch_is_checked_before_the_batch_is_saved()
    {
        // The supervisor has two remarks to file together under a named key.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        await turn.Desk(Roles.Manager).PutAsync(new ViolationCodes(["price", "delivery"]));
        var supervisor = turn.Desk(Roles.Supervisor);
        var batch = new FactKey<ReviewBatch>("StockReview");
        var mixed = new ReviewBatch([new CodedRemark("price", "Quote the price."), new CodedRemark("discount", "Invalid code.")]);

        // The supervisor files a batch with an invalid second item.
        var error = await Assert.ThrowsAsync<FocusException>(() => supervisor.PutAsync(batch, mixed));

        // The error points to the remark's code and the batch was not saved.
        Assert.Contains("CodedRemark.Code", error.Message);
        Assert.Null(await turn.GetAsync(batch));
    }

    /// <summary>
    /// L8. When a source has no collection, has several unnamed candidates, names an invalid collection, has an
    /// invalid item key, or supplies an empty list, `Desk.PutAsync` throws `FocusException` identifying the limited
    /// type and property.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task Incorrect_code_book_shapes_identify_the_limited_property_at_write_time()
    {
        // A supervisor receives several incorrectly configured code books.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);

        // The supervisor tries the remarks with the configured code books.
        await AssertInvalidSourceAsync(turn, new ScalarCodes("price"), new ScalarRemark("price"), nameof(ScalarRemark.Code));
        var lists = new ReviewLists([new ViolationItem("price", "Missing price")], []);
        await AssertInvalidSourceAsync(turn, lists, new AmbiguousRemark("price"), nameof(AmbiguousRemark.Code));
        await AssertInvalidSourceAsync(turn, lists, new WrongCollectionRemark("price"), nameof(WrongCollectionRemark.Code));
        await AssertInvalidSourceAsync(turn, new UnkeyedCodes([new UnkeyedItem("price")]), new UnkeyedRemark("price"), nameof(UnkeyedRemark.Code));
        await AssertInvalidSourceAsync(turn, new ViolationCodes([]), new CodedRemark("price", "Include the price."), nameof(CodedRemark.Code));
    }

    /// <summary>
    /// L9. `Desk.PutAsync` rejects a non-string property marked with `OneOfAttribute&lt;TSource&gt;` at write time
    /// and identifies its type and property.
    /// </summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_limit_on_a_non_string_property_is_rejected_when_written()
    {
        // The dealership opens normally even though one remark declares a numeric code.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var supervisor = turn.Desk(Roles.Supervisor);

        // The supervisor tries to file the numeric remark.
        var error = await Assert.ThrowsAsync<FocusException>(() => supervisor.PutAsync(new NumericRemark(1)));

        // The error identifies the incompatible property.
        Assert.Contains("NumericRemark.Code", error.Message);
        Assert.Null(await turn.GetAsync<NumericRemark>());
    }

    /// <summary>L10. `Desk.PutAsync` accepts a null limited string without reading the source list.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task A_null_code_is_saved_without_consulting_the_code_book()
    {
        // The supervisor can file a remark whose code is yet to be assigned.
        var store = new CountingFactStore();
        using var services = store.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var supervisor = turn.Desk(Roles.Supervisor);

        // The supervisor files a remark without a code.
        var saved = await supervisor.PutAsync(new CodedRemark(null, "Check this remark later."));

        // The remark has no code-book observation and no read was needed.
        Assert.Null(saved.Value?.Code);
        Assert.Empty(saved.BasedOn);
        Assert.Empty(store.Reads);
        Assert.Equal(saved.Id, Assert.Single(store.Saves).Fact.Id);
    }

    /// <summary>L11. `Desk.PutAsync` does not walk the properties of an ordinary decision with no limits.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.PutAsync))]
    public async Task An_ordinary_review_does_not_read_its_properties_when_saved()
    {
        // A general review can generate its long-form explanation on a later request.
        using var services = Dealership.BuildServices();
        var turn = Dealership.OpenTurn(services);
        var review = new OrdinaryReview();

        // The supervisor files the review.
        var saved = await turn.Desk(Roles.Supervisor).PutAsync(review);

        // The original review was saved without asking it to generate an explanation.
        Assert.Same(review, saved.Value);
    }

    private static async Task AssertInvalidSourceAsync<TSource, TDecision>(
        Scope turn, TSource source, TDecision decision, string property)
    {
        await turn.Desk(Roles.Manager).PutAsync(source);
        var supervisor = turn.Desk(Roles.Supervisor, typeof(TSource));
        var error = await Assert.ThrowsAsync<FocusException>(() => supervisor.PutAsync(decision));
        Assert.Contains($"{typeof(TDecision).Name}.{property}", error.Message);
        Assert.Null(await turn.GetAsync<TDecision>());
    }

    [SeenBy(Roles.Supervisor)]
    private sealed record ViolationCodes(string[] Codes);

    private sealed record CodedRemark([property: OneOf<ViolationCodes>] string? Code, string Explanation);

    private sealed record ReviewLists(ViolationItem[] Allowed, ViolationItem[] Retired);

    private sealed record ViolationItem([property: Key] string Code, string Description);

    private sealed record KeyedRemark([property: OneOf<ReviewLists>(nameof(ReviewLists.Allowed))] string Code);

    private sealed class CodedDetail(string code)
    {
        [OneOf<ViolationCodes>]
        public string Code { get; } = code;

        public CodedDetail? Next { get; set; }
    }

    private sealed record NestedReview(CodedDetail Detail);

    private sealed record ReviewBatch(CodedRemark[] Remarks);

    private sealed record ScalarCodes(string Code);

    private sealed record ScalarRemark([property: OneOf<ScalarCodes>] string Code);

    private sealed record AmbiguousRemark([property: OneOf<ReviewLists>] string Code);

    private sealed record WrongCollectionRemark([property: OneOf<ReviewLists>("Archive")] string Code);

    private sealed record UnkeyedCodes(UnkeyedItem[] Codes);

    private sealed record UnkeyedItem(string Code);

    private sealed record UnkeyedRemark([property: OneOf<UnkeyedCodes>] string Code);

    private sealed record NumericRemark([property: OneOf<ViolationCodes>] int Code);

    private sealed class OrdinaryReview
    {
        public OrdinaryDetails Details => throw new InvalidOperationException("Generate the explanation only on request.");
    }

    private sealed record OrdinaryDetails(string Explanation);

    private sealed class CodeBookResolver : IFactResolver
    {
        internal Fact<ViolationCodes>? Supplied { get; private set; }

        public async Task ResolveAsync(Scope scope, FactKey key, CancellationToken ct)
        {
            if (key.Type == typeof(ViolationCodes))
            {
                ct.ThrowIfCancellationRequested();
                Supplied = await scope.Desk(Roles.Manager).PutAsync(new ViolationCodes(["delivery"]));
            }
        }
    }
}
