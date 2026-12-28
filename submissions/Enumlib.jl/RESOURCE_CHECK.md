# 8.43× faster enumeration with the memory check enabled

Andrew Cakebread · [Permuradix on GitHub](https://github.com/acakebread/Permuradix) · [Massive Hadron](https://massivehadron.com) · [acakebread@massivehadron.com](mailto:acakebread@massivehadron.com)

**Eight FCC jobs returned 147,371 structures in 708 ms, down from 5,969 ms.** Both changes together cut elapsed time by **88.1%** against upstream. [PR #7](https://github.com/glwhart/Enumlib.jl/pull/7) took 3,162 ms by itself (1.89×). Adding it to [PR #6](https://github.com/glwhart/Enumlib.jl/pull/6) took the batch from 3,609 ms to 708 ms, a further **5.10×**.

The largest job produced **75,498 structures in 310 ms** with both changes, compared with 1,196 ms on PR #6 and 2,627 ms upstream. Binary volumes 12 and 16 both exceeded 12× against upstream. The smallest case took about 2 ms, so its ratio is sensitive to small timing variations.

## Live demo

Open [fcc.html](fcc.html) locally for the recorded results. The [submitted runner](https://github.com/acakebread/Enumlib.jl/tree/70b15cde820acbf7765862a5127fe02b9633d454/bench/speedups/fcc) starts a new browser report, checks output order and exports CSV. Use a clean checkout of the PR with Julia and Git installed.

```sh
git clone --branch faster-fixed-counts https://github.com/acakebread/Enumlib.jl.git Enumlib-demo
cd Enumlib-demo
git checkout --detach 70b15cde820acbf7765862a5127fe02b9633d454
julia --project=. -e 'using Pkg; Pkg.instantiate()'
julia --project=. bench/speedups/fcc/run.jl --quick
git fetch https://github.com/glwhart/Enumlib.jl.git refs/pull/6/head
julia --project=. bench/speedups/fcc/run.jl --all
```

The quick run measures PR #7 alone against upstream for binary volumes 12 and 16. The full run adds the codec-only and combined versions and measures five rounds across all eight cases. The two **12.6×** results refer to the combined version.

The [v2 bundle](resource-check-v2.bundle) contains both independent review snapshots and requires upstream `9d40342`. Its SHA-256 is `1915B536ECA4C83E5B573780BCCE28880817ADB97344A1AF2631060160DFD2E3`. The v1 bundle and reproduction steps below preserve the original combined experiment. The standalone branch passed 291 targeted assertions. [The submitted text](PR7_BODY.md) describes both sets of tests.

## Full enumeration

All timings below are milliseconds. Every call used `enumerate_structures` with automatic algorithm selection, the default memory budget and the resource check enabled. Each job specified an equal fraction of each species on a face-centred cubic lattice. Checksums cover the supercell ID, orbit size and every site label in output order.

| Species / volume | Structures | Upstream | PR #6 | PR #7 | Both changes | vs upstream | vs PR #6 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2 / 4 | 5 | 3.172 | 3.277 | 2.781 | 1.907 | 1.66× | 1.72× |
| 2 / 8 | 94 | 56.129 | 54.638 | 12.102 | 8.716 | 6.44× | 6.27× |
| 2 / 12 | 1,552 | 283.674 | 254.098 | 38.574 | 22.494 | 12.61× | 11.30× |
| 2 / 14 | 3,610 | 190.484 | 137.735 | 50.999 | 19.761 | 9.64× | 6.97× |
| 2 / 16 | 18,425 | 1613.457 | 1217.899 | 540.053 | 128.033 | 12.60× | 9.51× |
| 2 / 18 | 75,498 | 2627.359 | 1196.080 | 1861.685 | 309.772 | 8.48× | 3.86× |
| 3 / 9 | 1,061 | 52.895 | 45.931 | 13.745 | 8.352 | 6.33× | 5.50× |
| 3 / 12 | 47,126 | 1132.601 | 689.946 | 671.788 | 204.903 | 5.53× | 3.37× |
| **Batch** | **147,371** | 5968.871 | 3608.519 | 3162.146 | 707.909 | 8.43× | 5.10× |

These are local measurements on Windows, Julia 1.13.5, one Julia thread, CPU target `znver2`, with matching dependency manifests. [The batch script](default_batch.jl) warms each case and times five batches, checking the output after each call outside the timer. The final row is the median of the five batch totals. Individual medians can add up to a different value. The two baseline runs are the [recorded codec comparison](measurements.txt). The standalone and combined changes were timed in separate processes with the same script. All eight counts and ordered checksums matched across all four versions. Both speedup columns compare the combined time with the indicated baseline.

## What was costing the time?

At binary volume 16, 58 supercells generated **22,912** combinations of symmetry operation and translation subgroup. They gave just **20** different lists of orbit sizes once sorted. Each list describes groups of sites that must all take the same species. The old resource check repeatedly computed how many assignments satisfied the target composition.

For example, four sites split into two pairs can accommodate two atoms of each species in two ways. A group of three plus a singleton cannot do so. Both patterns contain two groups, so the cache key needs their sizes as well as the target counts.

The follow-up computes each distinct answer once per fixed-composition request and still applies every symmetry weight. When every orbit has size `d`, each species count must divide evenly by `d`. If it does, a single multinomial counts assignments of whole orbits. If it does not, the count is zero. Mixed sizes use the existing exact coefficient calculation, unless a group is too large to fit any species.

For a composition range, the cache lasts for one partition in one supercell to bound memory use. Sites with different allowed labels keep their separate calculation because group membership matters. Unrestricted requests use a different calculation and showed little change.

## Resource estimate alone

These measurements time `estimate_cost` independently. They compare PR #6 with the follow-up. The last column gives cumulative allocations per call in decimal MB. Predicted peak memory, structure count, algorithm choice and partition count matched in every row.

| FCC workload | PR #6 ms | Follow-up ms | Speedup | Allocated MB |
|---|---:|---:|---:|---:|
| Binary 16 | 1273.494 | 40.094 | 31.76× | 843.5 → 30.7 |
| Binary 18 | 1038.355 | 32.177 | 32.27× | 730.5 → 26.0 |
| Ternary 12 | 566.822 | 13.328 | 42.53× | 440.2 → 13.9 |
| Binary 1–8, each fraction ¼ to ¾ | 368.982 | 42.661 | 8.65× | 180.5 → 25.6 |
| Binary 1–12, unrestricted | 44.324 | 42.769 | 1.04× | 30.4 → 30.4 |

The largest reduction here was **42.53×** for the ternary volume-12 estimate. Its full job ran **5.53×** faster than upstream. The [13.63× codec result](README.md#public-api) times verified ranking and decoding separately. Each ratio describes its own measurement.

## Verification and reproduction of the combined experiment

[Raw measurements](resource-check-results.txt) · [Git bundle](resource-check-v1.bundle) · [Enumlib license](LICENSE)

All **13,712 assertions** in `test/runtests.jl` passed locally. The new tests cover different orbit sizes, mutable targets, large integer counts, concentration ranges and the precise memory threshold. The binary volume-8 job proceeds at its predicted budget and raises `EnumerationTooLargeError` one byte below it.

The bundle contains both review snapshots and requires upstream commit `9d4034229a8b18a6ef5835fa844e386297eb17a2`. Run the following from a clean [Enumlib.jl](https://github.com/glwhart/Enumlib.jl) clone with that commit available. Set `$submission` to this folder. Use new worktree directories and matching dependency versions.

```powershell
$submission = 'C:\GIT\MassiveHadron\Permuradix\submissions\Enumlib.jl'
$bundle = Join-Path $submission 'resource-check-v1.bundle'
git bundle verify $bundle
git fetch $bundle 'refs/tags/submission/*:refs/tags/submission/*'
git worktree add --detach ../fcc-base 9d40342
git worktree add --detach ../fcc-codec submission/enumlib-multinomial-v2
git worktree add --detach ../fcc-both submission/enumlib-resource-check-v1
git diff --stat 3cdb9f0..777b98a

foreach ($dir in @('../fcc-base', '../fcc-codec', '../fcc-both')) {
    julia --startup-file=no --threads=1 --project=$dir -e 'using Pkg; Pkg.instantiate()'
    julia --startup-file=no --threads=1 --project=$dir "$submission/default_batch.jl"
}
foreach ($dir in @('../fcc-codec', '../fcc-both')) {
    julia --startup-file=no --threads=1 --project=$dir ../fcc-both/bench/speedups/fixed_resource_check.jl
}
julia --startup-file=no --threads=1 --project=../fcc-both ../fcc-both/test/runtests.jl
```

Bundle SHA-256 is `C5B8A7913E6F508EF828372C79BAD7DD766D0612C40556DC056C9CB56797EF73`. Restoring into a separate bare repository containing the base passed `git fsck --full` and reproduced both commits and the follow-up tree `0d7198fc4505eed03b516899da8a04901c33ca59`.
