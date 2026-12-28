# Direct decoding of Cakebread numbers

The two orders answer different questions. **Cakebread** groups arrangements with the same positions of the highest symbols. **Dictionary** groups arrangements with the same prefix. Both assign exactly the integers 0 through N−1. Neither guarantees one adjacent swap between neighbours. Even in AABB, moving from ID 2 to 3 changes ABBA to BAAB.

## Recovering positions from a digit

For ID zero, return the sorted inventory. For other IDs, division with remainder gives one digit per symbol type. Within each digit, the next position is determined by the remaining value. In v0.3 the decoder obtains that position with **one table lookup and at most one binomial comparison**. There is no loop over candidate positions.

Let `r` be the residual digit, with `j` copies left to place. Number free slots from the right, starting at zero. The leftmost remaining copy is at the unique x satisfying

```text
C(x,j) ≤ r < C(x+1,j)
```

There are `C(x,j)` ways to place every copy strictly to the right of x. Subtract those ways after choosing x. Pascal’s identity gives `0 ≤ r − C(x,j) < C(x,j−1)`, so the next x must be smaller. This is the usual [greedy combination inverse, equation A2](https://api.newton.ac.uk/website/v0/events/preprints/NI11033#page=10). The shortcut is how we evaluate it.

### Why six leading bits suffice

For positive r keep its bit length and its leading six bits. All integers below 64 have their own entry. Above that, each entry represents integers in `[p × 2ˢ, (p+1) × 2ˢ)` with `32 ≤ p ≤ 63`. The ratio of any two positive values in one such interval is less than `33/32` when the larger is divided by the smaller.

Two consecutive positive thresholds for `j ≥ 2` and `x+1 ≤ 64` are further apart.

```text
C(x+1,j) / C(x,j) = (x+1) / (x+1−j) ≥ 64/62 > 33/32
```

So an interval can contain **at most one threshold**. Store the largest possible x in each interval. If its threshold exceeds the actual residual, the answer is exactly x−1. The full integer decides this last comparison, even above 2⁵³.

```text
while j > 0
    if r = 0, fill the rightmost j free slots and finish this digit
    if j = 1, place the last copy at ordinal r and finish this digit
    s = max(0, bit_length(r) − 6)
    x = inverse[j][32 × s + (r >> s)]
    if C(x,j) > r, decrease x by one
    mark ordinal x
    r = r − C(x,j)
    j = j − 1
```

### Two neighbouring IDs that need the final comparison

Take 15 As and three Bs. IDs 679 and 680 both fall in the interval 672–687. The table gives x = 17. The exact boundary is `C(17,3) = 680`.

| ID | Leftmost B, counting from zero at the right | Residual | Remaining B ordinals | Result |
|---:|---:|---:|---|---|
| 679 | 16 | 679 − 560 = 119 | 15, 14 | `ABBBAAAAAAAAAAAAAA` |
| 680 | 17 | 680 − 680 = 0 | 1, 0 in one step | `BAAAAAAAAAAAAAAABB` |

Zero has two meanings here. A zero **whole ID** fixes the entire sorted word. A zero **digit residual** fixes only the remaining copies for this digit. Other digits can still be nonzero.

### Cost and limits

If a group occupies more than half of m free slots, take its holes instead. Flipping the mask reverses its ordering, so the holes have digit `C(m,j) − 1 − r`. This keeps j at most 32. Both implementations build the same 41,047 one-byte entries once from binomial thresholds. The table is shared by every inventory. Its size excludes Pascal’s triangle, byte-position tables and runtime object overhead.

For group counts cᵢ and free counts mᵢ, the total number of position lookups is at most `Σ min(cᵢ, mᵢ−cᵢ) ≤ n`. The encoder adds at most one binomial term per copy. Each output symbol takes a bounded amount of slot work. Both directions therefore have **linear slot work for prepared inventories of up to 64 positions**, with no factor for the number of types. Reading or writing n symbols still takes n steps.

The [C# decoder](project/cli/SlotSelection.cs) maps ordinals to physical positions using byte counts and a small selection table, with hardware bit deposit for groups where available. [JavaScript](project/permuradix.js) uses two 32-bit words and byte counts. C# splits a rank of up to 296 bits in [at most five words](project/cli/ChunkDivision.cs). Both use exact arithmetic.

The proof depends on the configured maximum. For a larger maximum M, keeping `ceil(log₂ M)` leading bits gives the same gap argument, at the cost of a larger table. Multiword slot selection and arithmetic would need separate cost analysis. This result makes no claim of linear bit complexity for unbounded integers.

The [technical review](TechnicalReview.md) compares the original scan, v0.2.3 hybrid and direct decoders on the same inputs. Run `bench decode` for timings and `check` for boundary tests.

## Dictionary order in one page

Suppose the remaining sorted bag contains **n** letters with **W** distinct arrangements. A letter appearing **c** times begins exactly **W × c / n** of them. Fixing one copy reduces the numerator of the multinomial by a factor of n and the denominator by a factor of c.

If **s** copies in the bag sort before that letter, its block starts at **W × s / n**. For a zero-based ID **r** within that block,

```text
W × s / n ≤ r < W × (s + c) / n
         s ≤ floor(r × n / W) < s + c
```

So **floor(r × n / W)** points straight to a copy of the right letter in the sorted bag. No search through earlier arrangements or trial of each possible next symbol is needed.

| Remaining bag | W | Local ID | Copy index | Take | Skip | New ID |
|---|---:|---:|---:|---|---:|---:|
| AABC | 12 | 7 | 2 | B | 6 | 1 |
| AAC | 3 | 1 | 1 | A | 0 | 1 |
| AC | 2 | 1 | 1 | C | 1 | 0 |
| A | 1 | 0 | 0 | A | 0 | 0 |

The output is **BACA**. Encoding the same letters adds the same skipped blocks, giving 6 + 0 + 1 + 0 = 7.

```text
encode, starting with id = 0         decode, starting with id in [0,W)
for x in the input                  while n > 0
                                      x = sorted copy at floor(id × n / W)
  s,c = smaller copies, copies of x   s,c = smaller copies, copies of x
  id += W × s / n                     id -= W × s / n
  W = W × c / n                       W = W × c / n
  remove one x and decrement n        emit x, remove one x and decrement n
```

Multiply before dividing. Only the copy index needs rounding. For AABB, W/n is 6/4 but the A block has exactly 6 × 2 / 4 = 3 arrangements. This is the established [lexicographic multiset recurrence](https://doc.sagemath.org/html/en/reference/combinat/sage/combinat/permutation.html).

## What makes the selection cheap?

- **Prepared C# codec, up to 64 slots.** Each bit in a word stands for a copy in the sorted bag. Count the live bits below a letter to get s. Count them inside its block to get c. Selecting the requested live bit takes one hardware bit-deposit operation on supported x64 systems or at most six splits in software. Erase a copy by clearing a bit. The output is written from left to right. Two-symbol bags already have dictionary order in the Cakebread codec. All-distinct bags use Lehmer digits.
- **JavaScript dictionary codec, including larger bags.** A [Fenwick tree](https://blogs.asarkar.com/assets/docs/algorithms/Fenwick%20Tree%20-%20Fenwick.pdf) stores counts by symbol. It finds the requested copy and updates the count in O(log(k+1)) steps for k distinct symbols. No array elements need shifting.

With prepared counts, the C# codec does bounded selection work per output letter. The general dictionary implementation takes O(n log(k+1)) count operations, linear in n for a fixed alphabet. Both use O(n) rank arithmetic operations. Larger IDs make multiplications and divisions more expensive. This is not a claim of linear bit complexity for unrestricted inputs. Building and sorting the inventory is separate.

The UI and C# tool accept at most 64 slots. For larger bags the JavaScript API can be used directly from the repository root.

```js
const { DictionaryOrder } = require("./project/permuradix.js");
const text = "BANANA".repeat(128);
const order = new DictionaryOrder(text);
const id = order.rank(text);
console.log(order.unrank(id) === text);
```

## Historical v0.2 timings

Median nanoseconds per decode in one local .NET 8.0.34 Release run. Nine rounds of 8,192 shuffled inputs per case, tiered compilation off, hardware bit deposit enabled. The same arrangements were ranked under each order before timing. The Scan column uses the v0.1 approach. The Cakebread column includes both the new placement method and batched digit arithmetic.

| Inventory | Old scan | Cakebread | Dictionary |
|---|---:|---:|---:|
| AABB | 59 | 40 | 44 |
| 12 puzzle tiles | 208 | 128 | 237 |
| Four Bs among 60 As | 129 | 159 | 167 |
| 32 of each | 481 | 347 | 358 |
| Starting chess inventory | 1,728 | 1,311 | 9,897 |
| 64 distinct symbols | 8,675 | 4,428 | 4,407 |

Dictionary order can require large integer operations for every output symbol. Cakebread can combine several digits per large division. Less searching does not guarantee a shorter running time. The benchmark compares specific implementations, and the same optimisations can transfer between mixed-radix numberings.

For the historical version use tag v0.2.0. The current [README](README.md) has the commands for the new tests.
