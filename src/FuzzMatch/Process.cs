using FuzzMatch.Internal;

namespace FuzzMatch;

/// <summary>
/// Preprocessing and best-match extraction over collections of choices.
/// The extraction methods score every choice against a query with a <see cref="Scorer"/>
/// (<see cref="Fuzz.WRatio(string, string, double)"/> by default) and keep matches whose
/// score is at least <c>scoreCutoff</c>.
/// </summary>
public static class Process
{
    private const int DefaultExtractLimit = 5;
    private const double DefaultDedupeScoreCutoff = 70.0;
    private static readonly Scorer DefaultScorer = Fuzz.WRatio;

    /// <summary>
    /// The default preprocessor used by every <see cref="Fuzz"/> scorer: replaces each
    /// non-alphanumeric character with a space, trims spaces from both ends, and lowercases
    /// with the invariant culture. Alphanumeric means the Unicode letter and number categories
    /// (Lu, Ll, Lt, Lm, Lo, Nd, Nl, No); interior whitespace runs are preserved, not collapsed.
    /// </summary>
    public static string Default(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return DefaultProcessor.Process(input);
    }

    /// <summary>
    /// Returns the best match for <paramref name="query"/> among <paramref name="choices"/>,
    /// or null when no choice reaches <paramref name="scoreCutoff"/>. Ties keep the earliest choice.
    /// </summary>
    public static ExtractResult<string>? ExtractOne(
        string query,
        IEnumerable<string> choices,
        Scorer? scorer = null,
        double scoreCutoff = 0.0) =>
        ExtractOne(query, choices, IdentitySelector, scorer, scoreCutoff);

    /// <summary>
    /// Returns the best match for <paramref name="query"/> among <paramref name="choices"/>,
    /// comparing the text produced by <paramref name="selector"/>, or null when no choice reaches
    /// <paramref name="scoreCutoff"/>. Ties keep the earliest choice.
    /// </summary>
    public static ExtractResult<T>? ExtractOne<T>(
        string query,
        IEnumerable<T> choices,
        Func<T, string> selector,
        Scorer? scorer = null,
        double scoreCutoff = 0.0)
    {
        Validate(query, choices, selector, scoreCutoff);
        Scorer effectiveScorer = scorer ?? DefaultScorer;

        ExtractResult<T>? best = null;
        double runningCutoff = scoreCutoff;
        int index = 0;
        foreach (T choice in choices)
        {
            string text = SelectText(choice, selector, index);
            double score = effectiveScorer(query, text, runningCutoff);
            if (score >= runningCutoff && (best is null || score > best.Score))
            {
                best = new ExtractResult<T>(choice, score, index);
                runningCutoff = Math.Max(scoreCutoff, score);
            }

            index++;
        }

        return best;
    }

    /// <summary>
    /// Returns the best <paramref name="limit"/> matches, sorted by descending score.
    /// Equal scores keep the original choice order.
    /// </summary>
    public static IReadOnlyList<ExtractResult<string>> Extract(
        string query,
        IEnumerable<string> choices,
        int limit = DefaultExtractLimit,
        Scorer? scorer = null,
        double scoreCutoff = 0.0) =>
        Extract(query, choices, IdentitySelector, limit, scorer, scoreCutoff);

    /// <inheritdoc cref="Extract(string, IEnumerable{string}, int, Scorer, double)"/>
    public static IReadOnlyList<ExtractResult<T>> Extract<T>(
        string query,
        IEnumerable<T> choices,
        Func<T, string> selector,
        int limit = DefaultExtractLimit,
        Scorer? scorer = null,
        double scoreCutoff = 0.0)
    {
        if (limit < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "limit must be at least 1.");
        }

        Validate(query, choices, selector, scoreCutoff);
        Scorer effectiveScorer = scorer ?? DefaultScorer;

        var heap = new List<ExtractResult<T>>(limit);
        double runningCutoff = scoreCutoff;
        int index = 0;
        foreach (T choice in choices)
        {
            string text = SelectText(choice, selector, index);
            double score = effectiveScorer(query, text, runningCutoff);
            if (score >= runningCutoff)
            {
                var candidate = new ExtractResult<T>(choice, score, index);
                if (heap.Count < limit)
                {
                    HeapPush(heap, candidate);
                    if (heap.Count == limit)
                    {
                        runningCutoff = Math.Max(scoreCutoff, heap[0].Score);
                    }
                }
                else if (Outranks(candidate, heap[0]))
                {
                    HeapReplaceRoot(heap, candidate);
                    runningCutoff = Math.Max(scoreCutoff, heap[0].Score);
                }
            }

            index++;
        }

        SortByScoreDescending(heap);
        return heap;
    }

    /// <summary>
    /// Returns every match at or above <paramref name="scoreCutoff"/>, in the original choice order.
    /// </summary>
    public static IReadOnlyList<ExtractResult<string>> ExtractAll(
        string query,
        IEnumerable<string> choices,
        Scorer? scorer = null,
        double scoreCutoff = 0.0) =>
        ExtractAll(query, choices, IdentitySelector, scorer, scoreCutoff);

    /// <inheritdoc cref="ExtractAll(string, IEnumerable{string}, Scorer, double)"/>
    public static IReadOnlyList<ExtractResult<T>> ExtractAll<T>(
        string query,
        IEnumerable<T> choices,
        Func<T, string> selector,
        Scorer? scorer = null,
        double scoreCutoff = 0.0) =>
        Collect(query, choices, selector, scorer, scoreCutoff);

    /// <summary>
    /// Returns every match at or above <paramref name="scoreCutoff"/>, sorted by descending score.
    /// Equal scores keep the original choice order.
    /// </summary>
    public static IReadOnlyList<ExtractResult<string>> ExtractSorted(
        string query,
        IEnumerable<string> choices,
        Scorer? scorer = null,
        double scoreCutoff = 0.0) =>
        ExtractSorted(query, choices, IdentitySelector, scorer, scoreCutoff);

    /// <inheritdoc cref="ExtractSorted(string, IEnumerable{string}, Scorer, double)"/>
    public static IReadOnlyList<ExtractResult<T>> ExtractSorted<T>(
        string query,
        IEnumerable<T> choices,
        Func<T, string> selector,
        Scorer? scorer = null,
        double scoreCutoff = 0.0)
    {
        List<ExtractResult<T>> matches = Collect(query, choices, selector, scorer, scoreCutoff);
        SortByScoreDescending(matches);
        return matches;
    }

    /// <summary>
    /// Collapses near-duplicate strings to one representative each. Items whose similarity is at
    /// least <paramref name="scoreCutoff"/> under the scorer are treated as duplicates, and each such
    /// cluster is reduced to a single survivor: the longest string in it, ties resolved to the earliest
    /// occurrence. An item with no near-duplicates survives as itself. Survivors are returned in
    /// first-occurrence order.
    /// </summary>
    /// <param name="items">The strings to deduplicate.</param>
    /// <param name="scoreCutoff">Minimum similarity between 0 and 100 for two items to count as duplicates.</param>
    /// <param name="scorer">The scorer used to compare items, or null for <see cref="Fuzz.WRatio(string, string, double)"/>.</param>
    /// <returns>The surviving strings, one per cluster, in first-occurrence order.</returns>
    public static IReadOnlyList<string> Dedupe(
        IEnumerable<string> items,
        double scoreCutoff = DefaultDedupeScoreCutoff,
        Scorer? scorer = null) =>
        Dedupe(items, IdentitySelector, scoreCutoff, scorer);

    /// <summary>
    /// Collapses near-duplicate elements to one representative each, comparing the text produced by
    /// <paramref name="selector"/>. Elements whose text similarity is at least
    /// <paramref name="scoreCutoff"/> under the scorer are treated as duplicates, and each such cluster
    /// is reduced to a single survivor: the element with the longest text, ties resolved to the earliest
    /// occurrence. An element with no near-duplicates survives as itself. Survivors are returned in
    /// first-occurrence order.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="items">The elements to deduplicate.</param>
    /// <param name="selector">Projects each element to the text compared by the scorer.</param>
    /// <param name="scoreCutoff">Minimum similarity between 0 and 100 for two elements to count as duplicates.</param>
    /// <param name="scorer">The scorer used to compare items, or null for <see cref="Fuzz.WRatio(string, string, double)"/>.</param>
    /// <returns>The surviving elements, one per cluster, in first-occurrence order.</returns>
    public static IReadOnlyList<T> Dedupe<T>(
        IEnumerable<T> items,
        Func<T, string> selector,
        double scoreCutoff = DefaultDedupeScoreCutoff,
        Scorer? scorer = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(selector);
        ValidateScoreCutoff(scoreCutoff);
        Scorer effectiveScorer = scorer ?? DefaultScorer;

        IReadOnlyList<T> elements = items as IReadOnlyList<T> ?? [.. items];
        int count = elements.Count;
        var texts = new string[count];
        for (int i = 0; i < count; i++)
        {
            texts[i] = SelectText(elements[i], selector, i);
        }

        var survivors = new List<T>();
        var chosen = new HashSet<int>();
        for (int i = 0; i < count; i++)
        {
            int canonical = i;
            for (int j = 0; j < count; j++)
            {
                if (j != i
                    && effectiveScorer(texts[i], texts[j], scoreCutoff) >= scoreCutoff
                    && IsBetterSurvivor(texts[j], j, texts[canonical], canonical))
                {
                    canonical = j;
                }
            }

            if (chosen.Add(canonical))
            {
                survivors.Add(elements[canonical]);
            }
        }

        return survivors;
    }

    private static bool IsBetterSurvivor(string candidate, int candidateIndex, string current, int currentIndex) =>
        candidate.Length > current.Length
        || (candidate.Length == current.Length && candidateIndex < currentIndex);

    private static List<ExtractResult<T>> Collect<T>(
        string query,
        IEnumerable<T> choices,
        Func<T, string> selector,
        Scorer? scorer,
        double scoreCutoff)
    {
        Validate(query, choices, selector, scoreCutoff);
        Scorer effectiveScorer = scorer ?? DefaultScorer;

        List<ExtractResult<T>> matches = [];
        int index = 0;
        foreach (T choice in choices)
        {
            string text = SelectText(choice, selector, index);
            double score = effectiveScorer(query, text, scoreCutoff);
            if (score >= scoreCutoff)
            {
                matches.Add(new ExtractResult<T>(choice, score, index));
            }

            index++;
        }

        return matches;
    }

    private static bool Outranks<T>(ExtractResult<T> left, ExtractResult<T> right) =>
        left.Score > right.Score || (left.Score == right.Score && left.Index < right.Index);

    private static void HeapPush<T>(List<ExtractResult<T>> heap, ExtractResult<T> item)
    {
        heap.Add(item);
        int child = heap.Count - 1;
        while (child > 0)
        {
            int parent = (child - 1) / 2;
            if (!Outranks(heap[parent], heap[child]))
            {
                break;
            }

            (heap[parent], heap[child]) = (heap[child], heap[parent]);
            child = parent;
        }
    }

    private static void HeapReplaceRoot<T>(List<ExtractResult<T>> heap, ExtractResult<T> item)
    {
        heap[0] = item;
        int parent = 0;
        while (true)
        {
            int worst = parent;
            int left = 2 * parent + 1;
            int right = left + 1;
            if (left < heap.Count && Outranks(heap[worst], heap[left]))
            {
                worst = left;
            }

            if (right < heap.Count && Outranks(heap[worst], heap[right]))
            {
                worst = right;
            }

            if (worst == parent)
            {
                return;
            }

            (heap[parent], heap[worst]) = (heap[worst], heap[parent]);
            parent = worst;
        }
    }

    private static void SortByScoreDescending<T>(List<ExtractResult<T>> matches) =>
        matches.Sort(static (left, right) =>
        {
            int byScore = right.Score.CompareTo(left.Score);
            return byScore != 0 ? byScore : left.Index.CompareTo(right.Index);
        });

    private static void Validate<T>(
        string query,
        IEnumerable<T> choices,
        Func<T, string> selector,
        double scoreCutoff)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(selector);
        ValidateScoreCutoff(scoreCutoff);
    }

    private static void ValidateScoreCutoff(double scoreCutoff)
    {
        if (scoreCutoff is < 0.0 or > 100.0 || double.IsNaN(scoreCutoff))
        {
            throw new ArgumentOutOfRangeException(
                nameof(scoreCutoff), scoreCutoff, "scoreCutoff must be between 0 and 100.");
        }
    }

    private static string SelectText<T>(T choice, Func<T, string> selector, int index)
    {
        if (choice is null)
        {
            throw new ArgumentException($"choices must not contain null elements (index {index}).", "choices");
        }

        return selector(choice)
            ?? throw new InvalidOperationException($"The selector returned null for the choice at index {index}.");
    }

    private static string IdentitySelector(string choice) => choice;
}
