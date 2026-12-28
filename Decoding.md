# Decoding without a full scan

The two orders answer different questions. **Cakebread** groups arrangements with the same positions of the highest symbols. **Dictionary** groups arrangements with the same prefix. Both assign exactly the integers 0 through N−1. Neither guarantees one adjacent swap between neighbours. Even in AABB, moving from ID 2 to 3 changes ABBA to BAAB.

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

## Keeping existing Cakebread IDs

The [new C# decoder](project/cli/SlotSelection.cs) separates each symbol’s digit as before. It groups consecutive digits into 64-bit chunks first, saving divisions on large integers.

For a digit with j copies, find the largest x with C(x,j) ≤ digit. Place a copy x free slots from the right, subtract C(x,j), and repeat for j−1 with a smaller upper bound. This is [greedy combination unranking, equation A2](https://api.newton.ac.uk/website/v0/events/preprints/NI11033#page=10). A singleton gives x directly. For two copies the triangular-number formula gives x. Larger groups need at most six binary-search decisions per copy in the 64-slot implementation.

For dense groups the old scan is cheaper. The new decoder uses it only when at most eight free slots remain per copy in the group. Summing those scan lengths over all groups gives at most 8n probes. Sparse groups instead use the bounded search above and place the chosen mask into the free slots. These bounds depend on the 64-slot word size. The JavaScript Cakebread version uses binary search and a tree of free positions.

## Timings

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

Run the commands in the [README](README.md) to reproduce the checks. The C# audit compares against independently generated dictionary order, the original decoder and both Hart variants. The JavaScript tests also check lengths above 64.
