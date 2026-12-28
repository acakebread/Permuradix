"use strict";

const assert = require("node:assert/strict");
const Permuradix = require("./permuradix");
const { DictionaryOrder } = Permuradix;
const Puzzle = require("./puzzle");

const pairs = new Permuradix("AABB");
assert.equal(pairs.size, 6n);
assert.equal(pairs.bits, 3);
["AABB", "ABAB", "ABBA", "BAAB", "BABA", "BBAA"].forEach((text, i) => {
  assert.equal(pairs.rank(text), BigInt(i));
  assert.equal(pairs.hartRank(text), BigInt(5 - i));
  assert.equal(pairs.unrank(BigInt(i)), text);
});
for (const bad of ["BA", "AAAA", "AAAB", "AABC"]) {
  assert.throws(() => pairs.rank(bad), RangeError);
  assert.throws(() => pairs.hartRank(bad), RangeError);
}
for (const bad of [-1n, 6n, 2, 0.5]) assert.throws(() => pairs.unrank(bad), RangeError);
assert.throws(() => new Permuradix("A".repeat(65)), RangeError);
for (const text of ["", "AAAAAAAA", "😃😃AA", "AABC", "BANANA", "MISSISSIPPI"]) {
  const space = new Permuradix(text);
  const seen = new Set();
  for (let n = 0n; n < space.size; n++) {
    const arrangement = space.unrank(n);
    assert.equal(space.rank(arrangement), n);
    const other = space.hartRank(arrangement);
    assert(other >= 0n && other < space.size);
    seen.add(other);
  }
  assert.equal(BigInt(seen.size), space.size);
}
assert.equal(new Permuradix("AABC").rank("BACA"), 5n);
assert.equal(new Permuradix("ACBC").hartRank("ACBC"), 10n);

const example = new DictionaryOrder("AABC");
const ordered = "AABC AACB ABAC ABCA ACAB ACBA BAAC BACA BCAA CAAB CABA CBAA".split(" ");
ordered.forEach((s, i) => {
  assert.equal(example.unrank(BigInt(i)), s);
  assert.equal(example.rank(s), BigInt(i));
});
for (const bad of ["AB", "ABCD", "ABCC", "AABCA"]) assert.throws(() => example.rank(bad), RangeError);
for (const bad of [-1n, 12n, 7]) assert.throws(() => example.unrank(bad), RangeError);
for (const s of ["", "AAAA", "👑👑AA", "BANANA".repeat(128),
  Array.from({length: 256}, (_, i) => String.fromCodePoint(1024 + i)).join("")]) {
  const order = new DictionaryOrder(s);
  assert.equal(order.unrank(order.rank(s)), s);
  const symbols = [...s].sort((a,b) => a.codePointAt(0) - b.codePointAt(0));
  assert.equal(order.unrank(0n), symbols.join(""));
  assert.equal(order.unrank(order.size - 1n), symbols.reverse().join(""));
  assert.equal(order.rank(order.unrank(order.size / 2n)), order.size / 2n);
}

const start = "rnbqkbnrpppppppp" + ".".repeat(32) + "PPPPPPPPRNBQKBNR";
const chess = new Permuradix(start);
const dictionaryChess = new DictionaryOrder(start);
assert.equal(dictionaryChess.rank(start), 4610844211644381023620362946112015648756148n);
assert.equal(dictionaryChess.unrank(dictionaryChess.rank(start)), start);
assert.equal(chess.bits, 142);
assert.equal(chess.size, 4634726695587809641192045982323285670400000n);
assert.equal(chess.rank(start), 4620839511914818760709017600001322828458081n);
for (const id of [0n, 1n, 2n ** 128n, chess.rank(start), chess.size - 1n]) {
  assert.equal(chess.rank(chess.unrank(id)), id);
}
console.log("Passed fixtures, validation, repeated symbols and chess.");

const puzzle = new Permuradix(Puzzle.goal);
const lex = new DictionaryOrder(Puzzle.goal);
let previous = "";
assert.equal(puzzle.size, BigInt(Puzzle.size));
const solver = Puzzle.build();
let result;
do result = solver.next(); while (!result.done);
const distance = result.value;
const seen = new Uint8Array(Puzzle.size);
let longest = 0;
for (let id = 0; id < Puzzle.size; id++) {
  const wordInOrder = lex.unrank(BigInt(id));
  assert(wordInOrder > previous);
  assert.equal(lex.rank(wordInOrder), BigInt(id));
  previous = wordInOrder;
  const board = puzzle.unrank(BigInt(id));
  assert.equal(puzzle.rank(board), BigInt(id));
  const hart = Number(puzzle.hartRank(board));
  assert.equal(seen[hart], 0);
  seen[hart] = 1;
  const word = Puzzle.pack(board);
  assert.equal(Puzzle.address(word), id);
  const d = distance[id];
  assert.equal(d === 0, board === Puzzle.goal);
  longest = Math.max(longest, d);
  // A descending path witnesses attainability. No edge reducing the
  // distance by more than one proves there cannot be a shorter path.
  const move = Puzzle.bestMove(board, distance);
  if (d) assert.equal(distance[Puzzle.address(Puzzle.swap(word, ...move))], d - 1);
  for (const [i,j] of Puzzle.edges) {
    assert(Math.abs(d - distance[Puzzle.address(Puzzle.swap(word, i, j))]) <= 1);
  }
}
assert.equal(longest, 18);
console.log("Verified all 369,600 IDs, three rankings, the fast index and every legal swap. Maximum distance 18.");
