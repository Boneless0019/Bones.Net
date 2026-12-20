using PKHeX.Core;
using SysBot.Base;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SysBot.Pokemon.Discord;

internal sealed record FileRepostEventInfo(string Name, string? Games, string? Dates);

internal static class FileRepostEventDatabase
{
    private sealed class EventFile
    {
        [JsonPropertyName("gifts")]
        public Dictionary<string, RawGift>? Gifts { get; set; }
    }

    private sealed class RawGift
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("games")]
        public string? Games { get; set; }

        [JsonPropertyName("from")]
        public string? From { get; set; }

        [JsonPropertyName("to")]
        public string? To { get; set; }
    }

    private static readonly Lazy<Dictionary<string, RawGift>> Gifts = new(Load);

    private static Dictionary<string, RawGift> Load()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("SysBot.Pokemon.Discord.Resources.events.json");
            if (stream is null)
                return [];
            var parsed = JsonSerializer.Deserialize<EventFile>(stream);
            return parsed?.Gifts ?? [];
        }
        catch (Exception ex)
        {
            LogUtil.LogSafe(ex, nameof(FileRepostEventDatabase));
            return [];
        }
    }

    public static FileRepostEventInfo? Match(PKM pk)
    {
        if (!pk.FatefulEncounter)
            return null;

        var key = $"{pk.Species}:{pk.ID32}";
        if (!Gifts.Value.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw.Name))
            return null;

        return new FileRepostEventInfo(raw.Name, raw.Games, FormatDateRange(raw.From, raw.To));
    }

    private static string? FormatDateRange(string? from, string? to)
    {
        if (string.IsNullOrWhiteSpace(from))
            return null;
        if (!DateOnly.TryParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
            return null;
        if (string.IsNullOrWhiteSpace(to) || !DateOnly.TryParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
            return $"From {start.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}";

        return start.Year == end.Year
            ? $"{start.ToString("MMM d", CultureInfo.InvariantCulture)} to {end.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}"
            : $"{start.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)} to {end.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}";
    }
}
