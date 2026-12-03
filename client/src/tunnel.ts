// CLI-40: the picture of the not-found page (owner, 2026-12-03): a tunnel of Dalan arches with a light and ۴۰۴ at its end.
// Drawn in the page on a 240 by 220 grid (rule 7). Server pages (SitePages.cs) draw the same shapes.
const ns = "http://www.w3.org/2000/svg";

function node(name: string, attributes: Record<string, string>, text?: string): SVGElement {
  const element = document.createElementNS(ns, name);
  for (const [key, value] of Object.entries(attributes)) element.setAttribute(key, value);
  if (text) element.textContent = text;
  return element;
}

function stop(offset: string, color: string, opacity?: string): SVGElement {
  return node("stop", opacity ? { offset, "stop-color": color, "stop-opacity": opacity } : { offset, "stop-color": color });
}

/** `code`: 404 in the digits of the page language (CLI-40). */
export function tunnel(code: string): SVGSVGElement {
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 240 220");
  svg.setAttribute("aria-hidden", "true");
  svg.classList.add("tunnel");
  const light = node("radialGradient", { id: "tunnel-light", cx: "50%", cy: "60%", r: "70%" });
  light.append(stop("0", "#e9fff6"), stop(".55", "#7fe0bb"), stop("1", "#0b7a61"));
  const glow = node("radialGradient", { id: "tunnel-glow" });
  glow.append(stop("0", "#5fd3a8", ".4"), stop("1", "#5fd3a8", "0"));
  svg.append(
    node("defs", {}),
    node("ellipse", { cx: "120", cy: "118.8", rx: "75", ry: "65", fill: "url(#tunnel-glow)" }),
    node("path", { d: "M40 200L103.8 139.2M200 200L136.2 139.2", stroke: "currentColor", "stroke-width": "1.2", opacity: ".2" }));
  svg.firstElementChild!.append(light, glow);
  // Six arches, each one smaller, thinner and fainter than the one before.
  for (let i = 0; i < 6; i++) {
    const scale = 1 - i * 0.13;
    const half = 80 * scale;
    const floor = 120 + 80 * scale;
    const top = 120 - 90 * scale;
    svg.append(node("path", {
      d: `M${120 - half} ${floor}V${top + half}a${half} ${half} 0 0 1 ${2 * half} 0V${floor}`,
      fill: "none", stroke: "currentColor", "stroke-width": String(11 * scale), "stroke-linecap": "round", opacity: String(1 - i * 0.14),
    }));
  }
  svg.append(
    node("path", { d: "M103.8 139.2V114.6a16.2 16.2 0 0 1 32.4 0V139.2z", fill: "url(#tunnel-light)" }),
    node("text", { x: "120", y: "130.6", "text-anchor": "middle", "font-family": "Vazirmatn,Tahoma,sans-serif", "font-weight": "800", "font-size": "13", fill: "#06352a" }, code));
  return svg;
}
