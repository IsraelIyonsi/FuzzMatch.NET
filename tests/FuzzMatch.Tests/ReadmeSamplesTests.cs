namespace FuzzMatch.Tests;

public sealed class ReadmeSamplesTests
{
    private sealed record Customer(int Id, string Name);

    [Fact]
    public void Lead_sample()
    {
        var match = Process.ExtractOne("new yrok", new[] { "New York", "Newark", "Boston" });
        Assert.NotNull(match);
        Assert.Equal("New York", match.Choice);
        Assert.Equal(87.5, match.Score);
    }

    [Fact]
    public void Quickstart_scorer_samples()
    {
        Assert.Equal(100.0, Fuzz.Ratio("this is a test", "this is a test!"));
        Assert.Equal(96.55172413793103, Fuzz.Ratio("this is a test", "this is a test!", FuzzOptions.Raw));
        Assert.Equal(100.0, Fuzz.TokenSortRatio("fuzzy wuzzy was a bear", "wuzzy fuzzy was a bear"));
        Assert.Equal(85.5, Fuzz.WRatio("mariners vs angels", "los angeles angels of anaheim at seattle mariners"));
    }

    [Fact]
    public void Customer_dedup_sample()
    {
        Customer[] customers =
        [
            new(1, "Chidi Okonkwo"),
            new(2, "Chidi Okonkwo Ltd"),
            new(3, "Adaeze Nwosu"),
            new(4, "C. Okonkwo"),
            new(5, "Okonkwo Chidi"),
        ];

        var duplicates = Process.Extract(
            "Chidi Okonkwo", customers, c => c.Name, limit: 3, scoreCutoff: 85.0);

        Assert.Equal(3, duplicates.Count);
        Assert.Equal((1, 100.0, 0), (duplicates[0].Choice.Id, duplicates[0].Score, duplicates[0].Index));
        Assert.Equal((2, 95.0, 1), (duplicates[1].Choice.Id, duplicates[1].Score, duplicates[1].Index));
        Assert.Equal((5, 95.0, 4), (duplicates[2].Choice.Id, duplicates[2].Score, duplicates[2].Index));
    }

    [Fact]
    public void Dedupe_sample()
    {
        var names = new[] { "Frodo Baggins", "Frodo Baggin", "Bilbo Baggins", "Bilbo Baggins " };

        var unique = Process.Dedupe(names, scoreCutoff: 90);

        Assert.Equal(["Frodo Baggins", "Bilbo Baggins "], unique);
    }

    [Fact]
    public void Extract_supports_scorer_method_groups()
    {
        var result = Process.ExtractOne("query", ["query"], scorer: Fuzz.TokenSetRatio);
        Assert.NotNull(result);
        Assert.Equal(100.0, result.Score);
    }

    [Fact]
    public void Scorer_table_sample_values()
    {
        const string s1 = "new york mets vs atlanta braves";
        const string s2 = "atlanta braves vs new york mets";
        Assert.Equal(45.2, Fuzz.Ratio(s1, s2), 1);
        Assert.Equal(62.2, Fuzz.PartialRatio(s1, s2), 1);
        Assert.Equal(100.0, Fuzz.TokenSortRatio(s1, s2));
        Assert.Equal(100.0, Fuzz.TokenSetRatio(s1, s2));
        Assert.Equal(100.0, Fuzz.TokenRatio(s1, s2));
        Assert.Equal(100.0, Fuzz.PartialTokenSortRatio(s1, s2));
        Assert.Equal(100.0, Fuzz.PartialTokenSetRatio(s1, s2));
        Assert.Equal(100.0, Fuzz.PartialTokenRatio(s1, s2));
        Assert.Equal(95.0, Fuzz.WRatio(s1, s2));
        Assert.Equal(45.2, Fuzz.QRatio(s1, s2), 1);
    }

    [Fact]
    public void Preprocessing_samples()
    {
        Assert.Equal("hello    world 1", Process.Default("Hello,   World_1!  "));
        Assert.Equal(100.0, Fuzz.Ratio("Hello!", "hello"));
        Assert.True(Fuzz.Ratio("Hello!", "hello", FuzzOptions.Raw) < 100.0);
        Assert.Equal(100.0, Fuzz.Ratio("a", "A", new FuzzOptions { Processor = s => s.ToUpperInvariant() }));
    }

    [Fact]
    public void Distance_samples()
    {
        Assert.Equal(3, Distance.Levenshtein("kitten", "sitting"));
        Assert.Equal(0.5714285714285714, Distance.LevenshteinNormalizedSimilarity("kitten", "sitting"));
        Assert.Equal(3, Distance.Indel("lewenstein", "levenshtein"));
        Assert.Equal(0.9611111111111111, Distance.JaroWinklerNormalizedSimilarity("MARTHA", "MARHTA"), 15);
        Assert.Equal(3, Distance.LcsSeqSimilarity("abcd", "bcdE"));
        Assert.Equal(3, Distance.Hamming("karolin", "kathrin"));
    }

    [Fact]
    public void Empty_string_notes()
    {
        Assert.Equal(100.0, Fuzz.Ratio("", ""));
        Assert.Equal(0.0, Fuzz.Ratio("a", ""));
        Assert.Equal(100.0, Fuzz.PartialRatio("", ""));
        Assert.Equal(0.0, Fuzz.PartialRatio("a", ""));
        Assert.Equal(0.0, Fuzz.PartialRatio("", "a"));
        Assert.Equal(0.0, Fuzz.WRatio("", ""));
        Assert.Equal(0.0, Fuzz.QRatio("", ""));
        Assert.Equal(0.0, Fuzz.TokenSetRatio("", ""));
    }

    [Fact]
    public void Name_matching_honesty_claims()
    {
        Assert.True(Fuzz.WRatio("Chidi Okonkwo", "Chidi Okonkwo Ltd") >= 95.0);
        Assert.True(Fuzz.WRatio("Chidi Okonkwo", "Okonkwo Chidi") >= 95.0);
        Assert.Equal(95.0, Fuzz.WRatio("Mohammed Mohammed", "Mohammed Bello"));

        string[] candidates = ["Chidi Okonkwo", "Chidi Okonkwo Ltd", "C. Okonkwo"];
        var top = Process.ExtractOne("Chidi Okonkwo", candidates);
        Assert.NotNull(top);
        Assert.NotEqual("C. Okonkwo", top.Choice);
    }
}
