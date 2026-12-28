# Permuradix · Fast, reversible IDs for arrangements with repeated symbols

**Technical review for feedback · v0.3.0**

**Question.** Can an existing system that numbers arrangements of a fixed set of pieces run faster while keeping every stored number valid?

**Finding.** The new decoder reads a position from a digit with at most one binomial comparison per copy. On shuffled chess material it took about 0.85 μs to recover a Cakebread arrangement. A literal Hart-style decoder is slower. Hart IDs reach similar timings only when passed through a compatibility adapter that reuses Permuradix’s packed masks, direct combinadic lookup and placement machinery. That demonstrates ID compatibility, not equivalent algorithmic development.

**Recommendation.** Use the technique where a dense integer directly addresses a large table. For existing data, preserve the numbering and choose the cheaper calculation. The evidence supports an implementation improvement for some inputs. It establishes neither a new compression limit nor a universally faster ordering.

## What was already known?

“Cakebread” names the ordering used in the original Permuradix prototype. “Hart” below means the numbering defined by Hart, Nelson and Forcade in 2012. A numbering specifies which integer to return. Several algorithms can return that integer.

| Source | What it establishes |
|---|---|
| [Cover, *Enumerative Source Encoding* (1973), p. 74, Proposition 2 and Example 2](https://isl.stanford.edu/~cover/papers/transIT/0073cove.pdf#page=2) | Direct indexing by counting preceding prefixes. The fixed-weight binary example gives the occupied-position calculation used in a Cakebread digit. Cover cites earlier work. |
| [Hart, Nelson & Forcade, *Generating derivative structures at a fixed concentration* (2012), pp. 103–104, equations 1–4 and §§3.1–3.2](https://bsg.byu.edu/docs/papers/enum3.pdf#page=3) | The full multiset construction, consecutive IDs, a sum over zero positions, and a direct inverse. The authors also address crystal symmetries, a separate problem. |
| [Original Fortran enumlib, index calculation](https://github.com/msg-byu/enumlib/blob/4d53986f0be93d6edacfacae2b181e74da9a0433/src/labeling_related.f90#L853-L925) | Builds a mask for each colour and counts ones in suffixes at zeros. The outer routine adds one for array indexing. |
| [Hart’s Julia successor, Enumlib.jl, multinomial_hash](https://github.com/glwhart/Enumlib.jl/blob/9d4034229a8b18a6ef5835fa844e386297eb17a2/src/algorithms/multinomial.jl#L78-L120) | Already sums a binomial coefficient at each occupied position, counting slots from the left. This appears in the [May 2026 implementation](https://github.com/glwhart/Enumlib.jl/blob/300a749195407e0c2e639c609926485681af785b/src/algorithms/multinomial.jl#L64-L82). Its digit order can differ from the paper’s. |

**What was transferred in this study?** The Hart-ID adapter deliberately preserves Hart’s digit values while reusing Permuradix’s codec machinery. The shared 64-bit masks, grouping of digits into machine words, complementary-side selection, direct combinadic decoder and accelerated placement are Permuradix implementation work and are absent from the cited paper’s recipe. The public Julia code shows that an occupied-position calculation also appears elsewhere; that does not establish the complete Permuradix codec. This review distinguishes mathematical prior art from the engineering contribution rather than claiming priority over every component.

## Why the range is minimal

Fix the symbol counts, the order in which symbols are processed and the order of the slots. For each symbol choose its `k` positions among the `m` remaining slots. There are `R = C(m,k)` choices, where `C` is the binomial coefficient. Use `C(m,k) = 0` when k exceeds m. This choice is one digit with base `R`. Remove those slots and repeat. The last symbol fills the remainder.

Multiplying the bases cancels the intermediate factorials and gives exactly

```text
N = C(n,k₁) × C(n−k₁,k₂) × … = n! / (k₁! × k₂! × …)
```

Each arrangement gives a unique list of choices. Conversely, every valid list fills the slots in exactly one way. Repeated division with remainder recovers the digits from any ID in `0…N−1`. A smaller range must assign the same ID to two arrangements. Neither encoder generates earlier permutations or compacts a sparse table.

For `AABB`, six IDs suffice. Storing a single ID still takes three bits at fixed width, leaving bit patterns 6 and 7 unused. A decoder must know the inventory and numbering convention. Include their cost if they vary between records.

### How the same digit can be calculated two ways

Write a one at each position selected for the current symbol. Read the mask from the left. At any position, let `r` be the number of slots strictly to its right and `t` the number of ones still to place **including** the current position.

- **Cakebread** adds `C(r,t)` at a one. This counts all completions that would have put a zero there instead.
- **Hart 2012** adds `C(r,t−1)` at a zero while `t > 0`. This counts all completions that would have put a one there instead.

Every other mask differs first at exactly one position. It contributes to exactly one sum. Therefore **`d + h = R − 1`** for Cakebread digit `d` and Hart digit `h`. For `0101` the values are `C(2,2) + C(0,1) = 1` and `C(3,1) + C(1,0) = 4`.

The Julia implementation sums `C(p,j)` for the j-th one from the left at zero-based slot p. This is the Cakebread digit of the **reversed mask**. Reversing slots and reversing rank order have different effects.

| Word with B selected | Mask | Cakebread | Hart 2012 | Julia formula with B first |
|---|---|---:|---:|---:|
| AABB | 0011 | 0 | 5 | 5 |
| ABAB | 0101 | 1 | 4 | 4 |
| ABBA | 0110 | 2 | 3 | 2 |
| BAAB | 1001 | 3 | 2 | 3 |
| BABA | 1010 | 4 | 1 | 1 |
| BBAA | 1100 | 5 | 0 | 0 |

The middle two rows catch a compatibility error that the endpoints miss. The Julia column is derived from the source formula with B designated colour 0.

### Where the whole numbers differ

For `BACA`, the C mask is `0010`. Removing C leaves BAA, so the B mask is `100`. Their bases are 4 and 3.

| Order | Calculation | ID |
|---|---|---:|
| Cakebread | First choice most significant, `1 × 3 + 2` | 5 |
| Hart 2012 | First choice least significant, `2 + 4 × 0` | 2 |
| Dictionary | Six words beginning with A, then BAAC | 7 |

Complementing the entire Cakebread ID would give `11 − 5 = 6`. To recover 2, change the place values too. Once place values match, complementing every digit in a block of base product P is equivalent to one subtraction `P − 1 − block`. The all-maximum digit string represents P−1.

The order can matter for access. Fixing the C position in Cakebread order gives three consecutive IDs. In Hart order they are four apart. Dictionary order makes each word prefix contiguous. Its independent algorithm assigns the next symbol with c copies a block of `W × c / m` of the W remaining words. The decoder selects the block containing the ID and subtracts its start. All three orders fill the same range. None promises that consecutive words differ by just one adjacent swap.

## Direct decoding in v0.3

For a prepared inventory with n positions and k symbol types, the following bounds count binomial contributions or slot decisions. The direct implementations use precomputed binomials, word-sized masks and a shared inverse table for up to 64 slots. The published method column counts a literal evaluation of the paper’s zero sum and slot scan. Recounting a suffix in the Fortran source can add further work per contribution.

| Operation | Permuradix/Cakebread v0.3 | Published Hart method | Hart IDs through Permuradix codec |
|---|---|---|---|
| Ranking contributions | O(n) | O(nk) worst case | O(n) |
| Decoding slot decisions | O(n) | O(nk) worst case | O(n) |
| Permutations enumerated per conversion | Zero | Zero | Zero |
| Wasted integer indices | Zero | Zero | Zero |

**Why the decoder can jump.** With j copies left and residual digit r, the leftmost copy belongs at free position x counting from zero at the right, where `C(x,j) ≤ r < C(x+1,j)`. For j = 1, x equals r. For r = 0, all remaining copies take the rightmost free positions.

For j ≥ 2, group positive residuals by bit length and leading six bits. The ratio of the largest to smallest value in any group is below `33/32`. Consecutive positive binomial thresholds have ratio `(x+1)/(x+1−j) ≥ 64/62 > 33/32`. Each group therefore contains at most one threshold. Look up the largest possible x and subtract one if `C(x,j) > r`. Then subtract the chosen term and continue with j−1. There is no search through candidate slots.

For example, when placing three Bs in 18 slots, 679 and 680 share the interval 672–687. Its upper candidate is 17. Since `C(17,3) = 680`, the first ID selects 16 and the second selects 17. The second leaves a zero residual and places both remaining Bs immediately.

Decoding the less frequent bit limits the table to 41,047 one-byte entries, shared across inventories. Each group requires at most as many lookups as it has copies. Reading the inventory and writing the answer still take linear work. The bound covers prepared slot operations through 64 positions. Wider integer arithmetic, table preparation and unrestricted input sizes require separate analysis. [Decoding.md](Decoding.md) gives the derivation and pseudocode.

### Measured decoding time in nanoseconds per arrangement

The six columns use identical shuffled arrangements. Cakebread Scan is the original decoder, Hybrid is v0.2.3 and Direct is v0.3. Hart Ref implements the paper’s steps in C#. Hart Packed is an intermediate adapter that keeps the slot scan with Permuradix arithmetic. Hart Direct is not a second independent Hart invention: it processes Hart IDs through the Permuradix direct decoder and placement machinery. These are local C# timings. Lower is faster.

| Inventory | Cakebread Scan | Hybrid | Cakebread Direct | Hart Ref | Hart Packed | Hart Direct |
|---|---:|---:|---:|---:|---:|---:|
| AABB | 60 | 37 | 34 | 60 | 41 | 32 |
| 12 puzzle tiles | 209 | 126 | 91 | 206 | 128 | 88 |
| 4 B, 60 A | 128 | 159 | 53 | 133 | 112 | 49 |
| 60 B, 4 A | 173 | 149 | 93 | 176 | 155 | 89 |
| 32 B, 32 A | 453 | 340 | 254 | 469 | 371 | 254 |
| Chess, empties last | 1,616 | 1,271 | 851 | 1,634 | 1,015 | 847 |
| Chess, empties first | 1,879 | 1,259 | 845 | 1,629 | 1,068 | 823 |
| 64 distinct | 8,303 | 4,216 | 1,680 | 7,491 | 2,818 | 1,703 |
| 15 B, 17 A | 203 | 181 | 128 | 213 | 190 | 125 |

Cakebread Direct beat both the previous hybrid and the packed Hart scan on all nine inventories tested. Relative to Hybrid, the time fell by 67% for four Bs in 64 slots, 25% for an even split, and 33% for the first chess case. The new version also changes how wide IDs are divided and how free slots are selected. The two Hart columns using the new arithmetic isolate the effect of changing the placement routine. The two Direct columns show no consistent speed advantage for either numbering.

## Earlier encoding and decoding experiments · v0.2.2

These earlier tables compare local C# implementations before the direct decoder. For every input, the first five encoders return **exactly the same Hart 2012 ID**. The last column returns Cakebread IDs. All benchmarks select symbols in descending character order, so B comes before A. The chess tests use `.` or `~` for empty squares to put them last or first.

| Encoder | Change being tested |
|---|---|
| Ref | Paper’s zero sum and a temporary digit array. Combine one digit at a time using `BigInteger`. This reference already uses masks, population counts and a binomial table. |
| Wide | Same zero sum. Visit groups in the order needed to combine them immediately, removing the temporary digit array. |
| Zeros | Same traversal and zero sum. Combine consecutive digits in a 64-bit word while the product of their bases fits. Use wide arithmetic only between blocks. |
| Ones | Same packing. Visit occupied slots and complement once per block to preserve Hart IDs. |
| Small | Choose the less frequent bit for each digit. For dense groups, rank the available positions left unoccupied. Flipping eligible bits reverses mask order, giving the Hart digit directly. |
| PR | Prepared Cakebread encoder using occupied slots and packing, in the prototype’s order. |

### Encoding time in nanoseconds per arrangement

| Inventory | Ref | Wide | Zeros | Ones | Small | PR |
|---|---:|---:|---:|---:|---:|---:|
| AABB | 63 | 70 | 62 | 54 | 48 | 50 |
| 12 tiles | 180 | 177 | 141 | 118 | 109 | 109 |
| 4 B, 60 A | 611 | 612 | 610 | 539 | 535 | 532 |
| 60 B, 4 A | 550 | 549 | 543 | 611 | 540 | 605 |
| 32 B, 32 A | 545 | 550 | 450 | 464 | 484 | 571 |
| 15 B, 17 A | 314 | 311 | 307 | 305 | 297 | 295 |
| Chess, empties last | 2,614 | 2,606 | 1,815 | 1,288 | 1,272 | 1,247 |
| Chess, empties first | 1,756 | 1,800 | 1,163 | 992 | 1,048 | 987 |
| 64 distinct | 8,731 | 8,649 | 3,218 | 1,446 | 1,516 | 1,490 |

**Chess, empties last.** Removing the temporary array changed little. Packing reduced time by 30% (2,606 → 1,815 ns). Switching to occupied positions then saved a further 29% (1,815 → 1,288 ns). Together these changes roughly halved the reference time. The 41 ns gap between Ones and PR is much smaller than either improvement.

**Why the result reverses.** With four Bs among 60 As, the ones calculation visits four positions, while the zero formula can visit 60. With 60 Bs the zero formula visits at most four positions. Small adapts and stays near the faster choice on both extremes. Reading and checking all 64 symbols still takes time. The mix of 15 silver and 17 platinum atoms in the paper’s example has little to gain from choosing a side.

**Timing variation.** With 32 of each symbol, the three PR process medians ranged from 430 to 584 ns. That spread exceeds the apparent gap between PR and Ones. On chess material with empties last, the three Zeros medians were 1,800–1,840 ns and the three Ones medians were 1,238–1,315 ns. The evidence for the latter difference is stronger.

### Decoding time in nanoseconds per arrangement

| Inventory | Ref | Zeros | Ones | PR |
|---|---:|---:|---:|---:|
| AABB | 60 | 36 | 41 | 39 |
| 12 tiles | 205 | 124 | 133 | 131 |
| 4 B, 60 A | 132 | 108 | 149 | 162 |
| 60 B, 4 A | 175 | 150 | 152 | 152 |
| 32 B, 32 A | 475 | 359 | 346 | 351 |
| 15 B, 17 A | 209 | 184 | 181 | 179 |
| Chess, empties last | 1,636 | 1,177 | 1,290 | 1,259 |
| Chess, empties first | 1,647 | 1,255 | 1,256 | 1,269 |
| 64 distinct | 7,013 | 3,074 | 4,150 | 4,142 |

Ref and Zeros both scan available slots, testing the size of the block that starts with a one. Zeros unpacks several digits per wide division. Ones reverses the packed digits and uses the same placement routine as PR. Small produces standard Hart IDs and can use either Hart decoder.

In v0.2.2 the packed scan took 1,177 ns against 1,290 ns for the shared hybrid decoder on chess material with empties last. That result motivated testing a direct lookup in v0.3.

**Scaling.** With prepared masks and table lookups, the occupied sum visits each selected copy once. A scan across remaining slots for each of g groups can take up to `O(n × g)` slot tests. The shared decoder scans only when `m ≤ 8k`. Otherwise it recovers each occupied ordinal by finding the largest x with `C(x,j) ≤ residual`, subtracting that term and lowering the upper bound. The last two ordinals have direct formulas. A bit-deposit instruction (PDEP) maps those ordinals into free slots, with a portable fallback. The 64-slot limit bounds searches to six binary decisions per ordinal. This bound concerns slot work. Wider inventories would require new representations, and arithmetic costs grow with ID width.

## Where it could pay off

### 1. Puzzle solvers and exact search tables · demonstrated

A 4 × 3 board with three copies of each of A, B, C and D has `220 × 84 × 20 = 369,600` states. Breadth-first search from three rows of ABCD gives the minimum number of horizontal or vertical swaps to solve every board. The maximum is 18 moves. A packed 24-bit word makes moves cheap. A dense rank addresses the distance table. No inverse is needed in the search loop.

| Address used for one distance byte | Table storage | Median time to build every distance |
|---|---:|---:|
| Dense Cakebread ID | 369,600 bytes | 64.8 ms |
| Raw 24-bit board | 16,777,216 bytes | 73.6 ms |
| JavaScript Map keyed by board | 369,600 entries, memory unmeasured | 204.7 ms |

The raw array uses **45.4 times as many bytes** as the dense distance table. In the benchmark both arrays reserve zero for unseen states. The dense address calculation uses 24,576 bytes of precomputed lookup tables. All three use a 1,478,400-byte queue. These counts exclude runtime overhead. Dense and raw build times overlapped across trials. A single board ID needs 19 bits instead of 24, and both occupy three whole bytes individually.

**Next test.** Try a larger pattern database where the raw array exceeds the memory budget. Compare construction time, resident memory and lookups per second. If only a small fraction of arrangements are reachable, measure a sparse map too. The dense range covers all arrangements with those counts, including any unreachable states.

### 2. Crystal enumeration · strongest external candidate

The [Fortran labelling routine](https://github.com/msg-byu/enumlib/blob/4d53986f0be93d6edacfacae2b181e74da9a0433/src/labeling_related.f90#L897-L925) and [tree location routine](https://github.com/msg-byu/enumlib/blob/4d53986f0be93d6edacfacae2b181e74da9a0433/src/tree_class.f90#L478-L498) both count the ones remaining in a suffix at every zero. For a mask of 60 zeros followed by four ones, these suffixes span `64 + 63 + … + 5 = 2,070` elements. This counts work expressed in the source. Actual compiler output may differ.

The first change to try keeps the published formula and needs no bit instructions.

```text
remaining = number of ones in this mask
digit = 0
for i from 1 through m:
    if remaining == 0: break
    if mask[i] == 1:
        remaining -= 1
    else:
        digit += C(m - i, remaining - 1)
return digit
```

A running count makes one pass over the mask instead of potentially quadratic recounting. Preserve the outer Fortran routine’s one-based offset. Profile representative runs first, then compare exact indices, representative structures, allocations and total enumeration time. Symmetry handling can dominate.

For [Julia’s inverse](https://github.com/glwhart/Enumlib.jl/blob/9d4034229a8b18a6ef5835fa844e386297eb17a2/src/algorithms/multinomial.jl#L149-L201), chosen positions are recovered in strictly decreasing order and then sorted. Write them into their final array positions from the end, reuse the buffer and bound the next search by the previous choice. Compare a descending scan with binary search. Keep Julia’s left-to-right orientation. The [recursive stabiliser path](https://github.com/glwhart/Enumlib.jl/blob/9d4034229a8b18a6ef5835fa844e386297eb17a2/src/algorithms/recursive_stabilizer.jl#L130-L139) already steps to the next subset. Direct random access is most valuable where the application genuinely jumps between IDs.

**Julia results.** [PR #6](https://github.com/glwhart/Enumlib.jl/pull/6) implements a backward pass over the free sites and preserves the Julia ranks. The [codec benchmark](submissions/Enumlib.jl/README.md) measured 13.63× throughput for 98,304 verified round trips. The eight complete fixed-composition FCC jobs improved 1.65×. At volume 16 the default resource estimate alone took about 1.2 seconds.

In [PR #7](https://github.com/glwhart/Enumlib.jl/pull/7), 22,912 symmetry and translation-subgroup pairs at that volume yielded only 20 distinct multisets of orbit sizes. With uniform allowed labels, the target multiplicities and these sizes determine the coefficient exactly. Each pair keeps its original weight when the coefficient is reused. This reduced the estimate to 40 ms and the full volume-16 job to 128 ms. Sites with different allowed labels still require orbit membership. The combined changes delivered 8.43× on the full eight-job batch against the original Julia baseline. The [four-way comparison](submissions/Enumlib.jl/RESOURCE_CHECK.md) isolates the 1.89× gain from the resource check alone.

### 3. Compressed bitmaps · test the construction step

[SDSL’s RRR block encoder](https://github.com/simongog/sdsl-lite/blob/c32874cb2d8524119f25f3b501526fe692df29f4/include/sdsl/rrr_helper.hpp#L304-L335) already uses a fixed-weight rank. It shifts through bits until the word becomes zero. For sparse machine-word blocks, try jumping between set bits. With bit zero visited first and p the current bit index, add `C(n−1−p,k)` before decrementing k. Preserve the existing bit orientation, block class and offset. Compare byte-for-byte output and construction throughput across densities. Faster construction alone would give no evidence of faster queries.

### 4. Chess tablebases · limited opportunity

[Stockfish’s Syzygy probe](https://github.com/official-stockfish/Stockfish/blob/bdd7e18ed883af61cb429931b0ee4e4a908ec05c/src/syzygy/tbprobe.cpp#L1036-L1064) already sums binomial terms at occupied squares and multiplies by group weights. One experiment would replace the loop counting earlier groups’ squares below a square with a population count on their bit mask. Update the mask only after the whole group. Preserve symmetry transforms, pawn offsets and file numbering. Groups are tiny. Require identical indices and a measurable gain in complete tablebase probes before adopting it.

The chess test here shuffles starting material, including illegal placements. Its known inventory needs 142 bits. A separate [statistical estimate of legal chess positions](https://github.com/peterosterlund2/texel/blob/master/doc/numlegal.md) of about 4.82 × 10⁴⁴ implies 149 bits at fixed width under that definition. The evidence rules against targeting 128 bits for all chess states. Neither experiment measures engine search speed.

## Reproduction and review

The source bundle includes the v0.3 decoder runs in `project/results/decode.txt` and the earlier measurements in `project/results/hart.txt` and `project/results/puzzle.txt`. Use a .NET 8 SDK and Node.js. Run the following from the repository root in PowerShell.

```powershell
$env:DOTNET_TieredCompilation = '0'
dotnet build project/cli -c Release
$exe = '.\project\cli\bin\Release\net8.0\Permuradix.exe'
& $exe check
& $exe audit AABC
1..3 | ForEach-Object { & $exe bench decode }
node project/test.js
1..3 | ForEach-Object { node project/bench-puzzle.js }
```

- **Correctness.** Independent dictionary traversal checks all 369,600 tile layouts, collisions, gaps, inverses and exact agreement of the Hart variants. The suite checks ID 10 from the paper’s Figure 4 and 4,464 additional cases through 64 slots. The JavaScript test checks every puzzle edge and the occupied, running-count and Julia formulas for all 131,070 masks of lengths 1 through 16. The benchmark checks each storage method against every distance from the browser solver before timing.
- **Decoder tests.** Both C# and JavaScript check 85,008 boundary cases against independent scans, covering the ends of each lookup interval and both sides of the binomial thresholds. The C# suite also passed with BMI2 disabled.
- **C# experiment.** AMD Ryzen 9 3950X, .NET 8.0.34 Release, PDEP available. Each process reuses 8,192 shuffled inputs per inventory (seed 4416). One warm-up per method, then 15 timed batches per method in rotating order. For the older comparison use `bench hart` at tag v0.2.2 with 11 timed batches. Timings include reading and validating the input during encoding. Inventory preparation, input generation and result verification are outside the timer. Decoders reuse output buffers.
- **Puzzle experiment.** Node.js 26.15.0, nine builds per method in rotating order after verification. Timings include table and queue allocation and traversal, with the address helpers already prepared. Both experiments report the median of three process medians. Small differences may vary with hardware, code generation and system load. These are local measurements.
- **Scope.** The proposals for the three external applications come from source inspection. No upstream project was modified or benchmarked.

## Feedback requested

1. Is there an earlier reference for this exact combination of mask orientation, symbol priority and place values, or for complementing a whole packed block?
2. Which applications spend enough time converting between arrangements and IDs to justify a compatible implementation change?
3. Can an independent implementation reproduce the sparse and dense crossover, especially on a different CPU or with already prepared piece masks?
