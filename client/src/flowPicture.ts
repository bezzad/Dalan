// CLI-107: the pictures of the two product cards of the home page (owner, 2026-12-25): each tells its own story without
// written points. Drawn in the page (rule 7) on a 320 by 210 grid in the card's colour; the motion is in app.css.
import { gate } from "./logo.ts";

type Attributes = Record<string, string | number>;

function s(tag: string, attributes: Attributes = {}, ...children: Element[]): SVGElement {
  const element = document.createElementNS("http://www.w3.org/2000/svg", tag) as SVGElement;
  for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, String(value));
  element.append(...children);
  return element;
}
const path = (d: string, attributes: Attributes = {}) => s("path", { d, ...attributes });
/** Its children drawn around a point; what moves inside keeps its own CSS transform. */
const at = (x: number, y: number, ...children: Element[]) => s("g", { transform: `translate(${x} ${y})` }, ...children);

/** A dashed line that marches toward its arrow. */
const lane = (transform: string) => s("g", { class: "lane", transform },
  path("M0 0H130", { class: "route" }), path("M123-5 130 0 123 5"));

const person = () => [s("circle", { r: 14, class: "paper" }), s("circle", { cy: -3, r: 4, class: "ink" }), path("M-7 7Q0-3 7 7Z", { class: "ink" })];

/** A small web page: its bar and a landscape. */
const webPage = () => [s("rect", { x: -24, y: -15, width: 48, height: 30, rx: 3, class: "tint" }), path("M-23-6H23M-18-10.5H-17M-12-10.5H-11"),
  s("circle", { cx: 11, cy: 1, r: 3, class: "ink" }), path("M-21 13-9 0 0 9 5 5 14 13Z", { class: "ink" })];

/** The house with its computer; `screen` is what runs on it. */
const home = (y: number, ...screen: Element[]) => s("g", { class: "home", transform: `translate(265 ${y})` },
  path("M-39 44V-19L0-51 39-19V44Z", { class: "tint", stroke: "none" }),
  path("M-44-15-5-48Q0-52 5-48L44-15M-39-18V43H39V-18", { class: "walls" }),
  s("rect", { x: -32, y: -13, width: 64, height: 44, rx: 5, class: "paper" }),
  path("M-5 32-7 41M5 32 7 41M-15 42H15M-43 43H43"),
  at(0, 9, s("g", { class: "wake" }, ...screen)));

/** The Dalan gate, 48 wide around (160, y). */
function dalan(y: number): SVGElement {
  const mark = gate();
  for (const [name, value] of Object.entries({ x: 136, y: y - 24, width: 48, height: 48 })) mark.setAttribute(name, String(value));
  return mark;
}

const picture = (label: string, ...children: Element[]) => s("svg", { class: "flow-picture", viewBox: "0 0 320 210", role: "img", "aria-label": label }, ...children);

/** A phone sends a message through Dalan to the bot at home, and its reply comes back. */
export function botPicture(label: string): SVGElement {
  return picture(label, s("g", { class: "scene" },
    s("ellipse", { cx: 160, cy: 105, rx: 141, ry: 78, class: "tint", opacity: .48, stroke: "none" }),
    lane("translate(85 87)"), lane("translate(218 123) rotate(180)"),
    s("g", { class: "users", transform: "translate(52 105)" },
      s("rect", { x: -28, y: -51, width: 56, height: 102, rx: 12, class: "paper" }), path("M-7-44H7M-6 44H6"),
      at(0, -20, ...person()),
      path("M-16 5H8Q12 5 12 9V16H-11L-16 20Z", { class: "tint" }),
      path("M16 21H-3Q-7 21-7 25V32H11L16 36Z", { class: "ink wake receiver" })),
    home(96,
      s("rect", { x: -17, y: -9, width: 34, height: 22, rx: 8, class: "tint" }),
      path("M0-9V-14M-18 0V5M18 0V5M-7-1V3M7-1V3M-3 7Q0 9 3 7"), s("circle", { cy: -15, r: 2, class: "ink" })),
    at(114, 87, s("g", { class: "request" },
      path("M-14 14V-4Q-14-10-8-10H8Q14-10 14-4V4Q14 10 8 10H-7Z", { class: "paper" }), path("M-7-2H7M-7 3H1"))),
    at(206, 123, s("g", { class: "reply" },
      path("M14 14V-4Q14-10 8-10H-8Q-14-10-14-4V4Q-14 10-8 10H7Z", { class: "ink" }), path("M-6-2H6M-1 3H6", { class: "on-ink" }))),
    s("circle", { cx: 160, cy: 105, r: 30, class: "tint", stroke: "none" }), s("circle", { cx: 160, cy: 105, r: 24, class: "tile" }), dalan(105)));
}

/** People around the globe open one fixed address; the lock around the gate keeps the way to the site at home safe. */
export function sitePicture(label: string): { element: SVGElement; address: (host: string) => void } {
  const pill = s("rect", { y: 18, height: 34, rx: 17, class: "tint", stroke: "none" });
  const text = s("text", { x: 160, y: 41, "text-anchor": "middle" });
  // The name now, its domain when the settings come: the pill already has the room, so nothing moves.
  const address = (host: string) => {
    const width = Math.min(316, Math.max(200, host.length * 11 + 24));
    pill.setAttribute("x", String(160 - width / 2));
    pill.setAttribute("width", String(width));
    text.textContent = host;
  };
  address("mysite");
  const element = picture(label, pill, text, s("g", { class: "scene" },
    path("M160 53V80", { class: "walls" }),
    lane("translate(90 119)"), lane("translate(230 141) rotate(180)"),
    s("g", { class: "users", transform: "translate(54 130)" },
      s("circle", { r: 39, class: "tint" }), path("M-39 0H39M-33-20H33M-33 20H33", { class: "faint" }), s("ellipse", { rx: 19, ry: 39, class: "faint" }),
      at(-26, -31, ...person()), at(21, -34, ...person()), at(-19, 35, ...person()),
      s("g", { class: "wake receiver" }, ...webPage())),
    home(121, ...webPage()),
    at(114, 119, s("circle", { r: 5, class: "ink request" })),
    at(206, 141, s("g", { class: "reply" }, s("g", { transform: "scale(.47)" }, ...webPage()))),
    path("M145 113V101a15 15 0 0 1 30 0V113", { "stroke-width": 5 }),
    s("rect", { x: 133, y: 110, width: 54, height: 45, rx: 11, class: "tile" }), dalan(132.5)));
  return { element, address };
}
