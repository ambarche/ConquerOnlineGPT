using ClassicEvolution.Handoff;
using Xunit;

namespace ClassicEvolution.Handoff.Tests;

public sealed class HandoffTicketStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 15, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TicketIsAcceptedExactlyOnceAndDoesNotExposeTokenInGrant()
    {
        var clock = new ManualTimeProvider(Start);
        var store = new HandoffTicketStore(clock, tokenSource: new SequenceTokenSource("token-1"));
        HandoffTicket ticket = store.Issue("account-1");

        Assert.True(store.TryConsume(ticket.Token, out HandoffGrant? grant));
        Assert.Equal("account-1", grant!.AccountId);
        Assert.False(store.TryConsume(ticket.Token, out _));
        Assert.Equal(0, store.OutstandingCount);
    }

    [Theory]
    [InlineData(29999, true)]
    [InlineData(30000, false)]
    [InlineData(30001, false)]
    public void ExactExpiryBoundaryIsEnforced(int milliseconds, bool accepted)
    {
        var clock = new ManualTimeProvider(Start);
        var store = new HandoffTicketStore(clock, tokenSource: new SequenceTokenSource("token"));
        string token = store.Issue("account").Token;
        clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        Assert.Equal(accepted, store.TryConsume(token, out _));
    }

    [Fact]
    public void ExpiredTicketsArePrunedBeforeCapacityCheck()
    {
        var clock = new ManualTimeProvider(Start);
        var store = new HandoffTicketStore(clock, maximumOutstanding: 1,
            tokenSource: new SequenceTokenSource("old", "new"));
        store.Issue("account-1");
        Assert.Throws<InvalidOperationException>(() => store.Issue("account-2"));
        clock.Advance(HandoffTicketStore.DefaultLifetime);
        Assert.Equal("new", store.Issue("account-2").Token);
    }

    [Fact]
    public void RepeatedTokenCollisionsFailWithoutReplacingFirstTicket()
    {
        var source = new SequenceTokenSource(Enumerable.Repeat("same", 9).ToArray());
        var store = new HandoffTicketStore(tokenSource: source);
        store.Issue("account-1");
        Assert.Throws<InvalidOperationException>(() => store.Issue("account-2"));
        Assert.Equal(1, store.OutstandingCount);
    }

    [Fact]
    public void ConcurrentConsumeHasExactlyOneWinner()
    {
        var store = new HandoffTicketStore(tokenSource: new SequenceTokenSource("one-use"));
        string token = store.Issue("account").Token;
        int accepted = 0;
        Parallel.For(0, 64, iteration =>
        {
            if (store.TryConsume(token, out _)) Interlocked.Increment(ref accepted);
        });
        Assert.Equal(1, accepted);
    }

    [Fact]
    public void AccountRevocationIsOrdinalAndDoesNotAffectOtherAccounts()
    {
        var store = new HandoffTicketStore(tokenSource:
            new SequenceTokenSource("a1", "a2", "case-sensitive", "other"));
        store.Issue("account-a");
        store.Issue("account-a");
        store.Issue("Account-A");
        HandoffTicket other = store.Issue("account-b");
        Assert.Equal(2, store.RevokeAllForAccount("account-a"));
        Assert.Equal(2, store.OutstandingCount);
        Assert.True(store.TryConsume(other.Token, out _));
    }

    [Theory]
    [InlineData("")] [InlineData(" ")]
    public void InvalidAccountOrTokenInputIsRejected(string value)
    {
        var store = new HandoffTicketStore(tokenSource: new SequenceTokenSource("valid"));
        Assert.Throws<ArgumentException>(() => store.Issue(value));
        Assert.Throws<ArgumentException>(() => store.TryConsume(value, out _));
    }

    private sealed class SequenceTokenSource(params string[] values) : IHandoffTokenSource
    {
        private readonly Queue<string> _values = new(values);
        public string CreateToken() => _values.Count == 0 ? "same" : _values.Dequeue();
    }

    private sealed class ManualTimeProvider(DateTimeOffset current) : TimeProvider
    {
        private DateTimeOffset _current = current;
        public override DateTimeOffset GetUtcNow() => _current;
        public void Advance(TimeSpan amount) => _current += amount;
    }
}
