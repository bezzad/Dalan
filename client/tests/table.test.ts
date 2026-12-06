// Rules: CLI-179
// A bot's table (REL-68) drawn as a real table: right-to-left aware, numbers kept left to right, text nodes only.
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { formatNodes, formatTree, textDirection } from "../src/format.ts";
import type { Entity } from "../src/messages.ts";

/** Just enough of the DOM to draw formatted text in Node. */
class FakeNode {
  readonly tag: string;
  readonly text: string;
  readonly attributes = new Map<string, string>();
  readonly children: FakeNode[] = [];
  className = "";
  readonly classList = { add: (name: string) => { this.className = `${this.className} ${name}`.trim(); } };
  constructor(tag: string, text = "") { this.tag = tag; this.text = text; }
  append(...nodes: FakeNode[]): void { this.children.push(...nodes); }
  setAttribute(name: string, value: string): void { this.attributes.set(name, value); }
  addEventListener(): void {}
  get content(): string { return this.text + this.children.map(child => child.content).join(""); }
}
Object.assign(globalThis, {
  document: { createElement: (tag: string) => new FakeNode(tag), createTextNode: (text: string) => new FakeNode("#text", text) },
});
const all = (nodes: FakeNode[]): FakeNode[] => nodes.flatMap(node => [node, ...all(node.children)]);

const text = "نام | ساعت\nعلی | 12:30";
const table: Entity = {
  type: "table", offset: 0, length: text.length,
  table: {
    rows: [[{ text: "نام" }, { text: "ساعت" }], [{ text: "علی", entities: [{ type: "bold", offset: 0, length: 3 }] }, { text: "12:30" }]],
    align: [null, "center"],
  },
};

test("CLI-179 a Persian column: the table and its Persian cells go right to left, a time stays left to right", () => {
  const [box] = formatNodes(formatTree(text, [table])) as unknown as FakeNode[];
  assert.equal(box!.tag, "div");
  assert.equal(box!.className, "table-scroll");
  const element = box!.children[0]!;
  assert.equal(element.tag, "table");
  assert.equal(element.attributes.get("dir"), "rtl");

  const [header, row] = element.children;
  assert.deepEqual(header!.children.map(cell => [cell.tag, cell.content]), [["th", "نام"], ["th", "ساعت"]]);
  assert.equal(header!.children[0]!.attributes.get("dir"), "auto");
  assert.equal(header!.children[1]!.className, "align-center");
  assert.equal(row!.children[0]!.children[0]!.tag, "strong");

  const time = row!.children[1]!;
  assert.equal(time.tag, "td");
  assert.equal(time.attributes.has("dir"), false);
  assert.equal(time.children[0]!.tag, "span");
  assert.equal(time.children[0]!.attributes.get("dir"), "ltr");
  assert.equal(time.content, "12:30");
});

test("CLI-179 the direction comes from the first letter; numbers have none", () => {
  assert.equal(textDirection("12:30 سلام"), "rtl");
  assert.equal(textDirection("Name نام"), "ltr");
  assert.equal(textDirection("۱۲:۳۰ - 1500"), null);
});

test("CLI-179 markup in a cell stays text", () => {
  const cell = "<img src=x>";
  const nodes = formatNodes(formatTree(cell, [{ type: "table", offset: 0, length: cell.length, table: { rows: [[{ text: cell }]] } }])) as unknown as FakeNode[];
  assert.equal(all(nodes).some(node => node.tag === "img"), false);
  assert.equal(nodes[0]!.content, cell);
});

test("CLI-179 a table with no rows shows its plain lines", () => {
  const nodes = formatNodes(formatTree("a | b", [{ type: "table", offset: 0, length: 5, table: { rows: [] } }])) as unknown as FakeNode[];
  assert.equal(nodes[0]!.content, "a | b");
});

test("CLI-179 a wide table scrolls inside the bubble, not the page, with design-system colours", () => {
  const css = readFileSync(new URL("../public/app.css", import.meta.url), "utf8");
  assert.match(css, /\.messages \.table-scroll \{[^}]*max-width: 100%;[^}]*overflow-x: auto;/);
  assert.match(css, /\.messages \.table-scroll th, \.messages \.table-scroll td \{[^}]*border: 1px solid var\(--line\);[^}]*color: var\(--text\);[^}]*background: var\(--surface\);/);
  assert.match(css, /\.messages \.table-scroll th \{[^}]*background: var\(--surface-2\);/);
});
