# What is faster, and why?

The [v0.2.2 technical review](TechnicalReview.md) measures packing separately from the occupied-slot sum. It also tests a packed version of the paper's direct decoder and compares three ways to store the puzzle distance table.

## Matched optimisations in v0.2.1

**No consistent speed or storage advantage emerged for Cakebread over Hart.** The [optimised Hart implementation](project/cli/HartComparison.cs) now uses the same symbol priority, slot masks, subset sums, 64-bit groups of digits and placement routine as Cakebread. It processes the groups in reverse significance and reverses the digit values with a single subtraction per group. These changes preserve the exact IDs from [Hart, Nelson and Forcade, §§3.1–3.2](https://bsg.byu.edu/docs/papers/enum3.pdf#page=3). The direct implementation stays in the tests as an independent reference.

Median nanoseconds per operation on this machine, lower is faster. Each value is the median of three process medians, each with nine timed batches of 8,192 identical seeded shuffles per method. Release build, .NET 8.0.34, tiered compilation off, hardware bit deposit enabled. These are local C# implementations, and inputs, inventory preparation and validation of the results were outside the timer.

| Inventory | Cakebread encode | Hart encode | Dictionary encode | Cakebread decode | Hart decode | Dictionary decode |
|---|---:|---:|---:|---:|---:|---:|
| 12 puzzle tiles | 107 | 106 | 124 | 130 | 128 | 235 |
| Chess, empty squares last | 1,248 | 1,286 | 15,756 | 1,287 | 1,283 | 9,416 |
| Chess, empty squares first | 983 | 975 | 16,901 | 1,283 | 1,249 | 10,038 |
| 64 distinct symbols | 1,449 | 1,471 | 1,179 | 4,170 | 4,237 | 4,083 |

An additional back-to-back test used 20 paired batches, alternating which method ran first. With empty squares last, median Cakebread/Hart time ratios were 0.995 for encoding and 0.971 for decoding. With empty squares first they were 1.007 and 1.019. Small differences can change with run order and the inventory. The large advantage over our dictionary implementation on chess comes from amortising wide arithmetic across several digits, while dictionary order repeatedly updates a large count at individual squares.

The [README](README.md) has the build commands. Run `bench` for the timings or `bench paired` for ratios. In the paired output, PR / wrapper compares Cakebread with the C# dictionary shortcut that calls it for binary inputs. This is a control for call overhead and timing noise.

## What dictionary order means

It means sorting the distinct arrangements as words. AABC has 12 arrangements. A leads six of them (IDs 0–5), B leads three (6–8), and C leads three (9–11). For BACA, skip the six A-first words. Within the B block, BAAC precedes BACA. Its rank is 6 + 1 = 7. The [dictionary decoder](Decoding.md) reverses the calculation directly from counts, without storing the words.

The [C# dictionary code](project/cli/DictionaryOrder.cs) reuses Cakebread for at most two types because the orders coincide, and uses Lehmer digits when all symbols differ. The general count-based method works on its own. The [audit](project/cli/Audit.cs) bypasses both shortcuts and compares every count-only rank and inverse against an independent next-permutation traversal. The JavaScript dictionary class uses counts for all inputs.

All three orders require the same known inventory and use exactly the same number of IDs. The 12-tile test covered every ID from 0 through 369,599 exactly once. Dictionary order makes every common prefix a contiguous interval. Cakebread and Hart can index positions by piece type and do less wide arithmetic for repeated symbols.

## Earlier v0.1 comparison

The following results predate matched batching. See [v0.2 decoding](Decoding.md) for the intermediate version. To repeat the original experiment, use the v0.1.0 tag.

**The original C# prototype is slower in both directions.** Its mathematical shortcut is useful for encoding sparse symbols. The prepared version keeps the same IDs and removes repeated grouping, factorials, filtered arrays and list insertions. The shortcut also works with Hart’s numbering. There is no general winner for speed or simplicity.

### Original timing of the formulas

The following measurements are nanoseconds per operation. Lower is faster. Each entry is the median of three separate benchmark runs, each reporting the median of nine timed batches of 8,192 arrangements. These are local .NET 8.0.34 Release measurements with tiered compilation off. They measure these C# implementations. I did not run the researchers’ own software.

| Inventory | Permuradix encode | Hart encode | Hart using the shortcut | Permuradix decode | Hart decode | Hart using the shortcut |
|---|---:|---:|---:|---:|---:|---:|
| AABB | 57 | 66 | 65 | 62 | 60 | 60 |
| Three each of A, B, C, D | 146 | 187 | 166 | 214 | 207 | 212 |
| Four Bs among 60 As | 528 | 625 | 551 | 134 | 135 | 132 |
| Sixty Bs among four As | 616 | 558 | 624 | 184 | 177 | 182 |
| 32 of each | 549 | 568 | 558 | 473 | 483 | 477 |
| Chess, empty squares last | 2,223 | 2,662 | 2,170 | 1,783 | 1,687 | 1,648 |
| Chess, empty squares first | 2,107 | 1,744 | 1,675 | 1,901 | 1,696 | 1,688 |

The original chess order took about **16% less encoding time** than the direct paper formula. Changing the symbol priority put Hart ahead. Neither version checks chess legality. The two chess rows are random shuffles of the same material with different priority for empties. A priority change also changes the ID format.

All prepared variants share the Pascal table, symbol lookup, input checks, bit masks, reusable output buffers and BigInteger arithmetic. The benchmark prepares the same shuffled inputs for each method outside the timer, checks the inverses, warms each method and rotates the timing order. Run-to-run noise matters, particularly for small differences. These tests measure neither storage I/O nor chess search.

## How the original executable code compares

One separate run included the unmodified Unity-independent source from the sibling repository. It did more work per call because the original API takes an inventory or sequence and prepares it afresh. These measurements include that cost. Compare numbers within this run, since CPU and allocation load varied between runs.

| Starting chess inventory, empty squares last | Encode, µs | Decode, µs |
|---|---:|---:|
| Original PermuradicSystem.cs | 103.03 | 47.12 |
| Prepared Permuradix | 2.46 | 2.21 |
| Direct Hart formula in C# | 3.51 | 2.11 |
| Same Hart IDs using complementary digits | 2.87 | 1.94 |

## Why both ranges are full

For AABB, choose the two B slots first. Permuradix numbers the six masks from smallest to largest, and Hart from largest to smallest. The IDs therefore add to five. Choosing A first in the paper reverses the order again.

For AABC, choose the C slot in four ways and the B slot in three remaining ways. Write `c` and `b` for the Permuradix digit values. Then Permuradix gives `3c + b`. [Hart et al., equation (3)](https://bsg.byu.edu/docs/papers/enum3.pdf#page=3) gives `(3−c) + 4(2−b)` with that same symbol priority. Both fill 0 through 11. Division with remainder by 3 in the first case and by 4 in the second case recovers both choices uniquely.

The [independent audit](project/cli/Audit.cs) generates distinct arrangements in dictionary order without calling either decoder. It counts them independently using factorials, rejects IDs outside the expected range, marks each ID once, checks for missing IDs and decodes every arrangement. Both versions passed, including all 369,600 puzzle layouts. The complementary version also produced exactly the same Hart IDs. The test suite checks the paper’s worked example of ID 10.

## Reproduce

Run from the repository root with the .NET 8 runtime and a compatible SDK.

```powershell
$env:DOTNET_TieredCompilation = '0'
dotnet build project/cli -c Release
$exe = '.\project\cli\bin\Release\net8.0\Permuradix.exe'
& $exe check
& $exe audit AABC
& $exe bench
```

For the optional four-way comparison, keep the original `MHPrototypes` folder beside this repository. This build links its C# file read-only.

```powershell
dotnet build project/cli -c Release -p:IncludePrototype=true -o project/cli/obj/with-reference
& '.\project\cli\obj\with-reference\Permuradix.exe' bench
```
