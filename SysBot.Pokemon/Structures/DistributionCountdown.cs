using PKHeX.Core;
using SysBot.Base;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SysBot.Pokemon;

/// <summary>
/// Which distribution trades get a countdown in the bot's echo channels.
/// </summary>
public enum DistributionCountdownMode
{
    Off,
    SurpriseTrade,
    LinkTradeDistribution,
    Both,
}

// a countdown before a distribution trade starts, after the Wonder
// Trade countdown in santacrab2's 3DS-PokeAutoBot (Bots/gen7/WTBot.cs). That bot
// posts the Pokémon with "Wonder trading in 15 seconds", waits ten seconds, posts
// 5, 4, 3, 2, 1 a second apart and then "wonder trade now" as it starts the
// search, so people watching can search at the same moment and be matched with
// the bot. Here the messages go through EchoUtil, so they reach the channels the
// bot echoes to ($aec in Discord), where each one is an embed (Post, Card);
// Twitch and YouTube get the same words as text. The lead time and how many
// numbers are posted are settings; the defaults are the 3DS bot's 15 seconds
// and 5 numbers.
public static class DistributionCountdown
{
    public const int MaxNumbers = 10;
    public const int MaxLeadSeconds = 120;

    public static bool AppliesTo(DistributionCountdownMode mode, bool surpriseTrade) => mode switch
    {
        DistributionCountdownMode.SurpriseTrade => surpriseTrade,
        DistributionCountdownMode.LinkTradeDistribution => !surpriseTrade,
        DistributionCountdownMode.Both => true,
        _ => false,
    };

    /// <summary>Numbers posted one a second at the end, kept within 0 to <see cref="MaxNumbers"/>.</summary>
    public static int ClampNumbers(int numbers) => Math.Clamp(numbers, 0, MaxNumbers);

    /// <summary>Seconds from the first message to "now", at least one per number posted.</summary>
    public static int ClampLead(int leadSeconds, int numbers) => Math.Clamp(leadSeconds, ClampNumbers(numbers), MaxLeadSeconds);

    /// <summary>
    /// The messages in order, each with how long to wait before posting it.
    /// The first goes out at once, the numbers go out a second apart, and the
    /// last ("now") goes out exactly the lead time after the first.
    /// </summary>
    public static IReadOnlyList<(TimeSpan Wait, string Message)> Plan(string headline, string now, int leadSeconds, int numbers)
    {
        numbers = ClampNumbers(numbers);
        var lead = ClampLead(leadSeconds, numbers);
        var plan = new List<(TimeSpan, string)> { (TimeSpan.Zero, headline) };
        var beforeNumbers = TimeSpan.FromSeconds(lead - numbers);
        if (numbers == 0)
        {
            plan.Add((beforeNumbers, now));
            return plan;
        }
        for (var i = numbers; i > 0; i--)
            plan.Add((i == numbers ? beforeNumbers : TimeSpan.FromSeconds(1), i.ToString()));
        plan.Add((TimeSpan.FromSeconds(1), now));
        return plan;
    }

    /// <summary>
    /// Posts each message in the plan after its wait. A message that can't be
    /// sent is skipped rather than holding up the trade. With <paramref name="ready"/>,
    /// the message after the first also waits for it, so the numbers only start
    /// once the bot is one press from searching: if the menus are slow, the
    /// count waits for them and "now" is never early.
    /// </summary>
    public static async Task RunAsync(IReadOnlyList<(TimeSpan Wait, string Message)> plan, Action<string> echo,
        Func<TimeSpan, CancellationToken, Task> delay, CancellationToken token, Task? ready = null)
    {
        for (var i = 0; i < plan.Count; i++)
        {
            var (wait, message) = plan[i];
            var waiting = wait > TimeSpan.Zero ? delay(wait, token) : Task.CompletedTask;
            if (i == 1 && ready is not null)
                waiting = Task.WhenAll(waiting, ready.WaitAsync(token));
            await waiting.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            try { echo(message); }
            catch { /* the trade matters more than the announcement */ }
        }
    }

    /// <summary>
    /// Starts a countdown that runs while the bot goes through the menus. Its
    /// first message goes out at once. Call <see cref="Counting.UntilNowAsync"/>
    /// when the bot is one press from searching, then make that press.
    /// </summary>
    public static Counting Start(IReadOnlyList<(TimeSpan Wait, string Message)> plan, Action<string> echo,
        Func<TimeSpan, CancellationToken, Task> delay, CancellationToken token) => new(plan, echo, delay, token);

    /// <summary>A countdown under way. Disposing it before "now" stops it quietly.</summary>
    public sealed class Counting : IAsyncDisposable
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource _stop;
        private readonly Task _run;

        internal Counting(IReadOnlyList<(TimeSpan Wait, string Message)> plan, Action<string> echo,
            Func<TimeSpan, CancellationToken, Task> delay, CancellationToken token)
        {
            _stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            _run = RunAsync(plan, echo, delay, _stop.Token, _ready.Task);
        }

        /// <summary>The bot is ready: the numbers may run. Completes once "now" is posted.</summary>
        public Task UntilNowAsync()
        {
            _ready.TrySetResult();
            return _run;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_run.IsCompleted)
            {
                _stop.Cancel();
                try { await _run.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }
            _stop.Dispose();
        }
    }

    // Embed colours, one for each part of the countdown.
    public const uint HeadlineColor = 0x3498DB;  // blue: what is coming
    public const uint NumberColor = 0xF1C40F;    // gold: 5, 4, 3, 2, 1
    public const uint NowColor = 0x2ECC71;       // green: search now
    public const uint ResultColor = 0x9B59B6;    // purple: what came back
    public const uint NoPartnerColor = 0x95A5A6; // grey: nobody this time

    private const string SetStart = "\n```\n";

    /// <summary>Posts one countdown message to the bot's echo channels, as an embed where the channel takes one.</summary>
    public static void Post(string message) => EchoCards.Echo(Card(message));

    /// <summary>
    /// A countdown message as a card: the headline's first line is the title and
    /// its set the body, a number or "now" is the title alone, and each part of
    /// the countdown has its own colour.
    /// </summary>
    public static EchoCard Card(string message)
    {
        var at = message.IndexOf(SetStart, StringComparison.Ordinal);
        var title = at < 0 ? message : message[..at];
        var body = at < 0 ? null : message[(at + 1)..];
        uint color;
        if (int.TryParse(message, out _))
            color = NumberColor;
        else if (message.StartsWith("Surprise Trade now", StringComparison.Ordinal) || message.StartsWith("Link Trade now", StringComparison.Ordinal))
            color = NowColor;
        else if (message.StartsWith("Surprise Trade done", StringComparison.Ordinal))
            color = ResultColor;
        else if (message == NoPartner)
            color = NoPartnerColor;
        else
            color = HeadlineColor;
        return new EchoCard(title, body, color);
    }

    /// <summary>The opening message: what is coming, how soon, and the Pokémon's set.</summary>
    public static string Headline(PKM pk, bool surpriseTrade, int leadSeconds, int numbers, string? code)
    {
        var lead = ClampLead(leadSeconds, numbers);
        var when = $"in {lead} second{(lead == 1 ? "" : "s")}";
        var title = surpriseTrade
            ? $"Surprise Trading {Describe(pk)} {when}! Start a Surprise Trade when the countdown ends."
            : code is null
                ? $"Link Trading {Describe(pk)} {when}, no code! Search Link Trade with no code when the countdown ends."
                : $"Link Trading {Describe(pk)} {when} on code {code}! Search with that code when the countdown ends.";
        var set = SetText(pk);
        return set.Length == 0 ? title : $"{title}\n```\n{set}\n```";
    }

    public static string Now(bool surpriseTrade, string? code) => surpriseTrade
        ? "Surprise Trade now!"
        : code is null ? "Link Trade now! No code." : $"Link Trade now! Code {code}.";

    /// <summary>A Link Trade code as players type it, "1234 5678".</summary>
    public static string FormatCode(int code) => $"{code:0000 0000}";

    public static string Received(PKM received, string trainer)
        => $"Surprise Trade done! {Describe(received)} came back from {(string.IsNullOrWhiteSpace(trainer) ? "a trainer" : trainer)}.";

    public const string NoPartner = "No Surprise Trade partner this time.";

    /// <summary>Species with a shiny mark, for one line of chat.</summary>
    public static string Describe(PKM pk)
    {
        if (pk.Species == 0)
            return "a Pokémon";
        var name = GameInfo.GetStrings("en").Species[pk.Species];
        return pk.IsShiny ? $"shiny {name}" : name;
    }

    /// <summary>
    /// The Showdown set, without a nickname, with the ball and the shiny kind
    /// added the way the 3DS bot shows them. Empty if the set can't be written.
    /// </summary>
    public static string SetText(PKM pk)
    {
        if (pk.Species == 0)
            return string.Empty;
        try
        {
            var copy = pk.Clone();
            copy.ClearNickname();
            var lines = ShowdownParsing.GetShowdownText(copy).Split('\n').Select(l => l.TrimEnd('\r')).ToList();

            if (copy.IsShiny)
            {
                var kind = copy is PK8 ? (copy.ShinyXor == 0 || copy.FatefulEncounter ? "Square" : "Star") : "Yes";
                var at = lines.FindIndex(l => l.StartsWith("Shiny:", StringComparison.Ordinal));
                if (at >= 0)
                    lines[at] = $"Shiny: {kind}";
                else
                    lines.Add($"Shiny: {kind}");
            }

            if (copy.Ball > (int)Ball.None && !lines.Any(l => l.StartsWith("Ball:", StringComparison.Ordinal)))
            {
                var ball = $"Ball: {(Ball)copy.Ball} Ball";
                var nature = lines.FindIndex(l => l.Contains("Nature", StringComparison.Ordinal));
                if (nature >= 0)
                    lines.Insert(nature, ball);
                else
                    lines.Add(ball);
            }

            if (copy.IsEgg)
                lines.Add("Pokémon is an egg");

            return string.Join("\n", lines).Trim();
        }
        catch
        {
            return string.Empty;
        }
    }
// the opening message as a card laid out like a Pokémon
    // summary, as Cam asked: the species with its gender and shiny mark as the
    // title, the Pokémon's sprite as the thumbnail, the trade and when it
    // starts, its details as labelled lines rather than a Showdown block, an
    // event section when it came from a Mystery Gift, and the OT, language and
    // origin game in small print. Channels that only take text still get the
    // headline as it was (PlainText).
    public const uint ShinyCardColor = 0xF1C40F;    // gold: a shiny Pokémon
    public const uint RegularCardColor = 0xDC143C;  // crimson: any other Pokémon

    /// <summary>
    /// Posts a countdown: the first message (the headline) as
    /// <paramref name="headline"/>, and every later one as <see cref="Post"/> does.
    /// </summary>
    public static Action<string> Poster(EchoCard headline)
    {
        var first = true;
        return message =>
        {
            if (first)
            {
                first = false;
                EchoCards.Echo(headline);
            }
            else
            {
                Post(message);
            }
        };
    }

    /// <summary>The opening message as a summary card. <paramref name="headline"/> is <see cref="Headline"/>'s text, kept for text-only channels.</summary>
    public static EchoCard HeadlineCard(PKM pk, bool surpriseTrade, int leadSeconds, int numbers, string? code, string headline)
    {
        if (pk.Species == 0)
            return Card(headline);

        var lead = ClampLead(leadSeconds, numbers);
        var lines = new List<string>
        {
            surpriseTrade
                ? $"**Surprise Trading in {lead}s!**"
                : code is null ? $"**Link Trading in {lead}s · No code**" : $"**Link Trading in {lead}s · Code {code}**",
        };

        var ev = FindEvent(pk);
        var nick = pk.IsNicknamed && !string.IsNullOrWhiteSpace(pk.Nickname) ? pk.Nickname : null;
        if (ev is not null)
            lines.Add(nick is null ? "**🎁 Event Pokémon**" : $"**🎁 Event Pokémon** · \"{nick}\"");
        else if (nick is not null)
            lines.Add($"**Nickname:** \"{nick}\"");
        lines.Add(string.Empty);

        // one labelled line per detail, laid out like a Pokémon
        // summary, as Cam asked after seeing the CrabBot Mew card.
        var strings = GameInfo.GetStrings("en");
        lines.Add($"**Level:** {pk.CurrentLevel}");
        lines.Add($"**Nature:** {Name(strings.Natures, (int)pk.Nature)}");
        if (pk is ITeraType tera)
        {
            var type = (int)tera.TeraType;
            if (type >= 0 && type < strings.Types.Count)
                lines.Add($"**Tera Type:** {strings.Types[type]}");
        }
        lines.Add($"**Ability:** {(pk.Ability == 0 ? "None" : Name(strings.Ability, pk.Ability))}");
        if (pk.Ball > 0)
            lines.Add($"**Ball:** {Name(strings.balllist, pk.Ball)}");
        if (pk.HeldItem > 0)
            lines.Add($"**Held Item:** {Name(strings.Item, pk.HeldItem)}");
        lines.Add($"**IVs:** {pk.IV_HP} / {pk.IV_ATK} / {pk.IV_DEF} / {pk.IV_SPA} / {pk.IV_SPD} / {pk.IV_SPE}");
        lines.Add("-# HP / Atk / Def / SpA / SpD / Spe");

        var moves = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0).Select(m => Name(strings.Move, m)).ToList();
        if (moves.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("__**MOVES**__");
            foreach (var move in moves)
                lines.Add($"*{move}*");
        }

        var game = GameName(pk.Version);
        if (ev is not null)
        {
            lines.Add(string.Empty);
            lines.Add("**🎁 Event Pokémon**");
            if (!string.IsNullOrWhiteSpace(ev.Value.Name))
                lines.Add($"**Event:** {ev.Value.Name}");
            if (!string.IsNullOrWhiteSpace(ev.Value.Available))
                lines.Add($"**Available:** {ev.Value.Available}");
            if (game.Length > 0)
                lines.Add($"**Game:** {game}");
        }

        lines.Add(string.Empty);
        lines.Add($"-# **OT:** {pk.OriginalTrainerName} ({pk.DisplayTID:000000})");
        var language = LanguageName(pk.Language);
        if (language.Length > 0)
            lines.Add($"-# **Language:** {language}");
        if (pk.MetDate is { } met)
            lines.Add($"-# **Met Date:** {met:yyyy-MM-dd}");
        if (game.Length > 0)
            lines.Add($"-# **Origin Game:** {game}");

        var footer = surpriseTrade
            ? "Start a Surprise Trade when the countdown ends"
            : code is null
                ? "Search Link Trade with no code when the countdown ends"
                : $"Search Link Trade on code {code} when the countdown ends";

        string? sprite = null;
        try { sprite = Helpers.TradeExtensions<PK9>.PokeImg(pk, false, false); }
        catch { /* the card is fine without a sprite */ }

        return new EchoCard(SpeciesTitle(pk), string.Join("\n", lines), pk.IsShiny ? ShinyCardColor : RegularCardColor)
        {
            ThumbnailUrl = sprite,
            Footer = footer,
            PlainText = headline,
        };
    }

    /// <summary>Species, form, gender symbol (none if genderless) and a sparkle if shiny.</summary>
    public static string SpeciesTitle(PKM pk)
    {
        var strings = GameInfo.GetStrings("en");
        var title = Name(strings.Species, pk.Species);
        if (pk.Form != 0)
        {
            try
            {
                var form = FormConverter.GetStringFromForm(pk.Species, pk.Form, strings, pk.Context);
                if (!string.IsNullOrWhiteSpace(form))
                    title += form.StartsWith("-", StringComparison.Ordinal) ? $" ({form[1..]})" : $" {form}";
            }
            catch { /* just the species */ }
        }
        if (pk.Gender == 0)
            title += " ♂";
        else if (pk.Gender == 1)
            title += " ♀";
        if (pk.IsShiny)
            title += " ✨";
        return title;
    }

    private static string Name(IReadOnlyList<string> names, int index)
        => index >= 0 && index < names.Count ? names[index] : "?";

    /// <summary>The origin game, written out.</summary>
    public static string GameName(GameVersion version) => version switch
    {
        GameVersion.SL => "Scarlet",
        GameVersion.VL => "Violet",
        GameVersion.SW => "Sword",
        GameVersion.SH => "Shield",
        GameVersion.BD => "Brilliant Diamond",
        GameVersion.SP => "Shining Pearl",
        GameVersion.PLA => "Legends: Arceus",
        GameVersion.GP => "Let's Go, Pikachu!",
        GameVersion.GE => "Let's Go, Eevee!",
        GameVersion.GO => "Pokémon GO",
        GameVersion.ZA => "Legends: Z-A",
        GameVersion.SN => "Sun",
        GameVersion.MN => "Moon",
        GameVersion.US => "Ultra Sun",
        GameVersion.UM => "Ultra Moon",
        GameVersion.X => "X",
        GameVersion.Y => "Y",
        GameVersion.OR => "Omega Ruby",
        GameVersion.AS => "Alpha Sapphire",
        GameVersion.Any or GameVersion.Invalid => string.Empty,
        _ => version.ToString(),
    };

    private static string LanguageName(int language) => language switch
    {
        1 => "Japanese",
        2 => "English",
        3 => "French",
        4 => "Italian",
        5 => "German",
        7 => "Spanish",
        8 => "Korean",
        9 => "Chinese (Simplified)",
        10 => "Chinese (Traditional)",
        _ => string.Empty,
    };

    /// <summary>
    /// The event a Pokémon came from, if PKHeX matches it to a Mystery Gift (or
    /// it is marked as a fateful encounter). Never throws: a Pokémon whose
    /// legality can't be worked out is just shown without an event section.
    /// </summary>
    public static (string Name, string Available)? FindEvent(PKM pk)
    {
        try
        {
            var match = new LegalityAnalysis(pk).EncounterMatch;
            if (match is MysteryGift gift)
            {
                var name = gift.CardTitle?.Trim() ?? string.Empty;
                if (name.Length == 0)
                    name = CleanFileName(gift.FileName);
                return (name, Available(gift, pk));
            }
            if (pk.FatefulEncounter)
                return (string.Empty, pk.MetDate is { } met ? $"met {met:MMM d, yyyy}" : string.Empty);
            return null;
        }
        catch
        {
            return pk.FatefulEncounter ? (string.Empty, string.Empty) : null;
        }
    }

    /// <summary>"Card #: 0006 - Ground Tera Type Gyarados Gift.wc9" becomes "Ground Tera Type Gyarados Gift".</summary>
    private static string CleanFileName(string? file)
    {
        if (string.IsNullOrWhiteSpace(file))
            return string.Empty;
        var name = Path.GetFileNameWithoutExtension(file);
        var dash = name.IndexOf(" - ", StringComparison.Ordinal);
        return (dash >= 0 ? name[(dash + 3)..] : name).Trim();
    }

    /// <summary>
    /// When the event was distributed, from PKHeX's distribution windows
    /// (Switch and Let's Go gifts). Otherwise the day it was met, labelled so.
    /// </summary>
    private static string Available(MysteryGift gift, PKM pk)
    {
        DistributionWindow window = default;
        var found = gift switch
        {
            WC9 wc9 => EncounterServerDate.GetDistributionWindow(wc9, out window),
            WC8 wc8 => EncounterServerDate.GetDistributionWindow(wc8, out window),
            WA8 wa8 => EncounterServerDate.GetDistributionWindow(wa8, out window),
            WB8 wb8 => EncounterServerDate.GetDistributionWindow(wb8, out window),
            WB7 wb7 => EncounterServerDate.GetDistributionWindow(wb7, out window),
            WA9 wa9 => EncounterServerDate.GetDistributionWindow(wa9, out window),
            _ => false,
        };
        if (found)
        {
            return window.End is { } end
                ? $"{window.Start:MMM d, yyyy} – {end:MMM d, yyyy}"
                : $"from {window.Start:MMM d, yyyy}";
        }
        return pk.MetDate is { } met ? $"met {met:MMM d, yyyy}" : string.Empty;
    }
/// <summary>
    /// Starts the countdown for one outgoing Pokémon, posting the summary card
    /// first. Used by every game's distribution and Surprise Trade.
    /// </summary>
    public static Counting StartFor(PKM pk, bool surpriseTrade, int leadSeconds, int numbers, string? code, CancellationToken token)
    {
        var headline = Headline(pk, surpriseTrade, leadSeconds, numbers, code);
        var plan = Plan(headline, Now(surpriseTrade, code), leadSeconds, numbers);
        var card = HeadlineCard(pk, surpriseTrade, leadSeconds, numbers, code, headline);
        return Start(plan, Poster(card), Task.Delay, token);
    }

    /// <summary>Let's Go link codes are three picture stamps: "Pikachu · Eevee · Bulbasaur".</summary>
    public static string FormatPictocode(IEnumerable<Pictocodes>? stamps)
    {
        var list = stamps?.ToList();
        if (list is null || list.Count == 0)
            list = [Pictocodes.Pikachu, Pictocodes.Pikachu, Pictocodes.Pikachu];
        return string.Join(" · ", list.Select(s => s.ToString()));
    }
}

