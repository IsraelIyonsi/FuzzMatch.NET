# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## 0.3.0

### Added

- .NET 10 support: the package now multi-targets `net8.0` and `net10.0`. Existing .NET 8 consumers are unaffected.

## [0.2.0] - 2026-08-21

### Added

- `Process.Dedupe`, mirroring thefuzz's `process.dedupe`: it collapses near-duplicate strings, keeping one survivor per cluster. Items whose similarity reaches `scoreCutoff` (default 70) under the scorer (`Fuzz.WRatio` by default, or any `Scorer` you pass) are treated as duplicates, and each cluster is reduced to its longest member, ties resolved to the earliest occurrence. Items with no near-duplicate survive as themselves, and survivors are returned in first-occurrence order. A generic `Dedupe<T>(items, selector, ...)` overload deduplicates any collection by projected text while returning the original elements, matching the `Extract` selector pattern.

## [0.1.1] - 2026-08-07

### Changed

- Corrected the processor-parity documentation. The default processor classifies characters by asking the .NET runtime for each code point's Unicode category, and .NET's Unicode data is newer than the table rapidfuzz embeds in its compiled `default_process`. As a result a small set of recently-assigned BMP code points (Arabic Extended-B, a few CJK ideographs, some Latin Extended-D and modifier letters, and additions to Telugu, Kannada, Tagalog, Balinese and Glagolitic) are classified as alphanumeric by FuzzMatch but as separators by rapidfuzz, which replaces them with a space. The previous wording that BMP text matched rapidfuzz exactly overstated this: the score kernels do match rapidfuzz exactly on identical processed input, but the preprocessing step itself can diverge on those points. Common BMP text is unaffected. Resolving the skew by pinning rapidfuzz's embedded table is a roadmap item; the processor's behavior is unchanged in this release.

### Added

- A code-point-level processor-parity regression test that freezes the known rapidfuzz-version-skew set. It asserts that each listed code point is classified as a letter (kept) by the default processor and that the divergence is visible in scorer output, so any future change to the .NET runtime's classification of these points, or to the divergence set, fails the test and forces a documentation and behavior review.
- Documented `Fuzz.PartialRatio`'s computational cost. It is `O(len1 * len2 * min(len1, len2))` because the shorter string is scored against every alignment window inside the longer one, which makes it unsuitable for very long inputs; `Fuzz.WRatio` inherits the cost when its length branch invokes the partial scorers. This is captured in XML `<remarks>` on both methods and in the README performance section. No length guard is added.

## [0.1.0] - 2026-08-04

### Added

- `Fuzz` scorer family with rapidfuzz semantics, all returning 0..100: `Ratio` (normalized Indel similarity, the fuzzywuzzy/rapidfuzz `ratio`), `PartialRatio` (optimal alignment of the shorter string inside the longer, exhaustive for needles of any length), `TokenSortRatio`, `TokenSetRatio`, `TokenRatio`, `PartialTokenSortRatio`, `PartialTokenSetRatio`, `PartialTokenRatio`, `WRatio` (rapidfuzz's weighted composite with the exact 0.95/0.9/0.6 scale rules and length-ratio branches), and `QRatio`. Every scorer takes an optional `scoreCutoff` (0..100, validated) that is threaded into the distance kernels as a genuine early exit, plus a `FuzzOptions` overload to disable (`FuzzOptions.Raw`) or replace the preprocessing.
- Default preprocessing via `Process.Default`: non-alphanumeric characters (everything outside Unicode categories Lu/Ll/Lt/Lm/Lo/Nd/Nl/No, including underscore) become spaces, ends are trimmed, and the result is lowercased with the invariant culture with U+0130 mapping to plain `i`, matching rapidfuzz's compiled `default_process`, verified character class by character class against it; interior whitespace is preserved. Returns the original instance when the input is already in processed form, keeping the `Ratio` hot path allocation-free. Raw-mode tokenization uses rapidfuzz's exact whitespace table (U+0085 and U+00A0 do not split, U+001C..U+001F do).
- `Distance` kernels, each with distance and `NormalizedSimilarity` variants and cutoff early exits: `Levenshtein` (uniform weights), `Indel`, `Jaro`, `JaroWinkler` (configurable `prefixWeight`, standard 0.1 default, 0..0.25 validated), `Hamming` (equal lengths required, `ArgumentException` otherwise), and `LcsSeq` (distance, LCS length via `LcsSeqSimilarity`, and normalized similarity). Integer cutoffs return `scoreCutoff + 1` when exceeded, exactly like rapidfuzz.
- `Process.ExtractOne`, `Process.Extract` (top `limit`, default 5), `Process.ExtractAll` (original order), and `Process.ExtractSorted`, over `IEnumerable<string>` or any `IEnumerable<T>` with a selector, returning `ExtractResult<T>` records carrying choice, score, and source index. Descending stable ordering with ties keeping choice order; `ExtractOne` threads the best score as a rising cutoff, and `Extract` keeps a bounded min-heap of `limit` candidates and raises the running cutoff from the worst kept score, mirroring rapidfuzz. Scorers are pluggable through the `Scorer` delegate, and every `Fuzz` scorer converts by method group; `Fuzz.WRatio` is the default.
- Bit-parallel kernels: Hyyrö/Myers bit-vector Levenshtein and Allison-Dix bit-vector LCS, single 64-bit word for patterns up to 64 UTF-16 code units and multi-word block variants with carry propagation beyond, common prefix/suffix trimming, stack-allocated pattern maps on the short path, pooled buffers on the block path. Zero bytes allocated on the `Fuzz.Ratio` hot path, asserted in the test suite with `GC.GetAllocatedBytesForCurrentThread`; roughly 4.5 million `Fuzz.Ratio` comparisons per second on the mixed short-pair corpus.
- Oracle test suite: about 10,000 expectations generated from rapidfuzz 3.14.5 (all ten scorers with default and raw processing, all distance metrics, cutoff behavior, and preprocessing vectors) pass within 1e-7, plus naive dynamic-programming cross-checks of the bit-parallel kernels on thousands of random pairs across the 64-bit word boundaries, cutoff-equivalence property tests, exhaustive-window cross-checks for `PartialRatio`, 1,000-pair hostile-input fuzzing (lone surrogates, RTL, control characters, 10,000-char strings) asserting no throws and scores always in range, and compile-as-pasted README samples.
- Fail-loud validation: null arguments throw `ArgumentNullException`, `scoreCutoff` outside 0..100 (scorers) or 0..1 (normalized distances) and `prefixWeight` outside 0..0.25 throw `ArgumentOutOfRangeException`, Hamming length mismatches throw `ArgumentException`, and null choices or a null-returning selector/processor throw instead of scoring garbage. A score exactly equal to `scoreCutoff` is always kept: the final cutoff gate compares the returned 0..100 value itself.
- Zero runtime dependencies; SourceLink (GitHub), deterministic CI builds, `.snupkg` symbol packages, the LICENSE file packed into the nupkg alongside the MIT license expression, a 3-OS CI matrix, and a publish workflow that polls the NuGet flat-container index after pushing and fails if the version never goes live.

### Documented divergences from rapidfuzz

The canonical list lives in the README section "Divergences from rapidfuzz": default-on preprocessing, threshold-equal scores always kept, `scoreCutoff` range validation, exhaustive long-needle `PartialRatio`, Hamming length strictness, the 0..0.25 `prefixWeight` range, and UTF-16 code-unit semantics. Anything not on that list matches rapidfuzz and is tested against it.
