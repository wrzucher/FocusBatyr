using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DeferredPriceRequirements
{
    private static readonly FactKey<decimal> Price = new("OfferPrice");

    /// <summary>M13. A deferred client price hides the company price until an explicit read resolves the nearer source. A preview records neither the company price nor an empty slot.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_clients_price_takes_precedence_over_the_showroom_price()
    {
        // Two price lists apply to the same model.
        using var provider = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        using var session = provider.CreateScope();
        var company = session.ServiceProvider.GetRequiredService<Scope>().Open(new Company("shop"));
        var client = company.Open(new Client("buyer"));
        company.Import(Quote(20000));
        var discount = Quote(18000);
        var requests = 0;
        client.Import(Price, _ =>
        {
            requests++;
            return Task.FromResult<Fact<decimal>?>(discount);
        });

        // Browsing the desk cannot quote the general price while a personal quote is pending.
        var desk = client.Desk("sales", Price);
        Assert.Empty(await desk.PeekCardsAsync());
        Assert.Empty(await desk.GetAllAsync());
        Assert.Empty(desk.Taken);
        Assert.Equal(0, requests);

        // Opening the quote asks once and takes the personal version.
        Assert.Same(discount, await desk.GetAsync(Price));
        Assert.Equal(1, requests);
        Assert.Equal(discount.Ref, Assert.Single(desk.Taken));
    }

    /// <summary>M14. A missing client price reveals the company price on the same request. The desk takes only the returned version.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task No_personal_offer_leaves_the_showroom_quote_in_force()
    {
        // This customer has no individual discount.
        using var provider = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        using var session = provider.CreateScope();
        var company = session.ServiceProvider.GetRequiredService<Scope>().Open(new Company("shop"));
        var client = company.Open(new Client("buyer"));
        var general = Quote(20000);
        company.Import(general);
        client.Import(Price, _ => Task.FromResult<Fact<decimal>?>(null));

        // One request settles the final price.
        var desk = client.Desk("sales", Price);
        var offer = await desk.GetAsync(Price);

        // The absence of a personal offer is not a second price.
        Assert.Same(general, offer);
        Assert.Equal(general.Ref, Assert.Single(desk.Taken));
    }

    /// <summary>M15. Canceling a second reader stops its wait even while the shared loader is executing synchronous work.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.GetAsync))]
    public async Task A_second_consultant_can_leave_while_the_stockroom_is_busy()
    {
        // The stockroom is busy before it can return a task.
        using var provider = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
        using var session = provider.CreateScope();
        var turn = session.ServiceProvider.GetRequiredService<Scope>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var offer = Quote(18000);
        turn.Import(Price, _ =>
        {
            started.SetResult();
            released.Task.GetAwaiter().GetResult();
            return Task.FromResult<Fact<decimal>?>(offer);
        });
        var first = turn.Desk("sales", Price);
        var second = turn.Desk("support", Price);
        var pending = Task.Run(() => first.GetAsync(Price));
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var joined = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var waiting = Task.Run(async () =>
            {
                var request = second.GetAsync(Price);
                joined.SetResult();
                return await request;
            });

            // Only the second consultant leaves.
            await joined.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            second.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        }
        finally
        {
            released.TrySetResult();
        }

        // The first request still succeeds.
        Assert.Same(offer, await pending);
    }

    private static Fact<decimal> Quote(decimal amount) =>
        Fact<decimal>.Restore(new FactRef(Guid.NewGuid(), Price.Name), amount, "stockroom", DateTimeOffset.UtcNow, []);
}
