using Discord;
using Discord.Commands;
using PKHeX.Core;
using System.Linq;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Discord;

[Summary("Distribution Pool Module")]
public class PoolModule<T> : ModuleBase<SocketCommandContext> where T : PKM, new()
{
    [Command("pool")]
    [Summary("Displays the details of Pokémon files in the random pool.")]
    public async Task DisplayPoolCountAsync()
    {
        var me = SysCord<T>.Runner;
        var hub = me.Hub;
        var pool = hub.Ledy.Pool;
        var count = pool.Count;
        var surpriseNote = hub.Config.Folder.SeparateSurpriseTradeFolder
            ? $"\nSurprise Trade Pool Count: {hub.SurprisePool.Count}"
            : string.Empty;
        if (count is > 0 and < 20)
        {
            var lines = pool.Files.Select((z, i) => $"{i + 1:00}: {z.Key} = {(Species)z.Value.RequestInfo.Species}");
            var msg = string.Join("\n", lines);

            var embed = new EmbedBuilder();
            embed.AddField(x =>
            {
                x.Name = $"Count: {count}";
                x.Value = msg;
                x.IsInline = false;
            });
            if (hub.Config.Folder.SeparateSurpriseTradeFolder)
            {
                embed.AddField(x =>
                {
                    x.Name = "Surprise Trade Pool";
                    x.Value = $"Count: {hub.SurprisePool.Count}";
                    x.IsInline = false;
                });
            }
            await ReplyAsync("Pool Details", embed: embed.Build()).ConfigureAwait(false);
        }
        else
        {
            await ReplyAsync($"Pool Count: {count}{surpriseNote}").ConfigureAwait(false);
        }
    }

    [Command("poolReload")]
    [Summary("Reloads the bot pool from the setting's folder.")]
    [RequireSudo]
    public async Task ReloadPoolAsync()
    {
        var me = SysCord<T>.Runner;
        var hub = me.Hub;

        var pool = hub.Ledy.Pool.Reload(hub.Config.Folder.DistributeFolder);
        var surpriseReloaded = hub.Config.Folder.SeparateSurpriseTradeFolder && hub.ReloadSurprisePool();
        if (!pool && !surpriseReloaded)
            await ReplyAsync("Failed to reload from folder.").ConfigureAwait(false);
        else if (hub.Config.Folder.SeparateSurpriseTradeFolder)
            await ReplyAsync($"Reloaded from folders. Pool count: {hub.Ledy.Pool.Count} | Surprise Pool count: {hub.SurprisePool.Count}").ConfigureAwait(false);
        else
            await ReplyAsync($"Reloaded from folder. Pool count: {hub.Ledy.Pool.Count}").ConfigureAwait(false);
    }
}
