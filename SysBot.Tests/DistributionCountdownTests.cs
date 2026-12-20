using FluentAssertions;
using SysBot.Pokemon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace SysBot.Tests;

public class DistributionCountdownTests
{
    [Theory]
    [InlineData(DistributionCountdownMode.Off, false, false)]
    [InlineData(DistributionCountdownMode.Off, true, false)]
    [InlineData(DistributionCountdownMode.SurpriseTrade, true, true)]
    [InlineData(DistributionCountdownMode.SurpriseTrade, false, false)]
    [InlineData(DistributionCountdownMode.LinkTradeDistribution, false, true)]
    [InlineData(DistributionCountdownMode.LinkTradeDistribution, true, false)]
    [InlineData(DistributionCountdownMode.Both, true, true)]
    [InlineData(DistributionCountdownMode.Both, false, true)]
    public void AppliesTo(DistributionCountdownMode mode, bool surprise, bool expected)
        => DistributionCountdown.AppliesTo(mode, surprise).Should().Be(expected);

    [Theory]
    [InlineData(15, 5, 15)]
    [InlineData(2, 5, 5)]     // at least one second per number
    [InlineData(500, 5, 120)] // capped
    [InlineData(15, 50, 15)]  // numbers capped at 10 first
    [InlineData(-3, 0, 0)]
    public void ClampLead(int lead, int numbers, int expected)
        => DistributionCountdown.ClampLead(lead, numbers).Should().Be(expected);

    [Fact]
    public void PlanAddsUpToLead()
    {
        var plan = DistributionCountdown.Plan("head", "now", 15, 5);
        plan.Select(p => p.Message).Should().Equal("head", "5", "4", "3", "2", "1", "now");
        plan[0].Wait.Should().Be(TimeSpan.Zero);
        plan.Aggregate(TimeSpan.Zero, (t, p) => t + p.Wait).Should().Be(TimeSpan.FromSeconds(15));
    }

    [Fact]
    public void PlanWithNoNumbers()
    {
        var plan = DistributionCountdown.Plan("head", "now", 7, 0);
        plan.Select(p => p.Message).Should().Equal("head", "now");
        plan[1].Wait.Should().Be(TimeSpan.FromSeconds(7));
    }

    [Fact]
    public async Task NumbersWaitForReady()
    {
        var plan = DistributionCountdown.Plan("head", "now", 3, 2);
        var posted = new List<string>();
        static Task NoDelay(TimeSpan _, CancellationToken __) => Task.CompletedTask;

        await using var counting = DistributionCountdown.Start(plan, posted.Add, NoDelay, CancellationToken.None);
        await Task.Delay(50);
        posted.Should().Equal("head"); // nothing more until the bot is ready

        await counting.UntilNowAsync();
        posted.Should().Equal("head", "2", "1", "now");
    }

    [Fact]
    public async Task DisposeBeforeReadyStopsQuietly()
    {
        var plan = DistributionCountdown.Plan("head", "now", 3, 2);
        var posted = new List<string>();
        var counting = DistributionCountdown.Start(plan, posted.Add, Task.Delay, CancellationToken.None);
        await counting.DisposeAsync();
        posted.Should().Equal("head");
    }

    [Fact]
    public void CardColors()
    {
        DistributionCountdown.Card("3").Color.Should().Be(DistributionCountdown.NumberColor);
        DistributionCountdown.Card(DistributionCountdown.Now(true, null)).Color.Should().Be(DistributionCountdown.NowColor);
        DistributionCountdown.Card(DistributionCountdown.Now(false, "1234 5678")).Color.Should().Be(DistributionCountdown.NowColor);
        DistributionCountdown.Card(DistributionCountdown.NoPartner).Color.Should().Be(DistributionCountdown.NoPartnerColor);
    }
}
