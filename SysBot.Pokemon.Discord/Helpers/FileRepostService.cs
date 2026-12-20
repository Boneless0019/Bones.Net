using Discord;
using Discord.Net;
using Discord.WebSocket;
using PKHeX.Core;
using SysBot.Base;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SysBot.Pokemon.Discord;

internal static class FileRepostService
{
    private const int MaxFileSizeBytes = 65_536;
    private const uint NormalColor = 0x5865F2;
    private const uint ShinyColor = 0xFFC83D;
    private const string HomeSpriteBase = "https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/other/home";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pk3", ".pk4", ".pk5", ".pk6", ".pk7", ".pk8", ".pk9",
        ".pa8", ".pa9", ".pb7", ".pb8",
        ".ek3", ".ek4", ".ek5", ".ek6", ".ek7", ".ek8", ".ek9",
        ".ea8", ".ea9", ".eb7", ".eb8",
        ".bk4", ".ck3", ".xk3",
    };

    private static readonly Dictionary<string, string> TypeEmoji = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Normal"] = "⚪", ["Fighting"] = "🥊", ["Flying"] = "🪽", ["Poison"] = "☠️",
        ["Ground"] = "⛰️", ["Rock"] = "🪨", ["Bug"] = "🐛", ["Ghost"] = "👻",
        ["Steel"] = "⚙️", ["Fire"] = "🔥", ["Water"] = "💧", ["Grass"] = "🌿",
        ["Electric"] = "⚡", ["Psychic"] = "🔮", ["Ice"] = "❄️", ["Dragon"] = "🐉",
        ["Dark"] = "🌑", ["Fairy"] = "🧚", ["Stellar"] = "🌈",
    };

    public static async Task<bool> TryHandleMessageAsync(SocketUserMessage msg, DiscordSettings discord, ulong botUserId)
    {
        var cfg = discord.FileRepost;
        if (!cfg.Enabled)
            return false;
        if (msg.Author.IsBot || msg.Author.IsWebhook)
            return false;
        if (!cfg.Channels.Contains(msg.Channel.Id))
            return false;
        // Do not intercept bot commands that happen to attach a Pokémon file.
        if (msg.MentionedUsers.Any(u => u.Id == botUserId))
            return false;

        var candidates = msg.Attachments
            .Where(a => a.Size > 0 && a.Size <= MaxFileSizeBytes && SupportedExtensions.Contains(Path.GetExtension(a.Filename)))
            .ToList();

        if (candidates.Count == 0)
            return false;

        var postedAny = false;
        foreach (var att in candidates)
        {
            byte[] bytes;
            try
            {
                bytes = await Http.GetByteArrayAsync(att.Url).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogUtil.LogError($"FileRepost: failed to download {att.Filename}: {ex.Message}", nameof(FileRepostService));
                continue;
            }

            var pk = EntityFormat.GetFromBytes(bytes);
            if (pk is null || pk.Species == 0)
                continue;

            if (cfg.LegalOnly)
            {
                var la = new LegalityAnalysis(pk);
                if (!la.Valid)
                    continue;
            }

            var embed = BuildCard(pk, msg.Author);
            var cleanName = CleanFileName(pk, att.Filename);

            try
            {
                using var ms = new MemoryStream(bytes, writable: false);
                await msg.Channel.SendFileAsync(ms, cleanName, text: string.Empty, embed: embed).ConfigureAwait(false);
                postedAny = true;
            }
            catch (Exception ex)
            {
                LogUtil.LogError($"FileRepost: failed to send card for {att.Filename}: {ex.Message}", nameof(FileRepostService));
            }
        }

        if (postedAny && cfg.DeleteOriginal)
        {
            try
            {
                await msg.DeleteAsync().ConfigureAwait(false);
            }
            catch (HttpException ex) when (ex.DiscordCode == DiscordErrorCode.InsufficientPermissions)
            {
                LogUtil.LogInfo($"FileRepost: missing Manage Messages permission in #{msg.Channel.Name}; could not delete original post.", nameof(FileRepostService));
            }
            catch (Exception ex)
            {
                LogUtil.LogError($"FileRepost: failed to delete original message: {ex.Message}", nameof(FileRepostService));
            }
        }

        return postedAny;
    }

    internal static Embed BuildCard(PKM pk, SocketUser author)
    {
        var strings = GameInfo.GetStrings("en");
        var speciesName = pk.Species < strings.Species.Count ? strings.Species[pk.Species] : $"#{pk.Species}";
        var formName = GetFormName(pk, strings);
        var displayName = string.IsNullOrEmpty(formName) ? speciesName : $"{formName} {speciesName}";

        var gender = pk.Gender switch
        {
            0 => " ♂",
            1 => " ♀",
            _ => string.Empty,
        };

        var isSquare = pk.IsShiny && pk.ShinyXor == 0;
        var titlePrefix = pk.IsShiny ? "✨ " : string.Empty;
        var title = $"{titlePrefix}{displayName}{gender}";

        var badges = new List<string>();
        if (pk.FatefulEncounter)
            badges.Add("🎁 Event Pokémon");
        if (pk.IsShiny)
            badges.Add(isSquare ? "◼️ Square shiny" : "✨ Shiny");
        if (pk is IAlphaReadOnly { IsAlpha: true })
            badges.Add("🅰️ Alpha");
        if (pk is INoble { IsNoble: true })
            badges.Add("👑 Noble");
        if (pk.IsEgg)
            badges.Add("🥚 Egg");
        if (pk.IsNicknamed && !string.IsNullOrWhiteSpace(pk.Nickname) && !string.Equals(pk.Nickname, speciesName, StringComparison.OrdinalIgnoreCase))
            badges.Add($"“{pk.Nickname}”");

        var sb = new StringBuilder();
        if (badges.Count > 0)
            sb.AppendLine(string.Join("  ·  ", badges));

        // Basics
        var natureName = (int)pk.Nature < strings.Natures.Count ? strings.Natures[(int)pk.Nature] : pk.Nature.ToString();
        sb.AppendLine($"**Lv.** {pk.CurrentLevel}  ·  **Nature** {natureName}");

        if (pk.Ability > 0 && pk.Ability < strings.Ability.Count)
            sb.AppendLine($"**Ability** {strings.Ability[pk.Ability]}");

        var teraBall = new List<string>();
        if (pk is ITeraType tera)
        {
            var tType = tera.TeraType;
            var tIdx = (int)tType;
            var tName = tIdx == (int)MoveType.Any ? "Stellar" : (tIdx >= 0 && tIdx < strings.Types.Count ? strings.Types[tIdx] : tType.ToString());
            if (!string.IsNullOrWhiteSpace(tName))
            {
                var emoji = TypeEmoji.TryGetValue(tName, out var e) ? $"{e} " : string.Empty;
                teraBall.Add($"**Tera** {emoji}{tName}");
            }
        }
        if (pk.Ball > 0 && pk.Ball < strings.balllist.Length && !string.IsNullOrWhiteSpace(strings.balllist[pk.Ball]))
            teraBall.Add($"**Ball** {strings.balllist[pk.Ball]}");
        if (teraBall.Count > 0)
            sb.AppendLine(string.Join("  ·  ", teraBall));

        if (pk.HeldItem > 0 && pk.HeldItem < strings.Item.Count && !string.IsNullOrWhiteSpace(strings.Item[pk.HeldItem]))
            sb.AppendLine($"**Item** {strings.Item[pk.HeldItem]}");

        // IVs
        sb.AppendLine();
        var ivs = new[] { pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE };
        if (ivs.All(v => v == 31))
            sb.AppendLine("**IVs** 31 in every stat");
        else
            sb.AppendLine($"**IVs** {string.Join(" / ", ivs)} *(HP / Atk / Def / SpA / SpD / Spe)*");

        // Moves (2 per line)
        var moves = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }
            .Where(m => m > 0 && m < strings.Move.Count)
            .Select(m => strings.Move[m])
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .ToList();
        if (moves.Count > 0)
        {
            sb.AppendLine("**Moves**");
            for (var i = 0; i < moves.Count; i += 2)
            {
                var row = i + 1 < moves.Count ? $"{moves[i]} · {moves[i + 1]}" : moves[i];
                sb.AppendLine(row);
            }
        }

        // Mystery Gift Event match
        var ev = FileRepostEventDatabase.Match(pk);
        if (ev is not null)
        {
            sb.AppendLine();
            sb.AppendLine($"🎁 **{ev.Name}**");
            var evMeta = new List<string>();
            if (!string.IsNullOrWhiteSpace(ev.Games))
                evMeta.Add(ev.Games);
            if (!string.IsNullOrWhiteSpace(ev.Dates))
                evMeta.Add(ev.Dates);
            if (evMeta.Count > 0)
                sb.AppendLine($"*{string.Join(" · ", evMeta)}*");
        }

        // Trainer & origin metadata
        var trainerParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(pk.OriginalTrainerName))
            trainerParts.Add($"OT {pk.OriginalTrainerName}");
        trainerParts.Add($"ID {pk.DisplayTID:D6}");
        var lang = ((LanguageID)pk.Language).ToString();
        if (!string.IsNullOrWhiteSpace(lang) && lang != "Hacked")
            trainerParts.Add(lang);
        if (pk.MetDate is { } met)
            trainerParts.Add(met.ToString("MMM d, yyyy", CultureInfo.InvariantCulture));
        var origin = FormatGame(pk.Version);
        if (!string.IsNullOrWhiteSpace(origin))
            trainerParts.Add(origin);

        var footer = $"{string.Join(" · ", trainerParts)} · Posted by {author.Username}";

        var builder = new EmbedBuilder()
            .WithTitle(title)
            .WithDescription(sb.ToString().TrimEnd())
            .WithColor(new Color(pk.IsShiny ? ShinyColor : NormalColor))
            .WithThumbnailUrl(GetSpriteUrl(pk))
            .WithFooter(footer);

        return builder.Build();
    }

    private static string GetFormName(PKM pk, GameStrings strings)
    {
        if (pk.Form == 0)
            return string.Empty;
        try
        {
            var forms = FormConverter.GetFormList(pk.Species, strings.types, strings.forms, GameInfo.GenderSymbolASCII, pk.Context);
            if (pk.Form < forms.Length && !string.IsNullOrWhiteSpace(forms[pk.Form]))
                return forms[pk.Form];
        }
        catch { }
        return string.Empty;
    }

    private static string GetSpriteUrl(PKM pk) =>
        $"{HomeSpriteBase}/{(pk.IsShiny ? "shiny/" : string.Empty)}{pk.Species}.png";

    private static string CleanFileName(PKM pk, string originalName)
    {
        var ext = Path.GetExtension(originalName);
        if (string.IsNullOrWhiteSpace(ext))
            ext = $".{pk.Extension}";

        var strings = GameInfo.GetStrings("en");
        var species = pk.Species < strings.Species.Count ? strings.Species[pk.Species] : pk.Species.ToString(CultureInfo.InvariantCulture);
        var label = !string.IsNullOrWhiteSpace(pk.Nickname) ? pk.Nickname : species;
        var formPart = pk.Form > 0 ? $"-{pk.Form:D2}" : string.Empty;
        var shinyPart = pk.IsShiny ? " ★" : string.Empty;
        var raw = $"{pk.Species:D4}{formPart}{shinyPart} - {label} - {pk.EncryptionConstant:X8}{ext}";
        var safe = Regex.Replace(raw, @"[^A-Za-z0-9._ ★-]+", "_").Trim();
        return safe.Length > 100 ? safe[..100] : (string.IsNullOrWhiteSpace(safe) ? $"pokemon{ext}" : safe);
    }

    private static string FormatGame(GameVersion version) => version switch
    {
        GameVersion.SL => "Scarlet",
        GameVersion.VL => "Violet",
        GameVersion.SW => "Sword",
        GameVersion.SH => "Shield",
        GameVersion.BD => "Brilliant Diamond",
        GameVersion.SP => "Shining Pearl",
        GameVersion.PLA => "Legends: Arceus",
        GameVersion.ZA => "Legends: Z-A",
        GameVersion.GP => "Let's Go, Pikachu!",
        GameVersion.GE => "Let's Go, Eevee!",
        GameVersion.GO => "Pokémon GO",
        _ => version.ToString(),
    };
}
