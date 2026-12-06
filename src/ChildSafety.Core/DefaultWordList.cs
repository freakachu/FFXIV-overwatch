namespace ChildSafety;

/// <summary>
/// A short starting list. The parent edits it in the plugin config.
/// </summary>
public static class DefaultWordList
{
    public static IReadOnlyList<string> Words { get; } =
    [
        "fuck",
        "fucking",
        "sex",
        "sexy",
        "sexual",
        "porn",
        "hentai",
        "nsfw",
        "nude",
        "naked",
        "horny",
        "lewd",
        "erp",
        "dick",
        "cock",
        "penis",
        "pussy",
        "vagina",
        "boobs",
        "tits",
        "cum",
        "slut",
        "whore",
        "blowjob",
        "dildo",
        "onlyfans",
    ];

    public static IReadOnlyList<string> Patterns { get; } =
    [
        @"f[\W_]*u[\W_]*c[\W_]*k",
        @"p[\W_]*o[\W_]*r[\W_]*n",
        @"n[\W_]*s[\W_]*f[\W_]*w",
        @"h[\W_]*o[\W_]*r[\W_]*n[\W_]*y",
    ];
}
