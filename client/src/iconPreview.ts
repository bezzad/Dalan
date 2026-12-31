// CLI-227, CLI-228: side-by-side samples, independent of the page's theme.
import { h } from "./dom.ts";
import { glyph } from "./icon.ts";

export type IconDrawing = (tint: boolean) => Element;

export function iconSamples(draw: IconDrawing, tint: boolean): HTMLElement {
  return h("span", { class: "icon-samples", "aria-hidden": "true" },
    ...["light", "dark"].map(theme => h("span", { class: "icon-sample", "data-theme": theme }, draw(tint))));
}

/** Only server PNG paths or a local gallery asset, never a picked file. */
export function savedDrawing(url: string): IconDrawing {
  return tint => {
    if (!/^\/button-icons\/\d+\/[a-zA-Z0-9_-]{22}\.png$/.test(url) && url !== "/icons/icon-192.png") return glyph("grid");
    const image = h("img", { alt: "", loading: "lazy" });
    image.onerror = () => image.replaceWith(glyph("grid"));
    if (tint) image.onload = () => {
      const mask = h("span", { class: "icon-mask" });
      mask.style.maskImage = `url("${url}")`;
      image.replaceWith(mask);
    };
    image.src = url;
    return image;
  };
}

const ns = "http://www.w3.org/2000/svg";
const shapes = new Set(["g", "path", "circle", "ellipse", "rect", "line", "polygon", "polyline"]);
const geometry = new Set(["x", "y", "x1", "y1", "x2", "y2", "cx", "cy", "r", "rx", "ry", "width", "height",
  "d", "points", "transform", "opacity", "fill-rule", "fill-opacity", "stroke-width", "stroke-opacity",
  "stroke-linecap", "stroke-linejoin", "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset"]);

/** Only build fresh geometry. No imported nodes, links, CSS, IDs, handlers or resource references.
 * More complex artwork stays with the server converter. It is never inserted for a local preview. */
function svgDrawing(xml: string): IconDrawing | null {
  if (/<!ENTITY|<\?xml-stylesheet/i.test(xml)) throw new Error();
  const root = new DOMParser().parseFromString(xml, "image/svg+xml").documentElement;
  if (root.namespaceURI !== ns || root.localName !== "svg") throw new Error();
  const box = root.getAttribute("viewBox") ?? `0 0 ${parseFloat(root.getAttribute("width") ?? "")} ${parseFloat(root.getAttribute("height") ?? "")}`;
  const values = box.trim().split(/[\s,]+/).map(Number);
  if (values.length !== 4 || !values.every(Number.isFinite) || !(values[2]! > 0 && values[3]! > 0)) throw new Error();

  if (root.querySelector("script, image, foreignObject, text, filter, animate") ||
      [...root.querySelectorAll("*"), root].some(node => node.getAttributeNames().some(key => /^on/i.test(key)))) {
    throw new Error("unsafe_icon");
  }
  // A class alone changes nothing: a <style> makes the drawing not simple below.
  let simple = true;
  function build(source: Element, depth: number): SVGElement {
    if (depth > 32) throw new Error();
    const out = document.createElementNS(ns, depth ? source.localName : "svg");
    for (const { name, value } of source.attributes) {
      if (geometry.has(name) && (depth || (name !== "width" && name !== "height"))) out.setAttribute(name, value);
      if (name === "fill" || name === "stroke" || name === "color") {
        if (/^(?:none|[a-z]+|#[\da-f]{3,8}|rgba?\([\d.,%\s]+\))$/i.test(value)) out.setAttribute(name, value);
        else simple = false;
      }
      if (name === "style" || name === "mask" || name === "clip-path") simple = false;
    }
    for (const child of source.children) {
      if (["title", "desc", "metadata"].includes(child.localName)) continue;
      if (child.namespaceURI !== ns || !shapes.has(child.localName)) simple = false;
      else out.append(build(child, depth + 1));
    }
    return out;
  }
  const clean = build(root, 0);
  if (!simple) return null;
  clean.setAttribute("viewBox", values.join(" "));
  return tint => {
    const svg = clean.cloneNode(true) as SVGElement;
    if (tint) {
      if (!svg.hasAttribute("fill")) svg.setAttribute("fill", "currentColor");
      for (const node of [svg, ...svg.querySelectorAll("[fill], [stroke]")]) {
        for (const key of ["fill", "stroke"]) {
          if (node.hasAttribute(key) && node.getAttribute(key) !== "none") node.setAttribute(key, "currentColor");
        }
      }
      for (const node of [svg, ...svg.querySelectorAll("[color]")]) node.removeAttribute("color");
    } else if (!svg.hasAttribute("color")) svg.setAttribute("color", "#000"); // As the converter draws currentColor.
    return svg;
  };
}

export async function fileDrawing(file: File): Promise<IconDrawing | null> {
  const bytes = new Uint8Array(await file.arrayBuffer());
  if ([137, 80, 78, 71, 13, 10, 26, 10].every((n, i) => bytes[i] === n)) {
    const header = new DataView(bytes.buffer);
    // Bound the local decoder even for a tiny compressed file with enormous dimensions.
    if (header.getUint32(16) > 4096 || header.getUint32(20) > 4096) throw new Error();
    const bitmap = await createImageBitmap(file);
    const original = h("canvas", { width: "96", height: "96" });
    const scale = original.width / Math.max(bitmap.width, bitmap.height);
    const w = bitmap.width * scale, height = bitmap.height * scale;
    original.getContext("2d")!.drawImage(bitmap, (original.width - w) / 2, (original.height - height) / 2, w, height);
    bitmap.close();
    return tint => {
      const canvas = original.cloneNode() as HTMLCanvasElement;
      const ctx = canvas.getContext("2d")!;
      ctx.drawImage(original, 0, 0);
      if (tint) requestAnimationFrame(() => {
        ctx.globalCompositeOperation = "source-in";
        ctx.fillStyle = getComputedStyle(canvas).color;
        ctx.fillRect(0, 0, canvas.width, canvas.height);
      });
      return canvas;
    };
  }
  const encoding = bytes[0] === 255 ? "utf-16le" : bytes[0] === 254 ? "utf-16be" : "utf-8";
  return svgDrawing(new TextDecoder(encoding).decode(bytes));
}
