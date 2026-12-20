using System.ComponentModel;

namespace SysBot.Pokemon;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class FileRepostSettings
{
    private const string Operation = nameof(Operation);

    public override string ToString() => Enabled ? $"Enabled ({Channels.List.Count} channel(s))" : "Disabled";

    [Category(Operation), Description("Enable File Repost Cards. When enabled, uploaded Pokémon files in configured channels are reposted as detail cards."), DisplayName("Enabled")]
    public bool Enabled { get; set; }

    [Category(Operation), Description("Channels where uploaded Pokémon files are reposted as detail cards. Use '@bot filerepost start' in a channel to add it."), DisplayName("Channels")]
    public RemoteControlAccessList Channels { get; set; } = new() { AllowIfEmpty = false };

    [Category(Operation), Description("When enabled, only Pokémon files that pass PKHeX legality checks are reposted. Illegal files are left untouched."), DisplayName("Legal Files Only")]
    public bool LegalOnly { get; set; } = true;

    [Category(Operation), Description("When enabled, deletes the original message after reposting the detail card and file (requires Manage Messages permission)."), DisplayName("Delete Original Post")]
    public bool DeleteOriginal { get; set; } = true;
}
