## Speed up multinomial ranking and decoding while preserving existing IDs

**98,304 verified public round trips took 26.8 ms, down from 364.9 ms (13.6× throughput, 92.7% less time).** This batch gave six binary and ternary inventories equal weight. Each call hashed a shuffled coloring, decoded its ID, and checked every site. Ten runs alternated which implementation went first.

With default resource checks enabled, eight fixed-concentration FCC jobs took **3.61 s instead of 5.97 s** in total (39.5% less time). The largest job, binary 9/9 at volume 18, produced the same 75,498 structures in **1.20 s instead of 2.63 s** (2.20×). Counts and ordered output checksums matched on every job. Small jobs saw little change, including a 0.1 ms slowdown at volume 4.

## Implementation

The existing colex order and mixed-radix weights are preserved. The hash skips labels below the current color to identify occupied sites without allocating a bitmap. The inverse walks free sites backwards once per color, writing positions directly into its output. Both operations share a small Pascal table initialized once per module. Larger arguments use Julia's `binomial`. The two multinomial enumeration loops reuse their symmetry image buffers.

## Measurements

Local Windows results with Julia 1.13.5, one thread, against `9d40342`. Each cell shows upstream → candidate time in ns per coloring. Medians cover nine warmed batches of 4,096 shuffled inputs. The round trip is timed as a complete operation including the equality check.

| Counts | Hash | Unhash | Verified round trip | Round trip speedup |
|---|---:|---:|---:|---:|
| 8/8 | 401.9 → 75.2 | 1459.7 → 120.3 | 1853.2 → 189.5 | 9.78× |
| 15/17 | 1396.4 → 155.1 | 9919.9 → 176.7 | 11281.4 → 342.3 | 32.96× |
| 4/4/4 | 285.2 → 121.0 | 963.7 → 133.8 | 1263.0 → 257.2 | 4.91× |
| 6/6/6 | 530.5 → 179.4 | 2334.6 → 194.6 | 2877.3 → 390.9 | 7.36× |
| 4/20 | 179.5 → 61.5 | 1238.5 → 83.4 | 1431.9 → 161.8 | 8.85× |
| 10/10 | 571.0 → 100.5 | 2703.5 → 119.1 | 3256.2 → 238.3 | 13.66× |

Across these cases, hash allocation fell from 96 to 0 bytes per call. The smallest individual speedup was **2.36×** for 4/4/4 hashing (57.6% less time). The largest was **56.14×** for 15/17 decoding (98.2% less time).

For users running `:multinomial` with `skip_resource_check=true`, FCC binary 1:1 at volume 16 fell from 465.3 to 87.0 ms (5.35×, 81.3% less time). With default checks the same case went from 1,613.5 to 1,217.9 ms. Unrestricted jobs normally use the recursive stabilizer and bypass these changes.

The six verified round trips took **89.0% less time on average**, weighting each inventory's percentage reduction equally. The 13.6× headline comes from timing the entire mixed batch directly. Larger batches sustained the gain across 1,536, 24,576 and 98,304 round trips (13.14×, 13.61× and 13.63×).

Run `julia --threads=1 --project=. bench/speedups/multinomial.jl` with the candidate script and each checkout as the active project to reproduce the individual codec and resource-check-skipped measurements. The companion scripts `codec_batch.jl`, `default_batch.jl`, and `verify.jl` in the Permuradix submission directory reproduce the mixed batch, default FCC runs, and compatibility checks respectively.

## Verification

- Compared both public operations with upstream for 247,929 IDs across eleven complete spaces and 24,576 seeded inputs across six benchmark inventories.
- Verified ordered survivor lists for six restricted and unrestricted crossing-out cases.
- Passed 753 assertions across concentration, enumeration, automatic dispatch, recursive stabilizer, and output checksum tests. Full package CI remains to be run.

Contributed by Andrew Cakebread · [Permuradix on GitHub](https://github.com/acakebread/Permuradix) · [Massive Hadron](https://massivehadron.com) · [acakebread@massivehadron.com](mailto:acakebread@massivehadron.com)
