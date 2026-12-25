using ControlBatyr.Requirements;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FocusBatyr.Tests;

public sealed class DeferredMessageRequirements
{
    /// <summary>W17. When a deferred local message loads or a local write takes precedence, `Desk.ChangesAsync` reveals the older messages from higher floors and the local message exactly once in floor order.</summary>
    [FactAttribute]
    [Requirement<Desk>(nameof(Desk.ChangesAsync))]
    public async Task Resolving_a_local_message_reveals_the_whole_conversation_once()
    {
        foreach (var writeFirst in new[] { false, true })
        {
            // The company holds the start of a conversation and the buyer has a pending message.
            using var provider = new ServiceCollection().AddFocusBatyr().BuildServiceProvider();
            using var session = provider.CreateScope();
            var company = session.ServiceProvider.GetRequiredService<Scope>().Open(new Company("shop"));
            var buyer = company.Open(new Client("buyer"));
            var message = new FactKey<string>("Conversation");
            company.Declare(message.Name, many: true);
            var first = Message("Are there any hatchbacks?");
            var second = Message("Two are available.");
            company.Import(first);
            company.Import(second);
            buyer.Import(message, _ => Task.FromResult<Fact<string>?>(Message("Can I see both?")));

            // Start watching before a local message becomes available.
            var screen = buyer.Desk("sales", message);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            await using var watch = screen.ChangesAsync(timeout.Token).GetAsyncEnumerator(TestContext.Current.CancellationToken);
            var next = watch.MoveNextAsync();
            Assert.False(next.IsCompleted);
            var writer = buyer.Desk("buyer", message);
            var local = writeFirst
                ? await writer.PutAsync(message, "Can I see the blue one?")
                : await writer.GetAsync(message);
            Assert.NotNull(local);
            var followUp = await writer.PutAsync(message, "Is Saturday possible?");

            // The next append follows the revealed history without a replay.
            Assert.True(await next);
            Assert.Same(first, watch.Current);
            foreach (var expected in new[] { second, local, followUp })
            {
                Assert.True(await watch.MoveNextAsync());
                Assert.Same(expected, watch.Current);
            }

            Fact<string> Message(string text) => Fact<string>.Restore(
                new FactRef(Guid.NewGuid(), message.Name), text, "chat", DateTimeOffset.UtcNow, []);
        }
    }
}
