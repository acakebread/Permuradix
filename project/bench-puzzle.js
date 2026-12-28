"use strict";

// Compare the same breadth-first search with three ways of storing distances.
// Keep packed words in the queue so no variant needs to decode a rank.
const assert = require("node:assert/strict");
const { performance } = require("node:perf_hooks");
const { goal, size, edges, pack, swap, address, build } = require("./puzzle");

function solve(mode) {
  const dense = mode === "dense", keyed = mode === "map";
  // Reserve zero for unseen and store distance + 1. Both arrays avoid an
  // explicit fill, which would especially penalise the large raw table.
  const table = keyed ? new Map() : new Uint8Array(dense ? size : 2 ** 24);
  const queue = new Uint32Array(size);
  queue[0] = pack(goal);
  if (keyed) table.set(queue[0], 0);
  else table[dense ? address(queue[0]) : queue[0]] = 1;
  let end = 1;
  for (let head = 0; head < end; head++) {
    const word = queue[head];
    const distance = keyed ? table.get(word) : table[dense ? address(word) : word] - 1;
    for (let k = 0; k < edges.length; k++) {
      const next = swap(word, edges[k][0], edges[k][1]);
      if (next === word) continue;
      if (keyed) {
        if (table.has(next)) continue;
        table.set(next, distance + 1);
      } else {
        const index = dense ? address(next) : next;
        if (table[index] !== 0) continue;
        table[index] = distance + 2;
      }
      queue[end++] = next;
    }
  }
  assert.equal(end, size);
  return { table, queue };
}

// Verify every distance against the actual browser solver outside the timer.
const generator = build();
let step;
do step = generator.next(); while (!step.done);
const modes = ["dense", "raw", "map"];
const timings = modes.map(() => []);
for (const mode of modes) {
  const { table, queue } = solve(mode);
  for (const word of queue) {
    const id = address(word);
    const d = mode === "map" ? table.get(word) : table[mode === "dense" ? id : word] - 1;
    assert.equal(d, step.value[id]);
  }
}
const rounds = 9;
for (let round = 0; round < rounds; round++) {
  for (let offset = 0; offset < modes.length; offset++) {
    const i = (round + offset) % modes.length;
    const start = performance.now();
    solve(modes[i]);
    timings[i].push(performance.now() - start);
  }
}
console.log("Node %s, %d states, %d builds per method, median ms [min, max]", process.version, size, rounds);
for (const [i, times] of timings.entries()) {
  times.sort((a, b) => a - b);
  console.log("%s   %s [%s, %s]", modes[i], times[rounds >> 1].toFixed(1),
    times[0].toFixed(1), times.at(-1).toFixed(1));
}
