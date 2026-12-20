using System;
using System.Runtime.CompilerServices;

namespace SysBot.Base;

/// <summary>A message with a title, an optional body and an optional colour (0xRRGGBB).</summary>
public sealed record EchoCard(string Title, string? Description = null, uint? Color = null)
{
    /// <summary>An image shown small at the top right of the embed, by URL. None when null.</summary>
    public string? ThumbnailUrl { get; init; }

    /// <summary>A short line at the bottom of the embed. None when null.</summary>
    public string? Footer { get; init; }

    /// <summary>
    /// What channels that only take text get instead of the title and body,
    /// when the body is laid out for Discord (bold, small print). Null for the
    /// title and body as they are.
    /// </summary>
    public string? PlainText { get; init; }

    /// <summary>The card as one plain message, for channels that only take text.</summary>
    public string ToText() => PlainText ?? (string.IsNullOrEmpty(Description) ? Title : $"{Title}\n{Description}");
}

public static class EchoCards
{
    // The card sender for each text forwarder that can also show cards. Keyed by
    // the forwarder itself, so a removed forwarder takes its card sender with it.
    private static readonly ConditionalWeakTable<Action<string>, Action<EchoCard>> Senders = new();

    /// <summary>
    /// Lets <paramref name="forwarder"/>, already in <see cref="EchoUtil.Forwarders"/>,
    /// show cards with <paramref name="card"/> instead of as text.
    /// </summary>
    public static void AddSender(Action<string> forwarder, Action<EchoCard> card) => Senders.AddOrUpdate(forwarder, card);

    /// <summary>
    /// Sends <paramref name="card"/> to the channels <see cref="EchoUtil.Echo"/>
    /// reaches: as a card where the channel can show one, and as text everywhere else.
    /// </summary>
    public static void Echo(EchoCard card)
    {
        var text = card.ToText();
        foreach (var fwd in EchoUtil.Forwarders)
        {
            try
            {
                if (Senders.TryGetValue(fwd, out var send))
                    send(card);
                else
                    fwd(text);
            }
            catch (Exception ex)
            {
                LogUtil.LogInfo($"Exception: {ex} occurred while trying to echo: {text} to the forwarder: {fwd}", "Echo");
                LogUtil.LogSafe(ex, "Echo");
            }
        }
        LogUtil.LogInfo(text, "Echo");
    }
}
