using PKHeX.Core;
using SysBot.Base;
using System.ComponentModel;

namespace SysBot.Pokemon;

public class DistributionSettings : ISynchronizationSetting
{
    private const string Distribute = nameof(Distribute);

    private const string Synchronize = nameof(Synchronize);

    [Category(Distribute), Description("When enabled, idle LinkTrade bots will randomly distribute PKM files from the DistributeFolder."), DisplayName("Distribute While Idle")]
    public bool DistributeWhileIdle { get; set; } = true;

    [Category(Distribute), Description("When set to true, Random Ledy nickname-swap trades will quit rather than trade a random entity from the pool."), DisplayName("Ledy Quit on No Match")]
    public bool LedyQuitIfNoMatch { get; set; }

    [Category(Distribute), Description("When set to something other than None, the Random Trades will require this species in addition to the nickname match."), DisplayName("Ledy Species")]
    public Species LedySpecies { get; set; } = Species.None;

    [Category(Distribute), Description("Distribution Trade Link Code uses the Min and Max range rather than the fixed trade code."), DisplayName("Random Code")]
    public bool RandomCode { get; set; }

    [Category(Distribute), Description("When enabled, distribution trades search without entering any link code (open trade). Overrides TradeCode and RandomCode for distribution trades."), DisplayName("No-Code Distribution")]
    public bool NoCodeDistribution { get; set; }

    [Category(Distribute), Description("SWSH and SV: when no one is queued, do Surprise Trades instead of waiting, from the distribution pool or, with Separate Surprise Trade Folder on, the Surprise Trade Folder. On SV with Distribute While Idle also on, idle time alternates between a distribution Link Trade and a Surprise Trade. Stops as soon as a queued trade arrives."), DisplayName("Surprise Trade While Idle")]
    public bool SurpriseTradeWhileIdle { get; set; }

    [Category(Distribute), Description("For BDSP, the distribution bot will go to a specific room and remain there until the bot is stopped."), DisplayName("Remain in Union Room")]
    public bool RemainInUnionRoomBDSP { get; set; } = true;

    // Distribute
    [Category(Distribute), Description("When enabled, the DistributionFolder will yield randomly rather than in the same sequence."), DisplayName("Shuffle Distribution Folder")]
    public bool Shuffled { get; set; }

    [Category(Synchronize), Description("Link Trade: Using multiple distribution bots -- all bots will confirm their trade code at the same time. When Local, the bots will continue when all are at the barrier. When Remote, something else must signal the bots to continue."), DisplayName("Synchronize Bots")]
    public BotSyncOption SynchronizeBots { get; set; } = BotSyncOption.LocalSync;

    // Synchronize
    [Category(Synchronize), Description("Link Trade: Using multiple distribution bots -- once all bots are ready to confirm trade code, the Hub will wait X milliseconds before releasing all bots."), DisplayName("Synchronize Delay Barrier")]
    public int SynchronizeDelayBarrier { get; set; }

    [Category(Synchronize), Description("Link Trade: Using multiple distribution bots -- how long (seconds) a bot will wait for synchronization before continuing anyways."), DisplayName("Synchronize Timeout")]
    public double SynchronizeTimeout { get; set; } = 90;

    // LGPE link codes are three picture stamps, not digits, so Trade Code does not apply.
    [Category(Distribute), Description("LGPE only: the first picture stamp of the link code idle distribution trades use. LGPE codes are three stamps, not digits, so Trade Code does not apply to LGPE."), DisplayName("LGPE Distribution Code 1")]
    public Pictocodes LGPEDistributionCode1 { get; set; } = Pictocodes.Pikachu;

    [Category(Distribute), Description("LGPE only: the second picture stamp of the link code idle distribution trades use."), DisplayName("LGPE Distribution Code 2")]
    public Pictocodes LGPEDistributionCode2 { get; set; } = Pictocodes.Pikachu;

    [Category(Distribute), Description("LGPE only: the third picture stamp of the link code idle distribution trades use."), DisplayName("LGPE Distribution Code 3")]
    public Pictocodes LGPEDistributionCode3 { get; set; } = Pictocodes.Pikachu;

    [Category(Distribute), Description("Distribution Trade Link Code."), DisplayName("Trade Code")]
    public int TradeCode { get; set; } = 7196;

    [Category(Distribute), Description("Posts a countdown card in the bot's echo channels (set with $aec) before a distribution trade starts so people can search at the same moment: the Pokémon card, then numbers a second apart, then \"now\" as the bot starts. Surprise Trade counts down before a Surprise Trade; Link Trade Distribution before an idle distribution Link Trade. Off by default."), DisplayName("Distribution Countdown")]
    public DistributionCountdownMode DistributionCountdown { get; set; } = DistributionCountdownMode.Off;

    [Category(Distribute), Description("Seconds from the first countdown message to \"now\" (at least the number of countdown numbers, at most 120). Each countdown adds this much time before the trade."), DisplayName("Countdown Seconds")]
    public int CountdownSeconds { get; set; } = 15;

    [Category(Distribute), Description("How many numbers are posted one a second at the end of the countdown (0 to 10). Discord lets a bot post about 5 messages in 5 seconds to one channel, so more than 5 can arrive late."), DisplayName("Countdown Numbers")]
    public int CountdownNumbers { get; set; } = 5;

    [Category(Distribute), Description("With the countdown on for Surprise Trade, also posts what came back and from whom when the Surprise Trade finishes, or that no partner was found."), DisplayName("Countdown Posts Result")]
    public bool CountdownPostsResult { get; set; } = true;

    public override string ToString() => "Distribution Trade Settings";
}
