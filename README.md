# Permuradix 0.3.0

Andrew Cakebread · [Permuradix on GitHub](https://github.com/acakebread/Permuradix) · [Massive Hadron](https://massivehadron.com) · [acakebread@massivehadron.com](mailto:acakebread@massivehadron.com)

Open [project/index.html](project/index.html) in a modern browser. The page runs offline with no installation or server. Start with [the one-page algorithm and proof](Permuradix.md).

**Direct decoding preserves all existing IDs.** The [decoder](Decoding.md) uses the bit length and leading six bits of a digit to locate the next copy with at most one binomial comparison. A zero residual fixes all remaining positions of that symbol. The [technical review](TechnicalReview.md) compares the paper’s scan with this shortcut in both Cakebread and Hart order.

Custom symbols may contain spaces. Every Unicode code point, including a space, counts as one symbol.

**Two orderings are available.** Cakebread preserves all 0.1 IDs and groups positions of the highest symbols. Dictionary groups arrangements by their leading characters, like words in a dictionary. In the explorer, choose AABC, enter Cakebread ID 5 and switch to Dictionary. BACA stays on screen and the ID becomes 7. Store the order along with the inventory to interpret an ID correctly. The puzzle keeps the original numbering.

Read [the matched benchmark](Comparison.md) for the earlier timing comparisons and independent dictionary check.

## From ranking to crystal structures

**147,371 structures in 0.708 seconds, down from 5.969 seconds.** In eight local fixed-composition FCC jobs, two changes to Enumlib.jl together delivered **8.43× throughput** with default memory checks enabled. Two jobs exceeded 12×. Every job matched the original structure count and ordered output checksum.

[PR #6](https://github.com/glwhart/Enumlib.jl/pull/6) preserves Enumlib’s IDs and speeds up its codec. It achieved **13.63×** on 98,304 verified round trips and **1.65×** on the full batch. [PR #7](https://github.com/glwhart/Enumlib.jl/pull/7) reuses exact symmetry counts during the resource check. It achieved **1.89×** on its own and a further **5.10×** when added to #6. Together they reached **12.61× at binary volume 12** and **12.60× at volume 16**.

Open the [recorded dashboard](submissions/Enumlib.jl/fcc.html) locally or [run the live Julia benchmark](https://github.com/acakebread/Enumlib.jl/tree/70b15cde820acbf7765862a5127fe02b9633d454/bench/speedups/fcc). The [submission notes](submissions/Enumlib.jl/README.md) include both PRs and their measurements.

## Is there an advantage?

**Permuradix is optimal for the number of IDs.** For known symbol counts, it uses every integer from 0 through N−1 exactly once. Ordinary Lehmer coding of four individually labelled objects gives 24 ranks. With two identical As and two identical Bs only six arrangements matter, so Permuradix uses six ranks.

[Hart, Nelson and Forcade (2012), page 103, equation (3) and §§3.1–3.2](https://bsg.byu.edu/docs/papers/enum3.pdf#page=3) also achieve the minimum. This is relevant mathematical prior art for choosing symbol positions one group at a time. Permuradix goes beyond that ranking formula as a complete codec: it specifies the Cakebread ordering and develops packed mixed-radix processing, complementary mask handling, direct combinadic unranking and physical-slot placement. The article also discusses crystal structures and symmetry; its ranking step alone is not the Permuradix implementation.

Grouping all placements of a particular piece into contiguous blocks depends on which digit is most significant. Hart’s digits can use the same significance. Complementing each digit as well gives the exact Cakebread numbering for the same symbol priority.

**The useful difference is where the encoder does work.** Imagine placing four Bs among 60 As. Once the B positions are available, Permuradix adds four terms. The published formula adds a term at each A before the last B, up to 60 terms. Reverse those frequencies and the advantage can reverse too. With the original chess order, the 32 empty squares are left until last, so the prepared encoder needs just 32 terms across all piece types. Reading the input and combining the digits still costs time.

**The same boundary works in both directions.** At each slot, count the ways to leave it empty for this symbol. The encoder adds that count if the slot is taken. The decoder compares against it and subtracts it if the slot is taken. Hart counts the opposite block. For a base of B, the two digits sum to B−1 because the two mask lists are reversals. That identity lets either method use the cheaper sum while preserving its own IDs. It applies to each digit, not necessarily to the entire ID.

**Recommendation.** Keep the existing Cakebread IDs for compatibility. The literal Hart reference is slower; Hart IDs approach Cakebread timings only when processed through the Permuradix codec machinery. Choose dictionary order when neighbouring IDs should follow alphabetical order. All three use the same minimum range with known counts, but they are different ordering and implementation conventions.

## Experiments

- **Explorer** displays the two numberings side by side. Select two tiles to exchange them, type an ID, use the arrows or pick a card. For AABB the first symbol chosen is B in both versions. The six IDs run in opposite directions. Try AABC to see what changes with two variable digits. Custom input accepts up to 64 Unicode code points including spaces.
- **Tile puzzle** solves all 369,600 arrangements of AAABBBCCCDDD by breadth-first search. Each ID points to one byte holding the fewest adjacent swaps to make three rows of ABCD. A best move reduces that number by one. The longest path to the target under optimal play is 18 moves.
- **Chessboard** accepts a FEN position and uses only its piece-placement field. It treats empty squares as a symbol, allows illegal placements and assumes the inventory is known at decode time. The initial inventory has exactly 4,634,726,695,587,809,641,192,045,982,323,285,670,400,000 unrestricted arrangements, requiring 142 bits. Other inventories have different ranges.

The tile table has 369,600 bytes of payload versus 16,777,216 bytes for one byte at every possible raw 24-bit address. The 45.4× factor compares direct tables, excluding construction memory and lookup helpers. **A single ID uses 19 bits versus 24**, and both take three bytes if stored individually in whole bytes. AABB similarly uses all IDs 0–5 although a three-bit container can also hold 6 and 7.

The 142-bit chess example does not count legal positions. [Peter Österlund’s legal-position estimate](https://github.com/peterosterlund2/texel/blob/master/doc/numlegal.md) of about 4.824 × 10⁴⁴ implies 149 bits at fixed width, about 1.42 million times the capacity of 128 bits in number of IDs. This is a statistical estimate. Even that position definition omits full game history. [John Tromp’s chess ranking](https://github.com/tromp/ChessPositionRanking) discusses the legality and multiplicity issues.

## Run locally

The browser and the .NET 8 command-line tool preserve the integer order of `MHPrototypes/Assets/Tests/PermuradicSystem.cs`. Use the same inventory to decode. The C# API accepts up to 64 integer symbols and reusable output buffers. Both implementations reject out-of-range IDs.

```powershell
node project/test.js
node project/bench-puzzle.js
dotnet build project/cli -c Release
$exe = '.\project\cli\bin\Release\net8.0\Permuradix.exe'
& $exe rank BACA
& $exe unrank AABC 5
& $exe lexrank BACA
& $exe lexunrank AABC 7
& $exe audit AABB
& $exe check
& $exe bench
& $exe bench paired
& $exe bench hart
& $exe bench decode
```

`bench decode` times the original scan, previous hybrid and new direct decoder alongside three Hart variants. `bench hart` separates digit arithmetic, packing and slot placement while checking the paper's IDs. The Node puzzle benchmark compares the complete distance table build with dense, raw and Map addressing.

`audit` enumerates inventories with up to one million arrangements and prints three ID columns for at most 24. It also verifies the dictionary algorithm with all special cases bypassed. `check` runs the built-in suite. `bench` times the prepared codecs. `bench paired` alternates Cakebread and a Hart-ID adapter using Permuradix machinery on the same inputs. The main implementations are [PermutationSpace.cs](project/cli/PermutationSpace.cs), [HartComparison.cs](project/cli/HartComparison.cs), [DictionaryOrder.cs](project/cli/DictionaryOrder.cs) and [permuradix.js](project/permuradix.js).
