# Enumlib.jl multinomial codec handoff

Andrew Cakebread · [Permuradix on GitHub](https://github.com/acakebread/Permuradix) · [Massive Hadron](https://massivehadron.com) · [acakebread@massivehadron.com](mailto:acakebread@massivehadron.com)

## Submitted codec and resource check

- [Enumlib.jl PR #6](https://github.com/glwhart/Enumlib.jl/pull/6) contains the codec work through `3cdb9f0` on `faster-multinomial-codec`. The public API regression was fixed in `5e590f2`. The [v2 measurements](submissions/Enumlib.jl/README.md) show 13.63× throughput for 98,304 verified round trips and 1.65× for eight full FCC jobs.
- [Enumlib.jl PR #7](https://github.com/glwhart/Enumlib.jl/pull/7) is independent of #6. The branch `faster-fixed-counts` in `C:\GIT\MassiveHadron\_contrib\Enumlib-fixed-counts` contains the resource-check change `16d789d` and [live browser demo](https://github.com/acakebread/Enumlib.jl/tree/70b15cde820acbf7765862a5127fe02b9633d454/bench/speedups/fcc) `70b15cd`, tagged locally as `submission/enumlib-resource-check-v2`. The standalone patch took 3.162 s (1.89× over upstream) and passed 291 targeted assertions. See the [submission notes](submissions/Enumlib.jl/RESOURCE_CHECK.md).
- The earlier `777b98a` on `faster-resource-check` remains the combined reference in `C:\GIT\MassiveHadron\_contrib\Enumlib-resource-check`. It includes the source changes from both PRs.
- With default checks enabled, the same batch took 5.969 s upstream, 3.609 s with v2 and 0.708 s with both changes. That is **5.10× over v2** and **8.43× over upstream**. All eight ordered checksums matched. The full Julia suite passed 13,712 assertions.
- The new work addresses repeated fixed-composition Pólya counts for uniform sites. Site-specific restrictions keep their own calculation. The unrestricted control showed little change. The [raw runs](submissions/Enumlib.jl/resource-check-results.txt) distinguish time for the estimate alone from time for the full jobs.

<details>
<summary>Historical investigation of the superseded patch b1269c5</summary>

The findings, instructions and status below applied to the original experiment. Use the separate checkout procedure in the current submission to reproduce the comparison.

The first experiment improved full enumeration while some public encode and decode calls got slower. This prompted the changes in v2.

## Goal

1. Find out why the current patch regresses some public hash/unhash timings.
2. Fix the codec so ranks stay identical and both public calls and the `:multinomial` enumeration path are faster, or at least not slower.
3. Re-measure. Only then prepare a PR.

Credit matters. Do not change stored IDs. Do not claim a 75% encode/decode win unless the public functions actually show it.

## Where things are

| Item | Path |
|---|---|
| This repo | `C:\GIT\MassiveHadron\Permuradix` |
| Local Enumlib.jl clone | `C:\GIT\MassiveHadron\_contrib\Enumlib.jl` |
| Patch branch | `faster-multinomial-codec` |
| Patch commit | `b1269c5` `Speed up multinomial hash and unhash without changing ranks.` |
| Upstream base used | `9d40342` `docs: errata for the five enumeration papers` |
| Fortran clone | `C:\GIT\MassiveHadron\_contrib\enumlib` |
| Bench scripts | `C:\GIT\MassiveHadron\_contrib\bench\` |
| Julia | `C:\Users\acakebread\AppData\Local\Programs\Julia-1.13.5\bin\julia.exe` |
| GitHub CLI | installed, **not logged in** |

The Enumlib.jl work is **outside** the Permuradix git repo. Permuradix itself was not modified for this patch.

Git identity on this machine: `acakebread` / `acakebread@gmail.com`.

## What was attempted

Target: [glwhart/Enumlib.jl](https://github.com/glwhart/Enumlib.jl), MIT, Julia successor to Hart's Fortran enumlib.

The interesting files are:

- `src/algorithms/multinomial.jl`
- `src/algorithms/multinomial_restricted.jl`

Upstream already ranks with occupied-position colex:

```julia
x_i += binomial(slot_idx, m_i)
```

So this is not a Hart-vs-Cakebread numbering change. The patch tried to keep the same IDs and speed the implementation:

- Pascal table instead of `binomial()` in the inner loops
- reused `filled`, `slots`, `coloring`, `permuted` buffers in the crossing-out loop
- inverse colex by scanning down from the previous choice, writing positions directly, no `Int[]` / `sort`
- public `multinomial_hash` / `multinomial_unhash` now build a fresh Pascal table on every call

Correctness held:

- public IDs unchanged for the docstring cases
- round-trip for every ID of `[2,2]`, `[3,2,1]`, `[4,4]`
- `test/test_concentration.jl`: 265 passed
- `test/test_auto_dispatch.jl`: 13 passed
- `test/test_recursive_stabilizer.jl`: 148 passed
- FCC binary 1:1 counts unchanged: volume 8 → 94, 16 → 18425

## Measured results

All timings below are from this Windows machine, Julia 1.13.5. Lower is better.

### Full enumeration, FCC binary 1:1

`enumerate_structures(...; concentration = Concentration([1//2, 1//2]), skip_resource_check = true)`

| Case | Upstream | Patch |
|---|---:|---:|
| volume 14, `:multinomial` | 45.9 ms | 13.7 ms |
| volume 16, `:multinomial` | 522.2 ms | 114.7 ms |
| volume 16, `:auto` | 479.1 ms | 112.7 ms |

`:auto` used the multinomial path on these cases because the bitmap fit. Volume 12 timings were noisy and should not be trusted.

This enumeration win is why the work looked promising. It is **not** a public encode/decode win.

### Public encode/decode

Script: `C:\GIT\MassiveHadron\_contrib\bench\public_codec_bench.jl`

These are the numbers that currently fail the submission test.

| Inventory | Upstream hash | Patch hash | Upstream unhash | Patch unhash |
|---|---:|---:|---:|---:|
| 8/8 | 440 ns | 1,536 ns | 1,800 ns | 1,253 ns |
| 15/17 | 3,034 ns | 4,736 ns | 11,001 ns | 4,823 ns |
| 4/4/4 | 358 ns | 396 ns | 1,153 ns | 353 ns |
| 6/6/6 | 646 ns | 1,499 ns | 2,727 ns | 1,615 ns |
| 4 of 24 | 241 ns | 2,672 ns | 1,517 ns | 2,810 ns |
| 10/10 | 642 ns | 1,647 ns | 3,093 ns | 1,756 ns |

Public hash is slower on every inventory above. Public unhash is mixed: faster on 15/17 and 10/10, slower on 4 of 24.

### Do not reuse these older prototype numbers

`julia_opt_bench.jl` timed an internal prototype that reused tables and buffers. Those figures were much better, for example 15/17 hash 1,380 → 137 ns and unhash 10,984 → 209 ns. That is **not** what the public functions currently do. Treat those numbers as a hint about the hot loop, not as the submitted result.

## Likely cause of the public regressions

This is a hypothesis for you to confirm, not a finished diagnosis.

Public wrappers currently do this:

```julia
function multinomial_hash(...)
    return _multinomial_hash(..., _multinomial_binom_table(n), falses(n))
end

function multinomial_unhash(...)
    return _multinomial_unhash!(..., _multinomial_binom_table(n), filled, slots)
end
```

`_multinomial_binom_table(n)` allocates a `(n+1) × (n+1)` `Matrix{Int}` and fills it on **every** public call. Upstream `multinomial_hash` only allocated `falses(n)` and called Julia `binomial()`, which is already cheap for these small `n`. Building Pascal's triangle per call can easily cost more than the ranking itself.

That would explain:

- public hash regressions, especially at larger `n`
- unhash sometimes winning anyway, because upstream unhash allocated `Int[]`, `sort`, and scanned with fresh `binomial()` calls
- enumeration still winning, because `getUniqueColorings_multinomial` builds the table once and reuses buffers

Other things to check:

- public unhash now allocates `coloring`, `filled`, and `slots` every call
- `_multinomial_C` bounds checks on every lookup
- `BitVector` vs a cheaper mask for `n ≤ 64`
- whether `@inbounds` / type instability in the wrappers matters
- sparse inventory `4 of 24`: few binomial terms, so table setup can dominate

## What to do

1. Reproduce both benches from a clean comparison:
   - upstream `9d40342`
   - patch `b1269c5`
2. Profile public `multinomial_hash` / `multinomial_unhash` separately from `getUniqueColorings_multinomial` and `enumerate_structures`.
3. Confirm or reject the per-call Pascal-table hypothesis.
4. Fix the patch. A plausible shape:
   - keep the reused workspace in the enumeration loops
   - make public hash/unhash cheap for one-off calls
   - cache tables only if that stays correct and allocation-light
   - do not change IDs
5. Re-run:
   - `public_codec_bench.jl` against upstream and the fix
   - `time_enum.jl`
   - `test/test_concentration.jl`
6. Submit only if public encode and decode do not regress, and enumeration is still faster.

Suggested commands:

```powershell
$julia = "C:\Users\acakebread\AppData\Local\Programs\Julia-1.13.5\bin\julia.exe"
cd C:\GIT\MassiveHadron\_contrib\Enumlib.jl
git checkout faster-multinomial-codec
& $julia --project=. C:\GIT\MassiveHadron\_contrib\bench\public_codec_bench.jl
& $julia --project=. C:\GIT\MassiveHadron\_contrib\bench\time_enum.jl PATCHED
& $julia --project=. test\test_concentration.jl
```

For current comparisons use the [separate worktrees](submissions/Enumlib.jl/RESOURCE_CHECK.md#verification-and-reproduction) for upstream, v2 and the follow-up.

## Out of scope unless the Julia fix is done

- Fortran `msg-byu/enumlib` still uses suffix counts in `get_Xs_from_labeling` and `generateLocationFromColoring`. A Windows checkout of its `symlib` submodule failed on illegal filenames. That needs WSL/Linux before any Fortran speedup claim.
- Recursive-stabilizer already avoids hashing in its hot loop. Do not assume a multinomial codec change speeds that path.

## Submission bar

A PR is justified only if all of these are true:

- every tested public hash/unhash ID matches upstream
- public hash is not slower
- public unhash is not slower
- `:multinomial` enumeration is faster on the volume 14/16 FCC cases
- concentration tests still pass

</details>
