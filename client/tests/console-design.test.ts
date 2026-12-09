import { readdirSync, readFileSync } from "node:fs";
import assert from "node:assert/strict";
import { join, relative, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { test } from "node:test";

const web = fileURLToPath(new URL("../../agent/Dalan.Agent/Console/web/", import.meta.url));
const files = readdirSync(web, { withFileTypes: true, recursive: true })
  .filter(entry => entry.isFile())
  .map(entry => relative(web, join(entry.parentPath, entry.name)))
  .filter(file => file.split(sep)[0] !== "vendor");
const read = (file: string) => readFileSync(join(web, file), "utf8");
const definesButton = /\bh\(\s*["']button["']\s*,|createElement\(\s*["']button["']\s*\)/gi;

const cssColors = `
  aliceblue antiquewhite aqua aquamarine azure beige bisque black blanchedalmond blue blueviolet brown burlywood
  cadetblue chartreuse chocolate coral cornflowerblue cornsilk crimson cyan darkblue darkcyan darkgoldenrod
  darkgray darkgreen darkgrey darkkhaki darkmagenta darkolivegreen darkorange darkorchid darkred darksalmon
  darkseagreen darkslateblue darkslategray darkslategrey darkturquoise darkviolet deeppink deepskyblue dimgray
  dimgrey dodgerblue firebrick floralwhite forestgreen fuchsia gainsboro ghostwhite gold goldenrod gray green
  greenyellow grey honeydew hotpink indianred indigo ivory khaki lavender lavenderblush lawngreen lemonchiffon
  lightblue lightcoral lightcyan lightgoldenrodyellow lightgray lightgreen lightgrey lightpink lightsalmon
  lightseagreen lightskyblue lightslategray lightslategrey lightsteelblue lightyellow lime limegreen linen
  magenta maroon mediumaquamarine mediumblue mediumorchid mediumpurple mediumseagreen mediumslateblue
  mediumspringgreen mediumturquoise mediumvioletred midnightblue mintcream mistyrose moccasin navajowhite navy
  oldlace olive olivedrab orange orangered orchid palegoldenrod palegreen paleturquoise palevioletred papayawhip
  peachpuff peru pink plum powderblue purple rebeccapurple red rosybrown royalblue saddlebrown salmon sandybrown
  seagreen seashell sienna silver skyblue slateblue slategray slategrey snow springgreen steelblue tan teal
  thistle tomato turquoise violet wheat white whitesmoke yellow yellowgreen
`.trim().split(/\s+/);
const namedColor = new RegExp(`(?<![\\w-])(?:${cssColors.join("|")})(?![\\w-(])`, "i");

test("CON-66 console CSS gets pixel lengths and colors from tokens", () => {
  for (const file of files.filter(file => file.endsWith(".css"))) {
    let css = read(file).replace(/\/\*[\s\S]*?\*\//g, "");
    if (file === "console-tokens.css") css = css.replace(/--[\w-]+:[^;{}]+;/g, "");
    // Inspect declaration values, so ID selectors and SVG assets are independent.
    const values = [...css.matchAll(/[\w-]+\s*:\s*([^;{}]+)(?=[;}])/g)].map(match => match[1]).join("\n");
    assert.doesNotMatch(css, /(?:\d|\.)px\b/i, file);
    assert.doesNotMatch(values.replace(/"[^"]*"|'[^']*'/g, ""), namedColor, file);
    assert.doesNotMatch(values, /#[\da-f]{3,8}\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color)\(/i, file);
  }
  assert.match(read("app.css"), /@import url\("console-tokens\.css"\)/);
  assert.match(read("app.css"), /@import url\("controls\.css"\)/);
});

test("CON-66 console actions use the shared Button", () => {
  for (const file of files.filter(file => /\.(?:js|html)$/.test(file))) {
    const source = read(file);
    if (file === "ui.js") {
      assert.equal([...source.matchAll(definesButton)].length, 1, "only the shared factory creates button elements");
      assert.match(source, /function button\(/);
      assert.match(source, /class: "button"/);
    } else {
      assert.equal([...source.matchAll(definesButton)].length, 0, file);
    }
    for (const [markup] of source.matchAll(/<button\b[^>]*>/g)) {
      const classes = /\bclass="([^"]*)"/.exec(markup)?.[1]?.split(/\s+/);
      assert.ok(classes?.includes("button"), `${file}: ${markup}`);
    }
  }
});

test("CON-75 the account menu drops its empty parts, so no \"null\" shows under the session's menu", () => {
  const menu = /function accountMenu\([\s\S]*?\n\}/.exec(read("chat.js"))?.[0] ?? "";
  assert.match(menu, /\]\.filter\(Boolean\);/);
});
