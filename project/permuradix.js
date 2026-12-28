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

  #groups = [];
  #indices = new Map();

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
    this.size = size;
    this.length = slots;
    this.bits = size === 1n ? 0 : (size - 1n).toString(2).length;
    Object.freeze(this);
  }

  rank(sequence) {
    const items = [...sequence];
    if (items.length !== this.length) throw new RangeError("Wrong sequence length.");
    const seen = new Uint8Array(this.#groups.length);
    const suffix = new Frequencies(seen);
    const digits = Array(this.#groups.length).fill(0n);
    // Scanning backwards, every occurrence contributes C(eligible slots
    // to its right, occurrence number from the right) to its subset rank.
    for (let i = items.length - 1; i >= 0; i--) {
      const g = this.#indices.get(items[i]);
      if (g === undefined || seen[g] >= this.#groups[g].count) {
        throw new RangeError("Sequence does not match the inventory.");
      }
      const slots = suffix.prefix(g + 1);
      digits[g] += Permuradix.#choose[slots][++seen[g]];
      suffix.add(g, 1);
    }
    let id = 0n;
    for (let g = digits.length - 1; g > 0; g--) {
      id = id * this.#groups[g].radix + digits[g];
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

  unrank(id) {
    if (typeof id !== "bigint" || id < 0n || id >= this.size) {
      throw new RangeError("Expected a BigInt from 0 to " + (this.size - 1n) + ".");
    }
    const digits = this.#groups.map(({ radix }) => {
      const digit = id % radix;
      id /= radix;
      return digit;
    });
    const items = Array(this.length).fill(this.#groups[0]?.symbol);
    const free = new Frequencies(new Uint8Array(this.length).fill(1));
    let remaining = this.length;
    for (let g = digits.length - 1; g > 0; g--) {
      let limit = remaining;
      for (let k = this.#groups[g].count; k; k--) {
        // Invert C(x,k) by finding the largest possible x from the right.
        let x = k - 1, hi = limit;
        while (x + 1 < hi) {
          const mid = (x + hi) >> 1;
          if (Permuradix.#choose[mid][k] <= digits[g]) x = mid;
          else hi = mid;
        }
        digits[g] -= Permuradix.#choose[x][k];
        const position = free.select(remaining - 1 - x);
        items[position] = this.#groups[g].symbol;
        free.add(position, -1);
        remaining--;
        limit = x;
      }
    }
    return items.join("");
  }
}

if (typeof module !== "undefined") {
  module.exports = Permuradix;
  module.exports.DictionaryOrder = DictionaryOrder;
}
