using PKHeX.Core;
using SysBot.Pokemon.Discord;
using SysBot.Pokemon.Reddit;
using SysBot.Pokemon.WinForms;
using System.Threading;
using System.Threading.Tasks;


namespace SysBot.Pokemon;

/// <summary>
/// Bot Environment implementation with Integrations added.
/// </summary>
public class PokeBotRunnerImpl<T> : PokeBotRunner<T> where T : PKM, new()
{
    private readonly ProgramConfig _config;
    public PokeBotRunnerImpl(PokeTradeHub<T> hub, BotFactory<T> fac) : base(hub, fac) { }
    public PokeBotRunnerImpl(PokeTradeHubConfig config, BotFactory<T> fac) : base(config, fac) { }



    protected override void AddIntegrations()
    {
        AddDiscordBot(Hub.Config.Discord.Token);
        AddRedditBot(Hub.Config.Reddit);
    }

    private void AddDiscordBot(string apiToken)
    {
        if (string.IsNullOrWhiteSpace(apiToken))
            return;

        var bot = new SysCord<T>(this, _config);
        Task.Run(() => bot.MainAsync(apiToken, CancellationToken.None));
    }

    private void AddRedditBot(RedditSettings cfg)
    {
        if (!cfg.Enabled)
            return;

        var bot = new RedditConnector<T>(Hub, cfg);
        bot.Start(CancellationToken.None);
    }

}
