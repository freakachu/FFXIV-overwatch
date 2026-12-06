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

    /// <summary>
    /// Patterns added after the first config version. Existing installs append these once.
    /// </summary>
    public static IReadOnlyList<string> PatternsAddedInVersion2 { get; } =
    [
        @"(?<!\p{L})(?=[^\s]{0,20}l)(?=[^\s]{0,20}g)(?=[^\s]{0,20}b)(?=[^\s]{0,20}t)(?:2[^\s\p{L}]{0,2}s[^\s\p{L}]{0,2}|[lgbtqia][^\s\p{L}]{0,2}){4,12}\+?(?!\p{L})",
        @"(?<!\S)(?=(?:[lgbtqia2s+][\W_]){0,14}l)(?=(?:[lgbtqia2s+][\W_]){0,14}g)(?=(?:[lgbtqia2s+][\W_]){0,14}b)(?=(?:[lgbtqia2s+][\W_]){0,14}t)(?:2[\W_]s[\W_]|[lgbtqia][\W_]){3,12}[lgbtqia+](?!\p{L})",
        @"how\s+old\s+are\s+you\b",
        @"what(?:['\u2019]?s|\s+is)\s+your\s+age\b",
        @"where\s+do\s+you\s+live\b",
        @"what(?:['\u2019]?s|\s+is)\s+your\s+name\b",
        @"what\s+grade\s+are\s+you(?:\s+in)?\b",
    ];

    public static IReadOnlyList<string> Patterns { get; } =
    [
        @"f[\W_]*u[\W_]*c[\W_]*k",
        @"p[\W_]*o[\W_]*r[\W_]*n",
        @"n[\W_]*s[\W_]*f[\W_]*w",
        @"h[\W_]*o[\W_]*r[\W_]*n[\W_]*y",
        .. PatternsAddedInVersion2,
    ];
}
