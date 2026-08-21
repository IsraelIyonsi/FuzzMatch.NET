namespace FuzzMatch.Tests;

public sealed class DedupeTests
{
    private sealed record Customer(int Id, string Name);

    [Fact]
    public void Dedupe_collapses_each_cluster_to_its_longest_member()
    {
        string[] items = ["Frodo Baggins", "Frodo Baggin", "Bilbo Baggins", "Bilbo Baggins "];

        IReadOnlyList<string> survivors = Process.Dedupe(items, scoreCutoff: 90.0);

        Assert.Equal(["Frodo Baggins", "Bilbo Baggins "], survivors);
    }

    [Fact]
    public void Dedupe_returns_input_unchanged_when_nothing_is_a_near_duplicate()
    {
        string[] items = ["apple", "banana", "cherry"];

        IReadOnlyList<string> survivors = Process.Dedupe(items, scoreCutoff: 90.0);

        Assert.Equal(items, survivors);
    }

    [Fact]
    public void Dedupe_collapses_exact_duplicates_to_one()
    {
        string[] items = ["hello", "hello", "hello"];

        IReadOnlyList<string> survivors = Process.Dedupe(items, scoreCutoff: 90.0);

        Assert.Equal(["hello"], survivors);
    }

    [Fact]
    public void Dedupe_breaks_length_ties_by_earliest_occurrence()
    {
        // Both members are five characters long and cluster together; the earliest wins.
        // Alphabetical order would prefer "xyzaa", so keeping "xyzab" proves the index tie-break.
        string[] items = ["xyzab", "xyzaa"];

        IReadOnlyList<string> survivors = Process.Dedupe(items, scoreCutoff: 80.0);

        Assert.Equal(["xyzab"], survivors);
    }

    [Fact]
    public void Dedupe_is_cutoff_sensitive_at_the_boundary()
    {
        // "apple pie" and "apple pies" score 94.7 against each other.
        string[] items = ["apple pie", "apple pies", "banana"];

        IReadOnlyList<string> aboveScore = Process.Dedupe(items, scoreCutoff: 95.0);
        IReadOnlyList<string> belowScore = Process.Dedupe(items, scoreCutoff: 90.0);

        Assert.Equal(["apple pie", "apple pies", "banana"], aboveScore);
        Assert.Equal(["apple pies", "banana"], belowScore);
    }

    [Fact]
    public void Dedupe_over_objects_uses_the_selector_and_keeps_the_element()
    {
        Customer[] customers =
        [
            new(1, "Chidi Okonkwo"),
            new(2, "Chidi Okonkwo"),
            new(3, "Adaeze Nwosu"),
        ];

        IReadOnlyList<Customer> survivors = Process.Dedupe(
            customers, static customer => customer.Name, scoreCutoff: 90.0);

        Assert.Equal([1, 3], survivors.Select(static customer => customer.Id));
    }

    [Fact]
    public void Dedupe_of_empty_input_is_empty() =>
        Assert.Empty(Process.Dedupe(Array.Empty<string>()));

    [Fact]
    public void Dedupe_of_a_single_item_returns_that_item() =>
        Assert.Equal(["solo"], Process.Dedupe(["solo"]));

    [Fact]
    public void Dedupe_default_cutoff_still_keeps_distinct_items()
    {
        string[] items = ["apple", "banana", "cherry"];

        Assert.Equal(items, Process.Dedupe(items));
    }

    [Fact]
    public void Dedupe_supports_a_custom_scorer()
    {
        string[] items = ["abcd", "abce", "wxyz"];

        IReadOnlyList<string> survivors = Process.Dedupe(items, scoreCutoff: 75.0, scorer: Fuzz.Ratio);

        Assert.Equal(["abcd", "wxyz"], survivors);
    }

    [Fact]
    public void Dedupe_null_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(static () => Process.Dedupe((IEnumerable<string>)null!));
        Assert.Throws<ArgumentNullException>(
            static () => Process.Dedupe(["a"], (Func<string, string>)null!));
    }

    [Fact]
    public void Dedupe_null_element_throws()
    {
        string[] items = ["ok", null!, "fine"];
        Assert.Throws<ArgumentException>(() => Process.Dedupe(items));
    }

    [Fact]
    public void Dedupe_invalid_cutoff_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(static () => Process.Dedupe(["a"], scoreCutoff: -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Process.Dedupe(["a"], scoreCutoff: 100.5));
    }
}
