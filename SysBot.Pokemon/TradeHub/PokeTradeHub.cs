using PKHeX.Core;
using SysBot.Base;
using System.Collections.Concurrent;
using System.IO;

namespace SysBot.Pokemon;

/// <summary>
/// Centralizes logic for trade bot coordination.
/// </summary>
/// <typeparam name="T">Type of <see cref="PKM"/> to distribute.</typeparam>
public class PokeTradeHub<T> where T : PKM, new()
{
    public static readonly PokeTradeLogNotifier<T> LogNotifier = new();

    /// <summary> Trade Bots only, used to delegate multi-player tasks </summary>
    public readonly ConcurrentPool<PokeRoutineExecutorBase> Bots = new();

    public readonly BotSynchronizer BotSync;

    public readonly PokeTradeHubConfig Config;

    public readonly TradeQueueManager<T> Queues;

    public PokeTradeHub(PokeTradeHubConfig config)
    {
        Config = config;
        var pool = new PokemonPool<T>(config);
        Ledy = new LedyDistributor<T>(pool);
        SurprisePool = new PokemonPool<T>(config);
        BotSync = new BotSynchronizer(config.Distribution);
        BotSync.BarrierReleasingActions.Add(() => LogUtil.LogInfo("Barrier", $"{BotSync.Barrier.ParticipantCount} bots released."));

        Queues = new TradeQueueManager<T>(this);
    }

    public bool TradeBotsReady => !Bots.All(z => z.Config.CurrentRoutineType == PokeRoutineType.Idle);

    #region Distribution Queue

    public readonly LedyDistributor<T> Ledy;

    /// <summary>
    /// Surprise Trade's own pool, filled from <see cref="FolderSettings.SurpriseTradeFolder"/>.
    /// Used only while <see cref="FolderSettings.SeparateSurpriseTradeFolder"/> is on.
    /// </summary>
    public readonly PokemonPool<T> SurprisePool;

    /// <summary>
    /// The pool Surprise Trades pick from: the distribution pool unless the separate folder is on,
    /// and then only that folder's pool.
    /// </summary>
    public PokemonPool<T> SurpriseSource =>
        Config.Folder.SeparateSurpriseTradeFolder ? SurprisePool : Ledy.Pool;

    /// <summary>Reload <see cref="SurprisePool"/> from its folder.</summary>
    public bool ReloadSurprisePool()
    {
        var path = Config.Folder.SurpriseTradeFolder;
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            SurprisePool.Clear();
            SurprisePool.Files.Clear();
            return false;
        }
        return SurprisePool.Reload(path);
    }

    #endregion Distribution Queue
}
