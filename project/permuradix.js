"use strict";

// Fenwick tree. One branch per level, even when most counts are zero.
// prefix(end) counts [0,end). select(q) finds the key of live copy q.
class Frequencies {
  constructor(counts) {
    this.tree = new Uint32Array(counts.length + 1);
    for (let i = 1; i < this.tree.length; i++) {
      this.tree[i] += counts[i - 1];
      const parent = i + (i & -i);
      if (parent < this.tree.length) this.tree[parent] += this.tree[i];
    }
    this.step = counts.length ? 2 ** Math.floor(Math.log2(counts.length)) : 0;
  }

  add(key, delta) {
    for (let i = key + 1; i < this.tree.length; i += i & -i) this.tree[i] += delta;
  }

  prefix(end) {
    let total = 0;
    for (let i = end; i; i -= i & -i) total += this.tree[i];
    return total;
  }

  select(q) {
    let key = 0;
    for (let step = this.step; step; step >>>= 1) {
      const next = key + step;
      if (next < this.tree.length && this.tree[next] <= q) {
        q -= this.tree[next];
        key = next;
      }
    }
    return key;
  }
}

// Works beyond 64 symbols. No factorial or Pascal table required.
class DictionaryOrder {
  #keys;
  #indices;
  #counts;

  constructor(inventory) {
    const counts = new Map();
    let ways = 1n, length = 0;
    for (const c of inventory) {
      if (typeof c !== "string" || [...c].length !== 1) throw new TypeError("Expected single symbols.");
      const count = (counts.get(c) || 0) + 1;
      counts.set(c, count);
      ways = ways * BigInt(++length) / BigInt(count);
    }
    this.#keys = [...counts.keys()].sort((a, b) => a.codePointAt(0) - b.codePointAt(0));
    this.#indices = new Map(this.#keys.map((c, i) => [c, i]));
    this.#counts = this.#keys.map(c => counts.get(c));
    this.size = ways;
    this.length = length;
    this.bits = ways === 1n ? 0 : (ways - 1n).toString(2).length;
    Object.freeze(this);
  }

  rank(sequence) {
    const counts = this.#counts.slice();
    const live = new Frequencies(counts);
    let ways = this.size, id = 0n, remaining = this.length;
    for (const c of sequence) {
      const key = this.#indices.get(c);
      if (!counts[key]) throw new RangeError("Sequence does not match the inventory.");
      const n = BigInt(remaining--);
      id += ways * BigInt(live.prefix(key)) / n;
      ways = ways * BigInt(counts[key]--) / n;
      live.add(key, -1);
    }
    if (remaining) throw new RangeError("Wrong sequence length.");
    return id;
  }

  unrank(id) {
    if (typeof id !== "bigint" || id < 0n || id >= this.size) throw new RangeError("Invalid dictionary ID.");
    const counts = this.#counts.slice();
    const live = new Frequencies(counts);
    const result = [];
    let ways = this.size;
    for (let left = this.length; left; left--) {
      const n = BigInt(left);
      // The quotient is a copy index, always smaller than the bag length.
      const key = live.select(Number(id * n / ways));
      result.push(this.#keys[key]);
      id -= ways * BigInt(live.prefix(key)) / n;
      ways = ways * BigInt(counts[key]--) / n;
      live.add(key, -1);
    }
    return result.join("");
  }
}

// Map an ordinal to a free position within a byte, then a 32-bit word.
const byteCount = new Uint8Array(256);
const byteSelect = new Uint8Array(256 * 8);
for (let byte = 1; byte < 256; byte++) {
  for (let bits = byte; bits; bits &= bits - 1) {
    byteSelect[8 * byte + byteCount[byte]++] = 31 - Math.clz32(bits & -bits);
  }
}

function population(word) {
  return byteCount[word & 255] + byteCount[(word >>> 8) & 255] +
         byteCount[(word >>> 16) & 255] + byteCount[word >>> 24];
}

function select32(word, ordinal) {
  const a = byteCount[word & 255], ab = a + byteCount[(word >>> 8) & 255];
  if (ordinal < a) return byteSelect[8 * (word & 255) + ordinal];
  if (ordinal < ab) return 8 + byteSelect[8 * ((word >>> 8) & 255) + ordinal - a];
  const abc = ab + byteCount[(word >>> 16) & 255];
  if (ordinal < abc) return 16 + byteSelect[8 * ((word >>> 16) & 255) + ordinal - ab];
  return 24 + byteSelect[8 * (word >>> 24) + ordinal - abc];
}

// The bit length and top six bits identify a narrow interval. Take the
// high word before converting to Number so even 61-bit ranks stay exact.
function rankBucket(r) {
  if (r < 64n) return Number(r);
  const shift = r <= 0xffffffffn ? 26 - Math.clz32(Number(r)) : 58 - Math.clz32(Number(r >> 32n));
  return (shift << 5) + Number(r >> BigInt(shift));
}

// Keep the integer order of MHPrototypes/Assets/Tests/PermuradicSystem.cs.
// A digit selects the slots of one symbol among all symbols <= it.
class Permuradix {
  static #choose = (() => {
    const rows = Array.from({ length: 65 }, () => Array(65).fill(0n));
    for (let n = 0; n <= 64; n++) {
      rows[n][0] = 1n;
      for (let k = 1; k <= n; k++) rows[n][k] = rows[n - 1][k - 1] + rows[n - 1][k];
    }
    return rows;
  })();

  // Adjacent positive C(x,j) thresholds for j >= 2 are further apart
  // than a bucket. Its upper candidate can overshoot by just one slot.
  static #inverse = Array.from({ length: 33 }, (_, j) => {
    if (j < 2) return null;
    const row = new Uint8Array(rankBucket(Permuradix.#choose[64][j] - 1n) + 1);
    let x = j - 1;
    for (let b = 0; b < row.length; b++) {
      if (x < 63 && rankBucket(Permuradix.#choose[x + 1][j]) === b) x++;
      row[b] = x;
    }
    return row;
  });

  #groups = [];
  #indices = new Map();
  #sorted;

  constructor(inventory) {
    const items = [...inventory];
    if (items.length > 64) throw new RangeError("Use at most 64 symbols.");
    const counts = new Map();
    for (const item of items) {
      if (typeof item !== "string" || [...item].length !== 1) {
        throw new TypeError("Each symbol must be one Unicode code point.");
      }
      counts.set(item, (counts.get(item) || 0) + 1);
    }
    let slots = 0;
    let size = 1n;
    for (const symbol of [...counts.keys()].sort((a, b) => a.codePointAt(0) - b.codePointAt(0))) {
      const count = counts.get(symbol);
      slots += count;
      const radix = Permuradix.#choose[slots][count];
      this.#indices.set(symbol, this.#groups.length);
      this.#groups.push({ symbol, count, slots, radix });
      size *= radix;
    }
    this.#sorted = this.#groups.map(g => g.symbol.repeat(g.count)).join("");
    this.size = size;
    this.length = slots;
    this.bits = size === 1n ? 0 : (size - 1n).toString(2).length;
    Object.freeze(this);
  }

  rank(sequence) {
    const items = [...sequence];
    if (items.length !== this.length) throw new RangeError("Wrong sequence length.");
    const width = (items.length + 31) >> 5;
    const masks = new Int32Array(width * this.#groups.length);
    for (let i = 0; i < items.length; i++) {
      const g = this.#indices.get(items[items.length - 1 - i]);
      if (g === undefined) throw new RangeError("Sequence does not match the inventory.");
      masks[g * width + (i >> 5)] |= 1 << (i & 31);
    }
    const free = new Int32Array(width).fill(-1);
    let id = 0n;
    for (let g = this.#groups.length - 1; g > 0; g--) {
      let digit = 0n, seen = 0, right = 0;
      for (let b = 0; b < width; b++) {
        const mask = masks[g * width + b];
        for (let bits = mask; bits; bits &= bits - 1) {
          const below = (bits & -bits) - 1;
          digit += Permuradix.#choose[right + population(below & free[b])][++seen];
        }
        right += population(free[b]);
        free[b] ^= mask;
      }
      if (seen !== this.#groups[g].count) throw new RangeError("Sequence does not match the inventory.");
      id = id * this.#groups[g].radix + digit;
    }
    return id;
  }

  // Comparison only. Same symbol priority, Hart et al. §§3.1–3.2.
  // Their first choice is least significant and a one sorts before a zero.
  hartRank(sequence) {
    let remaining = [...sequence];
    if (remaining.length !== this.length) throw new RangeError("Wrong sequence length.");
    let id = 0n, stride = 1n;
    for (let i = this.#groups.length - 1; i >= 0; i--) {
      const { symbol, count, radix } = this.#groups[i];
      let ones = count, digit = 0n;
      for (let p = 0; p < remaining.length && ones; p++) {
        if (remaining[p] === symbol) ones--;
        else digit += Permuradix.#choose[remaining.length - 1 - p][ones - 1];
      }
      if (ones) throw new RangeError("Sequence does not match the inventory.");
      id += stride * digit;
      stride *= radix;
      remaining = remaining.filter(x => x !== symbol);
    }
    return id;
  }

  // Literal inverse of the Hart digit convention: occupied slots precede
  // empty slots, and the first symbol group is the least significant digit.
  hartUnrank(id) {
    if (typeof id !== "bigint" || id < 0n || id >= this.size) throw new RangeError("Invalid Hart ID.");
    const result = Array(this.length).fill(this.#groups[0]?.symbol);
    let available = Array.from({ length: this.length }, (_, i) => i);
    for (let g = this.#groups.length - 1; g > 0; g--) {
      const { count, radix, symbol } = this.#groups[g];
      let digit = id % radix;
      id /= radix;
      let left = count;
      const unchosen = [];
      for (let p = 0; p < available.length; p++) {
        const firstBlock = left ? Permuradix.#choose[available.length - p - 1][left - 1] : 0n;
        if (left && digit < firstBlock) {
          result[available[p]] = symbol;
          left--;
        } else {
          digit -= firstBlock;
          unchosen.push(available[p]);
        }
      }
      if (left || digit) throw new Error("Hart inverse failed.");
      available = unchosen;
    }
    return result.join("");
  }

  unrank(id) {
    if (typeof id !== "bigint" || id < 0n || id >= this.size) {
      throw new RangeError("Expected a BigInt from 0 to " + (this.size - 1n) + ".");
    }
    if (id === 0n) return this.#sorted;
    const digits = Array(this.#groups.length);
    for (let g = 1; g < digits.length; g++) {
      if (g === digits.length - 1) digits[g] = id;
      else {
        digits[g] = id % this.#groups[g].radix;
        id /= this.#groups[g].radix;
      }
    }
    const items = Array(this.length).fill(this.#groups[0]?.symbol);
    // Bit zero of the low word is the rightmost slot.
    let low = this.length >= 32 ? -1 : (2 ** this.length - 1) | 0;
    let high = this.length > 32 ? (2 ** (this.length - 32) - 1) | 0 : 0;
    for (let g = digits.length - 1; g > 0; g--) {
      const { count, slots, radix, symbol } = this.#groups[g];
      const holes = 2 * count > slots;
      let rank = holes ? radix - 1n - digits[g] : digits[g];
      const lower = population(low);
      let lo = 0, hi = 0;
      for (let j = holes ? slots - count : count; j; j--) {
        if (!rank) {
          // All remaining choices form a run at the right of the free slots.
          if (j <= lower) lo |= low & (-1 >>> (31 - select32(low, j - 1)));
          else {
            lo = low;
            hi |= high & (-1 >>> (31 - select32(high, j - 1 - lower)));
          }
          break;
        }
        let x;
        if (j === 1) x = Number(rank);
        else {
          x = Permuradix.#inverse[j][rankBucket(rank)];
          if (Permuradix.#choose[x][j] > rank) x--;
          rank -= Permuradix.#choose[x][j];
        }
        if (x < lower) lo |= 1 << select32(low, x);
        else hi |= 1 << select32(high, x - lower);
      }
      if (holes) { lo ^= low; hi ^= high; }
      low ^= lo;
      high ^= hi;
      for (; lo; lo &= lo - 1) items[this.length - 32 + Math.clz32(lo & -lo)] = symbol;
      for (; hi; hi &= hi - 1) items[this.length - 64 + Math.clz32(hi & -hi)] = symbol;
    }
    return items.join("");
  }
}

if (typeof module !== "undefined") {
  module.exports = Permuradix;
  module.exports.DictionaryOrder = DictionaryOrder;
}
