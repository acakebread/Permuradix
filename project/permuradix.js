"use strict";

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
    const digits = Array(this.#groups.length).fill(0n);
    // Scanning backwards, every occurrence contributes C(eligible slots
    // to its right, occurrence number from the right) to its subset rank.
    for (let i = items.length - 1; i >= 0; i--) {
      const g = this.#indices.get(items[i]);
      if (g === undefined || seen[g] >= this.#groups[g].count) {
        throw new RangeError("Sequence does not match the inventory.");
      }
      let slots = seen[g];
      for (let j = 0; j < g; j++) slots += seen[j];
      digits[g] += Permuradix.#choose[slots][++seen[g]];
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
    const items = Array(this.length);
    // Place high symbols first. A slot with 'after' free slots following
    // it is skipped by exactly C(after, left) smaller choices.
    for (let g = digits.length - 1; g >= 0; g--) {
      const group = this.#groups[g];
      let after = group.slots;
      let left = group.count;
      for (let p = 0; left > 0; p++) {
        if (items[p] !== undefined) continue;
        const skip = Permuradix.#choose[--after][left];
        if (digits[g] >= skip) {
          items[p] = group.symbol;
          digits[g] -= skip;
          left--;
        }
      }
    }
    return items.join("");
  }
}

if (typeof module !== "undefined") module.exports = Permuradix;
