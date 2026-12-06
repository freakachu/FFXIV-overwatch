using System.Text.RegularExpressions;

namespace ChildSafety;

public sealed class WordFilter
{
    public const int MaxWords = 200;
    public const int MaxWordLength = 64;
    public const int MaxPatterns = 40;
    public const int MaxPatternLength = 200;

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(50);

    private readonly Regex? words;
    private readonly List<Regex> patterns;

    private WordFilter(Regex? words, List<Regex> patterns, IReadOnlyList<string> patternErrors)
    {
        this.words = words;
        this.patterns = patterns;
        this.PatternErrors = patternErrors;
    }

    public IReadOnlyList<string> PatternErrors { get; }

    public static WordFilter Create(IEnumerable<string>? words, IEnumerable<string>? patterns)
    {
        var cleanedWords = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in words ?? [])
        {
            if (cleanedWords.Count >= MaxWords)
                break;

            var word = raw.Trim();
            if (word.Length == 0 || word.Length > MaxWordLength || !seen.Add(word))
                continue;

            cleanedWords.Add(word);
        }

        Regex? wordRegex = null;
        if (cleanedWords.Count > 0)
        {
            var body = string.Join("|", cleanedWords.Select(Regex.Escape));
            wordRegex = new Regex($@"\b(?:{body})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
        }

        var compiled = new List<Regex>();
        var errors = new List<string>();
        foreach (var raw in patterns ?? [])
        {
            if (compiled.Count >= MaxPatterns)
                break;

            var pattern = raw.Trim();
            if (pattern.Length == 0)
                continue;

            if (pattern.Length > MaxPatternLength)
            {
                errors.Add("Skipped a pattern longer than " + MaxPatternLength + " characters.");
                continue;
            }

            try
            {
                compiled.Add(new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout));
            }
            catch (ArgumentException)
            {
                errors.Add("Skipped an invalid pattern: " + pattern);
            }
        }

        return new WordFilter(wordRegex, compiled, errors);
    }

    public bool IsMatch(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        if (this.words is not null && TryMatch(this.words, text))
            return true;

        foreach (var pattern in this.patterns)
        {
            if (TryMatch(pattern, text))
                return true;
        }

        return false;
    }

    private static bool TryMatch(Regex regex, string text)
    {
        try
        {
            return regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
