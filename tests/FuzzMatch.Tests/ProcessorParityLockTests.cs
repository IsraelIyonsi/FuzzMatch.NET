using FuzzMatch.Internal;

namespace FuzzMatch.Tests;

// Locks the known divergence between FuzzMatch's default processor and rapidfuzz's
// compiled default_process. DefaultProcessor.IsAlphanumeric asks the .NET runtime for a
// code point's Unicode category, and .NET's Unicode data is newer than the table rapidfuzz
// embeds. The code points below are letters (Lo/Lu/Ll/Lm) in .NET, so FuzzMatch keeps them
// as characters, but they were unassigned in rapidfuzz's older embedded table, so rapidfuzz
// classifies them as separators and replaces them with a space. This makes a small set of
// recently-assigned BMP code points score differently between the two libraries.
//
// This test is a guardrail, not a rapidfuzz-vs-FuzzMatch snapshot (the .NET test suite cannot
// call rapidfuzz). It asserts the invariant that holds across the CI OS matrix: these points
// are letters in .NET and are therefore kept by DefaultProcessor. If a future .NET runtime
// reclassifies any of them, or the divergence set otherwise changes, this test fails and forces
// a review of the processor-parity documentation in README.md and CHANGELOG.md.
//
// Resolving the divergence (pinning rapidfuzz's exact embedded table) is a roadmap 0.2 item.
public sealed class ProcessorParityLockTests
{
    // Recently-assigned BMP letters that .NET keeps but rapidfuzz's older table drops.
    // Grouped by Unicode block; every entry is a letter in current .NET Unicode data.
    private static readonly int[] KnownVersionSkewCodePoints =
    [
        // Arabic Extended-B (U+0870..U+088E letters; U+0888 is a symbol and is excluded)
        0x0870, 0x0871, 0x0872, 0x0873, 0x0874, 0x0875, 0x0876, 0x0877,
        0x0878, 0x0879, 0x087A, 0x087B, 0x087C, 0x087D, 0x087E, 0x087F,
        0x0880, 0x0881, 0x0882, 0x0883, 0x0884, 0x0885, 0x0886, 0x0887,
        0x0889, 0x088A, 0x088B, 0x088C, 0x088D, 0x088E,

        // CJK Unified Ideographs additions
        0x9FFD, 0x9FFE, 0x9FFF,

        // Latin Extended-D additions
        0xA7C0, 0xA7D0, 0xA7D6, 0xA7D8,

        // Modifier letters (Latin Extended-D)
        0xA7F2, 0xA7F3, 0xA7F4,

        // Telugu, Kannada, Tagalog, Balinese, Glagolitic additions
        0x0C5D, 0x0CDD, 0x170D, 0x170E, 0x1B4C, 0x2C2F, 0x2C5F,
    ];

    public static TheoryData<int> VersionSkewCodePoints
    {
        get
        {
            var data = new TheoryData<int>();
            foreach (int codePoint in KnownVersionSkewCodePoints)
            {
                data.Add(codePoint);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(VersionSkewCodePoints))]
    public void Version_skew_code_point_is_classified_as_alphanumeric(int codePoint) =>
        Assert.True(
            DefaultProcessor.IsAlphanumeric((char)codePoint),
            $"U+{codePoint:X4} is expected to be alphanumeric (letter) in .NET Unicode data.");

    [Theory]
    [MemberData(nameof(VersionSkewCodePoints))]
    public void Version_skew_code_point_is_kept_by_default_processing(int codePoint)
    {
        // The point is kept (never replaced by a space, which is what rapidfuzz's older table does),
        // though a cased letter is still lowercased like any other letter.
        string input = "a" + (char)codePoint + "b";
        string processed = Process.Default(input);
        Assert.DoesNotContain(' ', processed);
        Assert.Equal(input.Length, processed.Length);
    }

    // Anchors the divergence to observable scorer behavior. rapidfuzz processes "foo鿿bar"
    // to "foo bar" (dropping U+9FFF) and returns 100.0 here; FuzzMatch keeps U+9FFF as a letter,
    // so the token stays glued and the score is far lower. This documents, not endorses, the gap.
    [Fact]
    public void Known_divergence_is_visible_in_token_set_ratio()
    {
        double score = Fuzz.TokenSetRatio("foo鿿bar", "bar foo");
        Assert.True(score < 50.0, $"Expected the glued-token divergence score, got {score}.");
    }
}
