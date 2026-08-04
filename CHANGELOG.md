# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - 2026-08-04

### Added

- `Fuzz` scorer family with rapidfuzz semantics, all returning 0..100: `Ratio` (normalized Indel similarity, the fuzzywuzzy/rapidfuzz `ratio`), `PartialRatio` (optimal alignment of the shorter string inside the longer, exhaustive for needles of any length), `TokenSortRatio`, `TokenSetRatio`, `TokenRatio`, `PartialTokenSortRatio`, `PartialTokenSetRatio`, `PartialTokenRatio`, `WRatio` (rapidfuzz's weighted composite with the exact 0.95/0.9/0.6 scale rules and length-ratio branches), and `QRatio`. Every scorer takes an optional `scoreCutoff` (0..100, validated) that is threaded into the distance kernels as a genuine early exit, plus a `FuzzOptions` overload to disable (`FuzzOptions.Raw`) or replace the preprocessing.
- Default preprocessing via `Process.Default`: non-alphanumeric characters (everything outside Unicode categories Lu/Ll/Lt/Lm/Lo/Nd/Nl/No, including underscore) become spaces, ends are trimmed, and the result is lowercased with the invariant culture; interior whitespace is preserved, matching rapidfuzz's `default_process`. Returns the original instance when the input is already in processed form, keeping the `Ratio` hot path allocation-free.
- `Distance` kernels, each with distance and `NormalizedSimilarity` variants and cutoff early exits: `Levenshtein` (uniform weights), `Indel`, `Jaro`, `JaroWinkler` (configurable `prefixWeight`, standard 0.1 default, 0..1 validated), `Hamming` (equal lengths required, `ArgumentException` otherwise), and `LcsSeq` (distance, LCS length via `LcsSeqSimilarity`, and normalized similarity). Integer cutoffs return `scoreCutoff + 1` when exceeded, exactly like rapidfuzz.
- `Process.ExtractOne`, `Process.Extract` (top `limit`, default 5), `Process.ExtractAll` (original order), and `Process.ExtractSorted`, over `IEnumerable<string>` or any `IEnumerable<T>` with a selector, returning `ExtractResult<T>` records carrying choice, score, and source index. Descending stable ordering with ties keeping choice order; `ExtractOne` threads the best score as a rising cutoff. Scorers are pluggable through the `Scorer` delegate, and every `Fuzz` scorer converts by method group; `Fuzz.WRatio` is the default.
- Bit-parallel kernels: Hyyroe/Myers bit-vector Levenshtein and Allison-Dix bit-vector LCS, single 64-bit word for patterns up to 64 UTF-16 code units and multi-word block variants with carry propagation beyond, common prefix/suffix trimming, stack-allocated pattern maps on the short path, pooled buffers on the block path. Zero bytes allocated on the `Fuzz.Ratio` hot path, asserted in the test suite with `GC.GetAllocatedBytesForCurrentThread`; roughly 4.5 million `Fuzz.Ratio` comparisons per second on the mixed short-pair corpus.
- Oracle test suite: about 10,000 expectations generated from rapidfuzz 3.14.5 (all ten scorers with default and raw processing, all distance metrics, cutoff behavior, and preprocessing vectors) pass within 1e-7, plus naive dynamic-programming cross-checks of the bit-parallel kernels on thousands of random pairs across the 64-bit word boundaries, cutoff-equivalence property tests, exhaustive-window cross-checks for `PartialRatio`, 1,000-pair hostile-input fuzzing (lone surrogates, RTL, control characters, 10,000-char strings) asserting no throws and scores always in range, and compile-as-pasted README samples.
- Fail-loud validation: null arguments throw `ArgumentNullException`, `scoreCutoff` outside 0..100 (scorers) or 0..1 (normalized distances) throws `ArgumentOutOfRangeException`, Hamming length mismatches throw `ArgumentException`, and null choices or a null-returning selector/processor throw instead of scoring garbage.
- Zero runtime dependencies; SourceLink (GitHub), deterministic CI builds, `.snupkg` symbol packages, the LICENSE file packed into the nupkg alongside the MIT license expression, a 3-OS CI matrix, and a publish workflow that polls the NuGet flat-container index after pushing and fails if the version never goes live.

### Documented divergences from rapidfuzz

- Preprocessing is on by default (rapidfuzz 3.x made it opt-in); disable with `FuzzOptions.Raw`.
- `PartialRatio` evaluates every alignment for needles longer than 64 code units instead of approximating via matching blocks, so it can return a slightly higher (more accurate) score there.
- `Distance.Hamming` throws on length mismatch instead of padding.
- Strings are compared as UTF-16 code units ordinally; astral-plane characters count as two units.
