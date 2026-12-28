"use strict";

// Fast path for a 4 x 3 board with three copies each of A, B, C and D.
// A 24-bit word is handy for swaps. The dense ID is the table address.
const Puzzle = (() => {
  const goal = "ABCD".repeat(3);
  const size = 220 * 84 * 20; // C(12,3) * C(9,3) * C(6,3)
  const edges = [];
  for (let i = 0; i < 12; i++) {
    if (i % 4 !== 3) edges.push([i, i + 1]);
    if (i < 8) edges.push([i, i + 4]);
  }

  function pack(board) {
    let word = 0;
    for (let i = 0; i < 12; i++) word = (word << 2) | (board.charCodeAt(i) - 65);
    return word;
  }

  function swap(word, i, j) {
    const a = 22 - 2 * i, b = 22 - 2 * j;
    const diff = ((word >> a) ^ (word >> b)) & 3;
    return word ^ (diff << a) ^ (diff << b);
  }

  // Three-set masks in increasing numeric order have precisely the
  // binomial-sum order in Permuradix.rank. Leading zeros don't matter.
  const subset = new Uint8Array(4096);
  let index = 0;
  for (let a = 2; a < 12; a++) {
    for (let b = 1; b < a; b++) {
      for (let c = 0; c < b; c++) subset[(1 << a) | (1 << b) | (1 << c)] = index++;
    }
  }

  // Precompute masks for each six-tile half. C ignores D's slots and B
  // ignores both C and D, so the half widths vary for those two digits.
  const maskD = new Uint8Array(4096);
  const maskC = new Uint8Array(4096), widthC = new Uint8Array(4096);
  const maskB = new Uint8Array(4096), widthB = new Uint8Array(4096);
  for (let half = 0; half < 4096; half++) {
    for (let shift = 10; shift >= 0; shift -= 2) {
      const x = (half >> shift) & 3;
      maskD[half] = (maskD[half] << 1) | (x === 3);
      if (x === 3) continue;
      widthC[half]++;
      maskC[half] = (maskC[half] << 1) | (x === 2);
      if (x === 2) continue;
      widthB[half]++;
      maskB[half] = (maskB[half] << 1) | (x === 1);
    }
  }

  // Only for words with the known inventory. Use Permuradix for user input.
  function address(word) {
    const hi = word >> 12, lo = word & 4095;
    const d = subset[(maskD[hi] << 6) | maskD[lo]];
    const c = subset[(maskC[hi] << widthC[lo]) | maskC[lo]];
    const b = subset[(maskB[hi] << widthB[lo]) | maskB[lo]];
    return (d * 84 + c) * 20 + b;
  }

  // Reverse breadth-first search. Swaps are reversible and have unit
  // cost, so the first visit gives the minimum distance to the goal.
  function* build() {
    const distance = new Uint8Array(size).fill(255);
    const queue = new Uint32Array(size);
    queue[0] = pack(goal);
    distance[address(queue[0])] = 0;
    let end = 1;
    for (let head = 0; head < end; head++) {
      const word = queue[head];
      const nextDistance = distance[address(word)] + 1;
      for (let k = 0; k < edges.length; k++) {
        const edge = edges[k];
        const next = swap(word, edge[0], edge[1]);
        if (next === word) continue;
        const id = address(next);
        if (distance[id] !== 255) continue;
        distance[id] = nextDistance;
        queue[end++] = next;
      }
      if ((head & 16383) === 16383) yield end;
    }
    if (end !== size) throw new Error("Incomplete solution table");
    return distance;
  }

  function bestMove(board, distance) {
    const word = pack(board);
    const moves = distance[address(word)];
    return edges.find(([i, j]) => distance[address(swap(word, i, j))] === moves - 1);
  }

  return { goal, size, edges, pack, swap, address, build, bestMove };
})();

if (typeof module !== "undefined") module.exports = Puzzle;
