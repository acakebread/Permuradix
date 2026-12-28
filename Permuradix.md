# Permuradix

**Number every distinct ordering of a known bag of symbols, from 0 without gaps.**

Start with the smallest symbol. Its copies have only one arrangement. Add each
larger symbol in turn. When adding `k` identical copies to make `n` slots, the
only decision is which `k` slots they occupy. That decision is one digit in
base `C(n,k)`.

## One digit

Mark the new slots with 1 and the old slots with 0. Sort these masks as
ordinary binary integers. The digit is the mask's zero-based position.

| Arrangement | AABB | ABAB | ABBA | BAAB | BABA | BBAA |
|---|---|---|---|---|---|---|
| B mask | 0011 | 0101 | 0110 | 1001 | 1010 | 1100 |
| Digit | 0 | 1 | 2 | 3 | 4 | 5 |

No list is needed. With `n` slots and `k` ones left, exactly `C(n−1,k)`
masks begin with 0. Seeing a 1 skips that entire block. Decoding uses the
same boundary. Take `C(a,b) = 0` when `b > a`.

## Reference algorithm

The scan below shows how the numbering works. The [v0.3 decoder](Decoding.md)
uses the leading bits of each residual to jump to the next copy directly.

```text
encode(s)                             decode(bag, id)
  id = 0, stride = 1                    s = empty
  for each distinct x, ascending        for each distinct x, ascending
    t = s filtered to symbols ≤ x         k = count of x in bag
    n = length(t), k = count(x,t)         n = length(s) + k
    base = C(n,k), d = 0                  id, d = divmod(id, C(n,k))
    for y in t from left to right         t = empty
      n -= 1                              while n > 0
      if y == x                             n -= 1
        d += C(n,k)                         if d ≥ C(n,k)
        k -= 1                                d -= C(n,k), k -= 1
    id += stride × d                          append x to t
    stride *= base                          else append next symbol of s to t
                                          s = t
  return id                             return s
```

For **BACA**, adding B to AA gives BAA, digit 2 in base 3. Adding C gives
BACA, digit 1 in base 4. The ID is **2 + 3 × 1 = 5**. Dividing 5 by 3
recovers remainder 2 and quotient 1.

## Why the range is minimal

If the old IDs fill `0…M−1`, digit `d` shifts that whole block by `d × M`.
The blocks touch without overlapping. The final size is the product of the
bases, `N = n! / ∏ count(x)!`. Reject IDs outside `0…N−1`. Every valid ID
has exactly one inverse, and fewer than N integers cannot distinguish N arrangements.
