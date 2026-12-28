# Enumlib.jl performance results

Andrew Cakebread · [Permuradix on GitHub](https://github.com/acakebread/Permuradix) · [Massive Hadron](https://massivehadron.com) · [acakebread@massivehadron.com](mailto:acakebread@massivehadron.com)

**8.43× throughput with default resource checks enabled.** Eight fixed-composition FCC jobs returned 147,371 structures in **708 ms**, down from **5,969 ms** upstream. Binary volumes 12 and 16 both exceeded **12×**. The structure counts and ordered checksums matched at every stage.

| Implementation | Eight jobs | Speedup over upstream | Time saved |
|---|---:|---:|---:|
| Upstream `9d40342` | 5,968.871 ms | 1.00× | — |
| [Codec v2 · PR #6](https://github.com/glwhart/Enumlib.jl/pull/6) | 3,608.519 ms | 1.65× | 39.5% |
| [Resource check · PR #7](https://github.com/glwhart/Enumlib.jl/pull/7) | 3,162.146 ms | 1.89× | 47.0% |
| [Both changes](RESOURCE_CHECK.md) | 707.909 ms | 8.43× | 88.1% |

The [follow-up results and reproduction instructions](RESOURCE_CHECK.md) cover the additional **5.10×** over PR #6. The original PR covers the codec changes below. Both sets of measurements use Julia 1.13.5 on Windows with one thread. Workload mix matters, especially for unrestricted enumeration.

## Resource check · PR #7

[PR text](PR7_BODY.md) · [Recorded dashboard](fcc.html) · [Live Julia demo](https://github.com/acakebread/Enumlib.jl/tree/70b15cde820acbf7765862a5127fe02b9633d454/bench/speedups/fcc) · [Submission bundle](resource-check-v2.bundle)

Open `fcc.html` in a browser to compare all four versions and export individual samples. See [the live demo setup](RESOURCE_CHECK.md#live-demo) to time Julia on your own machine.

## Codec v2 · PR #6

[PR text](PR_BODY.md) · [Measurements](measurements.txt) · [Codec Git bundle](codec-v2.bundle) · [Enumlib license](LICENSE)

**13.63× throughput on 98,304 verified public round trips**, including the time to compare every decoded site. Each of the six inventories received the same number of calls.

### Public API

The benchmark uses 8/8, 15/17, 4/4/4, 6/6/6, 4/20 and 10/10. Each batch uses the same shuffled inputs for both revisions. The timer covers hash, unhash, and the equality check. Each row gives the median of ten warmed batches in one process, alternating the order of the revisions. The reference functions come directly from the base checkout.

| Verified round trips | Upstream ms | Candidate ms | Throughput | Time saved |
|---:|---:|---:|---:|---:|
| 1,536 | 5.595 | 0.426 | 13.14× | 92.4% |
| 24,576 | 90.740 | 6.666 | 13.61× | 92.7% |
| 98,304 | 364.866 | 26.762 | 13.63× | 92.7% |

The speedup held across batch sizes. In separate per-inventory timings the arithmetic mean of the six verified round trip time reductions was **89.0%**, ranging from 79.6% to 97.0%. The elapsed time for an entire batch gives more weight to expensive operations. See the [individual measurements](PR_BODY.md#measurements) for the differences between ranking and decoding.

### Default FCC jobs with the codec change alone

`default_batch.jl` measures `enumerate_structures` with the default algorithm, memory budget and resource checks. It runs the six binary volumes from sections 2 and 6 of Enumlib's benchmark suite and two ternary volumes. Each job uses equal concentrations. Figures are medians of five warmed runs. The batch median uses the sum of all eight calls within each run. Output verification happens outside the timer.

| Species / volume | Structures | Upstream ms | Candidate ms | Throughput |
|---|---:|---:|---:|---:|
| 2 / 4 | 5 | 3.172 | 3.277 | 0.97× |
| 2 / 8 | 94 | 56.129 | 54.638 | 1.03× |
| 2 / 12 | 1552 | 283.674 | 254.098 | 1.12× |
| 2 / 14 | 3610 | 190.484 | 137.735 | 1.38× |
| 2 / 16 | 18425 | 1613.457 | 1217.899 | 1.32× |
| 2 / 18 | 75498 | 2627.359 | 1196.080 | 2.20× |
| 3 / 9 | 1061 | 52.895 | 45.931 | 1.15× |
| 3 / 12 | 47126 | 1132.601 | 689.946 | 1.64× |
| Whole batch | — | 5968.871 | 3608.519 | 1.65× |

The ordered checksums include the supercell ID, orbit size and site labels. All eight matched upstream. The smaller jobs show the limits of this change. The resource estimate, symmetry handling and other work still take time. Unrestricted enumeration generally uses a separate algorithm.

### Codec version history

The [incremental bundle](codec-v2.bundle) contains the `faster-multinomial-codec` branch and both submission tags. It requires the upstream base `9d4034229a8b18a6ef5835fa844e386297eb17a2`. The tags identify review snapshots of the patch for Enumlib.jl 0.6.0.

| Commit | Snapshot |
|---|---|
| `b1269c5` | Original experiment with costly per-call setup |
| `5e590f2` | `submission/enumlib-multinomial-v1` fixes the public API and adds tests and benchmarks |
| `3cdb9f0` | `submission/enumlib-multinomial-v2` adds author credit and complete round trip timings. The executable codec is identical to v1. |

Bundle SHA-256 is `6613CC70FF32BDC6FAF7B5E3032BE411B98F9F613E60D11D504E945698A18113`. A restore into a separate bare clone of the base passed `git fsck --full` and produced the same v2 tree.

### Reproduce the codec comparison

From a clean [Enumlib.jl](https://github.com/glwhart/Enumlib.jl) clone containing the base commit, set `$submission` to the folder containing this README. The examples use PowerShell with Julia on PATH. The first block is only for restoring from the bundle. Use fresh worktree directories.

```powershell
$submission = 'C:\GIT\MassiveHadron\Permuradix\submissions\Enumlib.jl'
git bundle verify "$submission\codec-v2.bundle"
git fetch "$submission\codec-v2.bundle" 'refs/tags/submission/*:refs/tags/submission/*'
git worktree add --detach ../Enumlib-upstream 9d40342
git worktree add --detach ../Enumlib-v2 submission/enumlib-multinomial-v2
```

Use the same Julia runtime and dependency versions in both checkouts. The recorded Windows runs used Julia 1.13.5 with one thread and matching manifests.

```powershell
$baseDir = '../Enumlib-upstream'
$candidateDir = '../Enumlib-v2'
foreach ($checkout in @($baseDir, $candidateDir)) {
    julia --startup-file=no --threads=1 --project=$checkout -e 'using Pkg; Pkg.instantiate()'
    julia --startup-file=no --threads=1 --project=$checkout "$candidateDir/bench/speedups/multinomial.jl"
    julia --startup-file=no --threads=1 --project=$checkout "$submission/default_batch.jl"
}
julia --startup-file=no --threads=1 --project=$candidateDir "$submission/codec_batch.jl" $baseDir
julia --startup-file=no --check-bounds=yes --project=$candidateDir "$submission/verify.jl" $baseDir
```

The compatibility script loads the two algorithm files from the trusted clean upstream checkout. The targeted Julia test files were `test_concentration.jl`, `test_auto_dispatch.jl`, `test_recursive_stabilizer.jl`, `test_output_checksums.jl`, and `test_enumerate.jl` under `test/`. All 753 assertions passed on the v1 implementation. The independent comparison and benchmarks also passed on v2.
