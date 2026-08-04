namespace FuzzMatch.Tests;

public sealed class ExtractTests
{
    private sealed record Customer(int Id, string Name);

    private static readonly string[] Cities =
    [
        "new york",
        "newark",
        "york",
        "yorkshire",
        "san francisco",
    ];

    private static readonly Customer[] Customers =
    [
        new(1, "Chidi Okonkwo"),
        new(2, "Chidi Okonkwo Ltd"),
        new(3, "Adaeze Nwosu"),
        new(4, "C. Okonkwo"),
        new(5, "Okonkwo Chidi"),
    ];

    [Fact]
    public void ExtractOne_returns_the_best_match_with_its_index()
    {
        ExtractResult<string>? result = Process.ExtractOne("new york", Cities);
        Assert.NotNull(result);
        Assert.Equal("new york", result.Choice);
        Assert.Equal(0, result.Index);
        Assert.Equal(100.0, result.Score);
    }

    [Fact]
    public void ExtractOne_over_objects_uses_the_selector()
    {
        ExtractResult<Customer>? result = Process.ExtractOne(
            "okonkwo chidi", Customers, static customer => customer.Name);
        Assert.NotNull(result);
        Assert.Equal(5, result.Choice.Id);
        Assert.Equal(4, result.Index);
        Assert.Equal(100.0, result.Score);
    }

    [Fact]
    public void ExtractOne_keeps_the_first_choice_on_ties()
    {
        string[] choices = ["same", "same", "same"];
        ExtractResult<string>? result = Process.ExtractOne("same", choices);
        Assert.NotNull(result);
        Assert.Equal(0, result.Index);
    }

    [Fact]
    public void ExtractOne_returns_null_for_empty_choices() =>
        Assert.Null(Process.ExtractOne("query", Array.Empty<string>()));

    [Fact]
    public void ExtractOne_returns_null_when_nothing_reaches_the_cutoff() =>
        Assert.Null(Process.ExtractOne("zzzzz", Cities, scoreCutoff: 90.0));

    [Fact]
    public void ExtractOne_with_zero_cutoff_returns_a_result_even_for_zero_scores()
    {
        ExtractResult<string>? result = Process.ExtractOne("q", ["xxxxxxxx"]);
        Assert.NotNull(result);
        Assert.Equal(0.0, result.Score);
    }

    [Fact]
    public void Extract_returns_descending_scores_limited_to_limit()
    {
        IReadOnlyList<ExtractResult<string>> results = Process.Extract("york", Cities, limit: 3);
        Assert.Equal(3, results.Count);
        Assert.Equal("york", results[0].Choice);
        for (int i = 1; i < results.Count; i++)
        {
            Assert.True(results[i - 1].Score >= results[i].Score, "Results must be sorted by descending score.");
        }
    }

    [Fact]
    public void Extract_ties_preserve_choice_order()
    {
        string[] choices = ["twin", "twin", "other twin", "twin"];
        IReadOnlyList<ExtractResult<string>> results = Process.Extract("twin", choices, limit: 10);
        Assert.Equal(100.0, results[0].Score);
        Assert.Equal(0, results[0].Index);
        Assert.Equal(1, results[1].Index);
        Assert.Equal(3, results[2].Index);
    }

    [Fact]
    public void Extract_applies_the_cutoff()
    {
        IReadOnlyList<ExtractResult<string>> results = Process.Extract("new york", Cities, limit: 10, scoreCutoff: 80.0);
        Assert.All(results, static result => Assert.True(result.Score >= 80.0));
        Assert.Contains(results, static result => result.Choice == "new york");
        Assert.DoesNotContain(results, static result => result.Choice == "san francisco");
    }

    [Fact]
    public void ExtractAll_keeps_choice_order_and_applies_cutoff()
    {
        IReadOnlyList<ExtractResult<string>> results = Process.ExtractAll("york", Cities, scoreCutoff: 50.0);
        Assert.True(results.Count >= 2);
        for (int i = 1; i < results.Count; i++)
        {
            Assert.True(results[i - 1].Index < results[i].Index, "ExtractAll must preserve the original choice order.");
        }

        Assert.All(results, static result => Assert.True(result.Score >= 50.0));
    }

    [Fact]
    public void ExtractSorted_returns_everything_above_cutoff_sorted()
    {
        IReadOnlyList<ExtractResult<string>> results = Process.ExtractSorted("york", Cities);
        Assert.Equal(Cities.Length, results.Count);
        for (int i = 1; i < results.Count; i++)
        {
            bool ordered = results[i - 1].Score > results[i].Score
                || (results[i - 1].Score == results[i].Score && results[i - 1].Index < results[i].Index);
            Assert.True(ordered, "ExtractSorted must sort by score, then original order.");
        }
    }

    [Fact]
    public void Extract_supports_a_custom_scorer()
    {
        ExtractResult<string>? result = Process.ExtractOne("abcd", ["abce", "wxyz"], scorer: Fuzz.Ratio);
        Assert.NotNull(result);
        Assert.Equal("abce", result.Choice);
        Assert.Equal(75.0, result.Score);
    }

    [Fact]
    public void Extract_over_objects_finds_likely_duplicates()
    {
        IReadOnlyList<ExtractResult<Customer>> duplicates = Process.Extract(
            "Chidi Okonkwo", Customers, static customer => customer.Name, limit: 3, scoreCutoff: 85.0);
        Assert.True(duplicates.Count >= 2);
        Assert.Equal(1, duplicates[0].Choice.Id);
        Assert.All(duplicates, static duplicate => Assert.True(duplicate.Score >= 85.0));
    }

    [Fact]
    public void Extract_scorer_delegate_matches_all_fuzz_scorers()
    {
        Scorer[] scorers =
        [
            Fuzz.Ratio, Fuzz.PartialRatio, Fuzz.TokenSortRatio, Fuzz.TokenSetRatio, Fuzz.TokenRatio,
            Fuzz.PartialTokenSortRatio, Fuzz.PartialTokenSetRatio, Fuzz.PartialTokenRatio, Fuzz.WRatio, Fuzz.QRatio,
        ];
        foreach (Scorer scorer in scorers)
        {
            Assert.NotNull(Process.ExtractOne("query", ["query"], scorer: scorer));
        }
    }

    [Fact]
    public void Null_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(static () => Process.ExtractOne(null!, Cities));
        Assert.Throws<ArgumentNullException>(static () => Process.ExtractOne("q", (IEnumerable<string>)null!));
        Assert.Throws<ArgumentNullException>(static () => Process.ExtractOne("q", Customers, (Func<Customer, string>)null!));
        Assert.Throws<ArgumentNullException>(static () => Process.Extract(null!, Cities));
        Assert.Throws<ArgumentNullException>(static () => Process.ExtractAll(null!, Cities));
        Assert.Throws<ArgumentNullException>(static () => Process.ExtractSorted(null!, Cities));
    }

    [Fact]
    public void Null_choice_elements_throw()
    {
        string[] choices = ["ok", null!, "fine"];
        Assert.Throws<ArgumentException>(() => Process.ExtractOne("q", choices));
        Assert.Throws<ArgumentException>(() => Process.ExtractSorted("q", choices));
    }

    [Fact]
    public void Selector_returning_null_throws()
    {
        Assert.Throws<InvalidOperationException>(
            static () => Process.ExtractOne("q", Customers, static _ => null!));
    }

    [Fact]
    public void Invalid_limit_and_cutoff_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(static () => Process.Extract("q", Cities, limit: 0));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Process.ExtractOne("q", Cities, scoreCutoff: -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Process.ExtractOne("q", Cities, scoreCutoff: 100.5));
    }

    [Fact]
    public void Extract_heap_matches_full_sort_on_random_corpora_including_ties()
    {
        var random = new Random(90210);
        string[] vocabulary = ["alpha", "beta", "gamma", "delta", "twin", "twin twin", "other"];
        for (int trial = 0; trial < 60; trial++)
        {
            int count = random.Next(0, 60);
            var choices = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                choices.Add(vocabulary[random.Next(vocabulary.Length)] + (random.Next(3) == 0 ? " x" : ""));
            }

            string query = vocabulary[random.Next(vocabulary.Length)];
            int limit = random.Next(1, 8);
            double cutoff = random.Next(0, 4) == 0 ? random.Next(0, 101) : 0.0;

            IReadOnlyList<ExtractResult<string>> viaLimit = Process.Extract(
                query, choices, limit: limit, scoreCutoff: cutoff);
            IReadOnlyList<ExtractResult<string>> viaFullSort = Process.ExtractSorted(
                query, choices, scoreCutoff: cutoff);

            var expected = viaFullSort.Take(limit).ToList();
            Assert.Equal(expected.Count, viaLimit.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].Score, viaLimit[i].Score);
                Assert.Equal(expected[i].Index, viaLimit[i].Index);
                Assert.Equal(expected[i].Choice, viaLimit[i].Choice);
            }
        }
    }

    [Fact]
    public void ExtractOne_cutoff_keeps_equal_scores()
    {
        ExtractResult<string>? result = Process.ExtractOne("abcd", ["abce"], scorer: Fuzz.Ratio, scoreCutoff: 75.0);
        Assert.NotNull(result);
        Assert.Equal(75.0, result.Score);
    }
}
