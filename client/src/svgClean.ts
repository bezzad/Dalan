// SEC-20, SEC-21, CLI-232, CLI-233: a bot's SVG text is read apart from the page and written again with nothing that runs,
// loads or freezes. The result is only ever the picture of an `img` (svgIcons.ts), which is the second wall.

/** The text on both sides of the root's `color`; `still` is the same drawing with no movement (CLI-236). */
export interface CleanSvg {
  moving: [string, string];
  still: [string, string];
}

const svgNs = "http://www.w3.org/2000/svg";
const xlinkNs = "http://www.w3.org/1999/xlink";
const xmlNs = "http://www.w3.org/XML/1998/namespace";
/** SEC-21: a real icon of 64 KB is far below this. */
const maxDrawn = 10_000;
/** SEC-21: rules times elements that the browser must compare. */
const maxMatches = 2_000_000;
/** SEC-21: elements and links inside one another. */
const maxDepth = 500;

const timed = ["animate", "animateTransform", "animateMotion", "set"];
const allowed = new Set([...timed, "mpath", "svg", "g", "defs", "symbol", "use", "switch", "a", "path", "rect", "circle", "ellipse", "line", "polyline",
  "polygon", "text", "tspan", "textPath", "image", "marker", "pattern", "mask", "clipPath", "linearGradient", "radialGradient", "stop", "dalan-style", "filter",
  "feBlend", "feColorMatrix", "feComponentTransfer", "feComposite", "feConvolveMatrix", "feDiffuseLighting", "feDisplacementMap", "feDistantLight",
  "feDropShadow", "feFlood", "feFuncA", "feFuncB", "feFuncG", "feFuncR", "feGaussianBlur", "feImage", "feMerge", "feMergeNode", "feMorphology",
  "feOffset", "fePointLight", "feSpecularLighting", "feSpotLight", "feTile", "feTurbulence"]);
const colours = ["fill", "stroke", "stop-color", "flood-color", "lighting-color", "color"];
const noColour = /^(?:none|transparent|currentcolor|inherit)?$/i;
const picture = /^data:image\/(?:png|jpeg|gif|webp)[;,]/i;
const localUrl = /url\(\s*(["']?)#([^"'()\s]+)\1\s*\)/gi;
const anyAddress = /(?:url|src|image|image-set|cross-fade|element)\s*\(/i;

/** The place after the `>` of the tag that starts here; quoted text is skipped. */
function tagEnd(text: string, start: number): number {
  let quote = "";
  for (let i = start; i < text.length; i++) {
    const char = text[i]!;
    if (quote) {
      if (char === quote) quote = "";
    } else if (char === '"' || char === "'") quote = char;
    else if (char === ">") return i + 1;
  }
  throw new Error("a tag is not closed");
}

// WebKit checks style attributes and changes to style elements against the
// page CSP even in detached SVGs. Keep both inert until after serialization.
const styleName = "data-dalan-svg-style";
function renameStyle(text: string, reading: boolean): string {
  const name = reading ? /"[^"]*"|'[^']*'|\sstyle(?=\s*=)/g : /"[^"]*"|'[^']*'|\sdata-dalan-svg-style(?==)/g;
  const tag = reading ? /^(<\/?(?:[\w.-]+:)?)style(?=[\s/>])/ : /^(<\/?(?:[\w.-]+:)?)dalan-style(?=[\s/>])/;
  const parts: string[] = [];
  let at = 0;
  while (at < text.length) {
    const start = text.indexOf("<", at);
    if (start < 0) break;
    parts.push(text.slice(at, start));
    const close = text.startsWith("<!--", start) ? "-->" : text.startsWith("<![CDATA[", start) ? "]]>" :
      text.startsWith("<?", start) ? "?>" : "";
    if (close) {
      const end = text.indexOf(close, start + 2);
      if (end < 0) throw new Error("unfinished XML");
      at = end + close.length;
      parts.push(text.slice(start, at));
    } else {
      if (reading && text.startsWith("<!", start)) throw new Error("an XML declaration is inside the SVG");
      at = tagEnd(text, start);
      const markup = text.slice(start, at).replace(tag, reading ? "$1dalan-style" : "$1style");
      parts.push(markup.replace(name, part =>
        part.startsWith('"') || part.startsWith("'") ? part : " " + (reading ? styleName : "style")));
    }
  }
  return parts.join("") + text.slice(at);
}

/** Design 6.2, steps 1 and 2: the text from the root tag on, with the two namespaces when they are missing. */
function rootText(text: string): string {
  const after = (end: string, from: number) => {
    const place = text.indexOf(end, from);
    if (place < 0) throw new Error("the text before <svg> is not closed");
    return place + end.length;
  };
  let at = 0;
  for (;;) {
    while (at < text.length && /[\s\uFEFF]/.test(text[at]!)) at++;
    if (text.startsWith("<?", at)) at = after("?>", at);
    else if (text.startsWith("<!--", at)) at = after("-->", at);
    else if (/^<!doctype$/i.test(text.slice(at, at + 9))) {
      const end = tagEnd(text, at);
      // Before any parser sees it: entities are the only use of an internal DTD.
      if (text.slice(at, end).includes("[")) throw new Error("it has an internal DTD");
      at = end;
    } else break;
  }
  const body = text.slice(at);
  const name = /^<([\w-]+:)?svg(?=[\s/>])/.exec(body);
  if (!name) throw new Error("the first tag is not <svg>");
  const tag = body.slice(0, tagEnd(body, 0)).replace(/"[^"]*"|'[^']*'/g, '""');
  const missing = (!name[1] && !/\sxmlns\s*=/.test(tag) ? ` xmlns="${svgNs}"` : "") +
    (!/\sxmlns:xlink\s*=/.test(tag) && /\sxlink:/.test(body) ? ` xmlns:xlink="${xlinkNs}"` : "");
  return renameStyle(name[0] + missing + body.slice(name[0].length), true);
}

/** The CSS value with each local link in one form, or null when it names any other address. */
function localValue(value: string): string | null {
  // Some browsers give a local link with the page's own address before the "#".
  const page = document.baseURI.replace(/#.*/, "");
  if (!value.includes("(")) return value;
  const local = value.replaceAll(page + "#", "#").replace(localUrl, 'url("#$2")');
  return anyAddress.test(local.replace(localUrl, "")) ? null : local;
}

/** The declarations the browser itself read, so no escape can hide an address. */
function declarations(style: CSSStyleDeclaration, links: boolean): string {
  let text = "";
  for (const name of style) {
    const value = style.getPropertyValue(name);
    const local = localValue(value);
    if (!value || local === null) continue;
    // A custom property keeps its text as written, and its link would be used where nothing counts it.
    if ((name.startsWith("--") && /\\/.test(value)) || ((name.startsWith("--") || !links) && /url\(/i.test(local))) continue;
    text += `${name}:${local}${style.getPropertyPriority(name) ? "!important" : ""};`;
  }
  return text;
}

function readStyle(text: string): CSSRuleList {
  const sheet = new CSSStyleSheet();
  sheet.replaceSync(text);
  return sheet.cssRules;
}

type Rule = { selector: string; style: string };

/** Step 4: only style rules, `@media` and `@keyframes` stay. Each kept style rule is also given to `seen`, and the keyframes to `frames`. */
function cleanRules(rules: CSSRuleList, seen: Rule[], frames: string[]): string {
  let text = "";
  for (const rule of rules) {
    if (rule instanceof CSSStyleRule) {
      // `:has` may look at every element for every element.
      if (/:has\(/i.test(rule.selectorText)) continue;
      const style = declarations(rule.style, true);
      seen.push({ selector: rule.selectorText, style });
      text += `${rule.selectorText}{${style}}`;
    } else if (rule instanceof CSSMediaRule) {
      text += `@media ${rule.media.mediaText}{${cleanRules(rule.cssRules, seen, frames)}}`;
    } else if (rule instanceof CSSKeyframesRule) {
      const steps = [...rule.cssRules].map(step => `${(step as CSSKeyframeRule).keyText}{${declarations((step as CSSKeyframeRule).style, false)}}`);
      frames.push(`@keyframes ${CSS.escape(rule.name)}{${steps.join("")}}`);
    }
  }
  return text;
}

/** Step 3: what may run or load leaves, and what only an editor reads. */
function cleanTree(root: Element): void {
  const other = root.ownerDocument.createTreeWalker(root, NodeFilter.SHOW_COMMENT | NodeFilter.SHOW_PROCESSING_INSTRUCTION);
  const gone: ChildNode[] = [];
  while (other.nextNode()) gone.push(other.currentNode as ChildNode);
  for (const node of gone) node.remove();

  for (const element of [root, ...root.querySelectorAll("*")]) {
    const moves = timed.includes(element.localName);
    const target = element.getAttribute("attributeName")?.trim() ?? "";
    if (element.namespaceURI !== svgNs || !allowed.has(element.localName) || (moves && /(?:^|:)(?:href$|on|base$|class$|id$|style$)/i.test(target))) {
      element.remove();
      continue;
    }
    for (const attribute of [...element.attributes]) {
      const { name, localName, namespaceURI, value } = attribute;
      let kept: string | null = value;
      if (name === "xmlns" || name.startsWith("xmlns:")) {
        // The writer adds the ones that are used.
        if (value !== svgNs && value !== xlinkNs) kept = null;
      } else if (localName === "href" && (!namespaceURI || namespaceURI === xlinkNs)) {
        // The browser reads an address without its line breaks.
        const address = value.replace(/[\t\r\n]/g, "").trim();
        if (["image", "feImage"].includes(element.localName)) kept = picture.test(address) ? address : null;
        else kept = address.startsWith("#") && element.localName !== "a" ? address : null;
      } else if (namespaceURI) {
        if (namespaceURI !== xmlNs || localName === "base") kept = null;
      } else if (/^on/i.test(name)) kept = null;
      else if (name === styleName) {
        const rule = readStyle(`a{${value}}`)[0];
        kept = rule instanceof CSSStyleRule ? declarations(rule.style, true) : null;
      } else if (!["id", "class"].includes(name) && !name.startsWith("data-")) {
        // An escape in an attribute has no honest use, and may hide an address.
        kept = value.includes("\\") ? null : /\(/.test(value) ? localValue(value) : value;
        if (moves && kept && /url\(/i.test(kept)) kept = null;
      }
      if (kept === null) element.removeAttributeNode(attribute);
      else if (kept !== value) attribute.value = kept;
    }
    if (["image", "feImage", "use"].includes(element.localName) && !element.hasAttribute("href") && !element.hasAttributeNS(xlinkNs, "href"))
      element.remove();
  }
}

const matching = (root: Element, selector: string): Element[] =>
  [...root.matches(selector) ? [root] : [], ...root.querySelectorAll(selector)];

const shapes = new Set(["path", "rect", "circle", "ellipse", "line", "polyline", "polygon", "text", "tspan", "textPath"]);
const paints = new Set(["linearGradient", "radialGradient", "pattern", "marker"]);

/** Step 5: how many elements the browser would draw. It throws on a circle. */
function countDrawn(root: Element, rules: Rule[]): number {
  const all = [root, ...root.querySelectorAll("*")];
  const ids = new Map<string, Element>();
  for (const element of all) if (element.id && !ids.has(element.id)) ids.set(element.id, element);
  const find = (id: string) => ids.get(id) ?? (id.includes("%") ? ids.get(decodeURIComponent(id)) : undefined);

  const links = new Map<Element, Element[]>();
  let references = 0;
  const link = (element: Element, text: string) => {
    for (const match of text.matchAll(localUrl)) {
      if (++references > maxDrawn) throw new Error("it has too many local links");
      const target = find(match[2]!), list = links.get(element);
      if (target && list) list.push(target);
      else if (target) links.set(element, [target]);
    }
  };
  for (const element of all) for (const { value } of element.attributes) if (value.includes("url(")) link(element, value);
  // The root gets attributes after this count, so a rule about attributes may be for every element.
  for (const { selector, style } of rules) {
    if (style.includes("url(")) for (const element of matching(root, selector.includes("[") ? "*" : selector)) link(element, style);
  }

  // A shape takes over the fill, stroke and markers of its groups. `all` has the parents first.
  const inherited = new Map<Element, Set<Element>>();
  for (const element of all) {
    const above = inherited.get(element.parentElement!), own = (links.get(element) ?? []).filter(target => paints.has(target.localName));
    const both = own.length ? new Set([...above ?? [], ...own]) : above;
    if (!both) continue;
    if (both.size > 50) throw new Error("it has too many fills inside one another");
    inherited.set(element, both);
  }

  const points = (element: Element) => 2 + ((element.getAttribute("d") ?? element.getAttribute("points") ?? "").match(/\d+/g)?.length ?? 0);
  let allPoints = 0;
  for (const element of all) allPoints += points(element);

  const known = new Map<Element, number>(), open = new Set<Element>();
  function drawn(element: Element): number {
    const saved = known.get(element);
    if (saved !== undefined) return saved;
    if (open.has(element)) throw new Error("its links go in a circle");
    if (open.size >= maxDepth) throw new Error("its parts are too deep inside one another");
    open.add(element);
    let total = 1;
    for (const child of element.children) total += drawn(child);
    const href = element.getAttribute("href") ?? element.getAttributeNS(xlinkNs, "href");
    // The link of a movement says what moves. It draws nothing.
    const copy = href?.startsWith("#") && ![...timed, "mpath"].includes(element.localName) ? find(href.slice(1)) : undefined;
    if (copy) total += drawn(copy);
    if (shapes.has(element.localName) || element.localName === "use") {
      // A marker is drawn at each point of a line. A copy may hold any line of the file, and each of its shapes takes the fill.
      const lines = copy ? allPoints : points(element);
      let paint = 0;
      for (const target of inherited.get(element) ?? []) paint += drawn(target) * (target.localName === "marker" ? lines : 1);
      total += copy ? total * paint : paint;
    }
    for (const target of links.get(element) ?? []) if (!paints.has(target.localName)) total += drawn(target);
    open.delete(element);
    known.set(element, total);
    return total;
  }
  return drawn(root);
}

/** Step 6: a size in plain numbers or in one unit, as the numbers of a viewBox. */
function addViewBox(root: Element): void {
  if (root.hasAttribute("viewBox")) {
    // When the file supplies only an aspect ratio, WebKit can round the short
    // edge down in object-fit and then fit the viewBox a second time. Give the
    // SVG a square viewport so its own xMidYMid meet does the fitting once.
    if (!root.hasAttribute("width") && !root.hasAttribute("height") && !root.hasAttribute("preserveAspectRatio")) {
      const { width, height } = (root as SVGSVGElement).viewBox.baseVal;
      if (width > 0 && height > 0 && width !== height) {
        const side = String(Math.max(width, height));
        root.setAttribute("width", side);
        root.setAttribute("height", side);
      }
    }
    return;
  }
  const pixels: Record<string, number> = { "": 1, px: 1, pt: 4 / 3, pc: 16, in: 96, cm: 96 / 2.54, mm: 9.6 / 2.54, em: 16, rem: 16 };
  const size = (name: string) => /^\s*(\d*\.?\d+(?:e[+-]?\d+)?)\s*([a-z]*)\s*$/i.exec(root.getAttribute(name) ?? "");
  const width = size("width"), height = size("height");
  const unit = width?.[2]!.toLowerCase();
  if (!width || !height || unit !== height[2]!.toLowerCase() || !Object.hasOwn(pixels, unit!) || !(Number(width[1]) > 0 && Number(height[1]) > 0)) return;
  root.setAttribute("viewBox", `0 0 ${Number(width[1]) * pixels[unit!]!} ${Number(height[1]) * pixels[unit!]!}`);
}

/** Step 7: a drawing that names no colour takes the text's colour where the browser would fill black. */
function addColour(root: Element, rules: Rule[]): void {
  const all = [root, ...root.querySelectorAll("*")];
  if (rules.length * all.length > maxMatches) throw new Error("it has too many style rules");
  const outside = all.filter(element => !element.closest("mask, clipPath"));
  const named = (value: string) => !noColour.test(value.replace(localUrl, "").replace(/!important/i, "").trim());
  const namedIn = (style: string) => style.split(";").some(part => {
    const [name, value] = [part.slice(0, part.indexOf(":")), part.slice(part.indexOf(":") + 1)];
    return colours.includes(name) && named(value);
  });
  const coloured = outside.some(element => ["image", "feImage"].includes(element.localName) || namedIn(element.getAttribute(styleName) ?? "") ||
      colours.some(name => named(element.getAttribute(name) ?? ""))) ||
    rules.some(({ selector, style }) => namedIn(style) && matching(root, selector).some(element => !element.closest("mask, clipPath")));
  if (coloured || root.hasAttribute("fill")) return;
  for (const mask of all) {
    // It would take over the root's new colour and cut other parts.
    if (mask.localName === "mask" && !mask.closest('[fill], [data-dalan-svg-style*="fill:"]')) mask.setAttribute("fill", "#000");
  }
  root.setAttribute("fill", "currentColor");
}

/** Cleans one SVG. It throws an Error with the reason, in English, when the SVG is broken or not safe (CLI-234). */
export function cleanSvg(text: string): CleanSvg {
  const parsed = new DOMParser().parseFromString(rootText(text), "image/svg+xml");
  const root = parsed.documentElement;
  if (parsed.querySelector("parsererror")) throw new Error("it is not well-formed XML");
  if (root.namespaceURI !== svgNs || root.localName !== "svg") throw new Error("the first tag is not an SVG");
  if (root.getElementsByTagName("*").length > maxDrawn) throw new Error("it has too many elements");

  cleanTree(root);
  if (!root.querySelector("path,rect,circle,ellipse,line,polyline,polygon,text,image,use"))
    throw new Error("it has no drawing");
  const rules: Rule[] = [], frames: string[] = [];
  const styles = [...root.querySelectorAll("dalan-style")];
  for (const style of styles) style.textContent = cleanRules(readStyle(style.textContent ?? ""), rules, frames);
  addViewBox(root);
  addColour(root, rules);
  if (noColour.test(root.getAttribute("color")?.trim() ?? "")) root.removeAttribute("color");

  // Step 8: one place on the root for the button's colour. A root with its own colour keeps it.
  const write = (): [string, string] => {
    if (countDrawn(root, rules) > maxDrawn) throw new Error("it would draw too many elements");
    const out = renameStyle(new XMLSerializer().serializeToString(root), false);
    const at = /^<[^\s/>]+/.exec(out)![0].length;
    return root.hasAttribute("color") ? [out, ""] : [out.slice(0, at), out.slice(at)];
  };
  const movers = root.querySelectorAll(timed.join());
  if (!movers.length && !frames.length && !styles.length && !root.querySelector("[data-dalan-svg-style]") && !root.hasAttribute(styleName)) {
    const only = write();
    return { moving: only, still: only };
  }
  const own = styles[0]?.textContent ?? "";
  if (frames.length) styles[0]!.textContent = own + frames.join("");
  const moving = write();
  // CLI-236: with no keyframes nothing moves by CSS, whatever the other rules say.
  for (const mover of movers) mover.remove();
  if (frames.length) styles[0]!.textContent = own;
  const stop = parsed.createElementNS(svgNs, "dalan-style");
  stop.textContent = "*{animation:none!important;transition:none!important}";
  root.appendChild(stop);
  return { moving, still: write() };
}
