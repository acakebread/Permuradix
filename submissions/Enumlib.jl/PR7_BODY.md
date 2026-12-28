**8.43× faster end to end with this change and #6 together.** Eight fixed-composition FCC jobs returned **147,371 structures in 708 ms**, down from 5.97 s with default resource checks enabled. Two complete binary jobs reached **12.61× at volume 12** and **12.60× at volume 16**. Counts and ordered output checksums matched for every job.

This PR can merge independently. **On its own it took the batch from 5.97 s to 3.16 s (1.89×).** Applied to the codec in #6, it brought the same batch from 3.61 s to 708 ms (a further 5.10×).

| Implementation | Binary 12 | Binary 16 | Binary 18 | All eight jobs | vs upstream |
|---|---:|---:|---:|---:|---:|
| Upstream `9d40342` | 283.7 ms | 1,613.5 ms | 2,627.4 ms | 5,968.9 ms | 1.00× |
| This PR alone | 38.6 ms | 540.1 ms | 1,861.7 ms | 3,162.1 ms | 1.89× |
| #6 alone | 254.1 ms | 1,217.9 ms | 1,196.1 ms | 3,608.5 ms | 1.65× |
| Both | **22.5 ms** | **128.0 ms** | **309.8 ms** | **707.9 ms** | **8.43×** |

### What changed

At binary volume 16, the resource estimate processed 22,912 symmetry and translation-subgroup pairs across 58 supercells. There were just **20 distinct multisets of orbit sizes**. When every site allows the same labels, those sizes and the target species counts determine the exact coefficient.

I reuse that coefficient and keep every original symmetry weight. Equal-sized orbits reduce to one multinomial when the counts divide evenly. The cache is scoped to a counting request at fixed composition and to one partition at a time for ranges. Site-specific label restrictions keep their existing calculation. The memory-budget check stays enabled.

### Try the visual benchmark

The [demo and instructions](https://github.com/acakebread/Enumlib.jl/tree/70b15cde820acbf7765862a5127fe02b9633d454/bench/speedups/fcc) are in a separate commit from the [counting change](https://github.com/acakebread/Enumlib.jl/commit/16d789dafae07341bf7e46ba94264262e74322ef). Open `bench/speedups/fcc/index.html` locally to explore the recorded results or run Julia from this PR checkout for a live browser report and CSV export.

```sh
julia --project=. -e 'using Pkg; Pkg.instantiate()'
julia --project=. bench/speedups/fcc/run.jl --quick
```

For the full four-way comparison, fetch the codec revision and run all eight cases.

```sh
git fetch https://github.com/glwhart/Enumlib.jl.git refs/pull/6/head
julia --project=. bench/speedups/fcc/run.jl --all
```

<details>
<summary>Preview the recorded run</summary>

![FCC benchmark with per-job timings and verified checksums](https://raw.githubusercontent.com/acakebread/Enumlib.jl/70b15cde820acbf7765862a5127fe02b9633d454/bench/speedups/fcc/preview.png)

</details>

### Measurements and verification

- Windows, Julia 1.13.5, one thread, `znver2`, matching dependency manifests. [The batch script](https://github.com/acakebread/Permuradix/blob/382a006/submissions/Enumlib.jl/default_batch.jl) times `enumerate_structures` with default dispatch and memory checks. The batch figure is the median of five complete warmed rounds. Compilation and verification are outside the timer.
- I checked supercell IDs, orbit sizes and site labels in output order. All 291 assertions in the five targeted Julia test files passed on this standalone branch, including the exact budget boundary. The combined source passed 13,712 assertions locally.
- The gains depend on workload. The unrestricted control changed little. [The estimate benchmark](https://github.com/acakebread/Enumlib.jl/blob/70b15cde820acbf7765862a5127fe02b9633d454/bench/speedups/fixed_resource_check.jl) also covers a concentration range and the unrestricted case.

Andrew Cakebread · [Permuradix](https://github.com/acakebread/Permuradix) · [Massive Hadron](https://massivehadron.com) · [acakebread@massivehadron.com](mailto:acakebread@massivehadron.com)
