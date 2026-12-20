using Discord;
using Discord.Commands;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Discord;

[Group("filerepost")]
[Alias("fr")]
[Summary("Configure File Repost Cards per channel.")]
[RequireSudo]
public class FileRepostModule : ModuleBase<SocketCommandContext>
{
    [Command("start")]
    [Alias("on", "add", "enable")]
    [Summary("Starts File Repost Cards in the current channel.")]
    public async Task StartAsync()
    {
        var cfg = SysCordSettings.Settings.FileRepost;
        cfg.Enabled = true;

        var id = Context.Channel.Id;
        var already = cfg.Channels.Contains(id);
        if (!already)
        {
            cfg.Channels.AddIfNew([new RemoteControlAccess
            {
                ID = id,
                Name = Context.Channel.Name,
                Comment = $"Added by {Context.User.Username} on {DateTime.Now:yyyy.MM.dd-HH:mm:ss}",
            }]);
        }

        var state = already ? "already active" : "started";
        await ReplyAsync(
            $"File Repost Cards {state} in <#{id}>.\n" +
            $"Legal files only: **{(cfg.LegalOnly ? "On" : "Off")}** · Delete original post: **{(cfg.DeleteOriginal ? "On" : "Off")}**"
        ).ConfigureAwait(false);
    }

    [Command("stop")]
    [Alias("off", "remove", "disable")]
    [Summary("Stops File Repost Cards in the current channel.")]
    public async Task StopAsync()
    {
        var cfg = SysCordSettings.Settings.FileRepost;
        var id = Context.Channel.Id;
        var removed = cfg.Channels.RemoveAll(z => z.ID == id);
        if (removed == 0)
        {
            await ReplyAsync($"File Repost Cards was not active in <#{id}>.").ConfigureAwait(false);
            return;
        }
        await ReplyAsync($"File Repost Cards stopped in <#{id}>.").ConfigureAwait(false);
    }

    [Command("status")]
    [Alias("info")]
    [Summary("Shows File Repost Cards status and active channels.")]
    public async Task StatusAsync()
    {
        var cfg = SysCordSettings.Settings.FileRepost;
        var activeHere = cfg.Enabled && cfg.Channels.Contains(Context.Channel.Id);
        var channels = cfg.Channels.List.Count == 0
            ? "None"
            : string.Join(", ", cfg.Channels.List.Select(c => $"<#{c.ID}>"));

        await ReplyAsync(
            $"**File Repost Cards**\n" +
            $"Global toggle: **{(cfg.Enabled ? "Enabled" : "Disabled")}**\n" +
            $"Active in this channel: **{(activeHere ? "Yes" : "No")}**\n" +
            $"Legal files only: **{(cfg.LegalOnly ? "On" : "Off")}**\n" +
            $"Delete original post: **{(cfg.DeleteOriginal ? "On" : "Off")}**\n" +
            $"Channels: {channels}"
        ).ConfigureAwait(false);
    }

    [Command("legalonly")]
    [Summary("Toggles or sets whether only legal Pokémon files are reposted.")]
    public async Task LegalOnlyAsync(bool? value = null)
    {
        var cfg = SysCordSettings.Settings.FileRepost;
        cfg.LegalOnly = value ?? !cfg.LegalOnly;
        await ReplyAsync($"File Repost Cards legal-only filter set to **{(cfg.LegalOnly ? "On" : "Off")}**.").ConfigureAwait(false);
    }

    [Command("deleteoriginal")]
    [Summary("Toggles or sets whether original user posts are deleted after reposting.")]
    public async Task DeleteOriginalAsync(bool? value = null)
    {
        var cfg = SysCordSettings.Settings.FileRepost;
        cfg.DeleteOriginal = value ?? !cfg.DeleteOriginal;
        await ReplyAsync($"File Repost Cards delete-original set to **{(cfg.DeleteOriginal ? "On" : "Off")}**.").ConfigureAwait(false);
    }
}
