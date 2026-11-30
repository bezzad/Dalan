// CLI-50: the icon editor. After a picture is picked it opens over the page: the picture under a round frame, moved with one
// finger or the mouse, zoomed with the slider, the − and + buttons, two fingers or the mouse wheel. Zooming out leaves a
// transparent edge. "Set icon" gives the 512 by 512 icon as the frame shows it.
import { clampCrop, leastZoom, mostZoom, panBy, shownSize, startCrop, zoomAt, type Crop, type Size } from "./crop.ts";
import { h } from "./dom.ts";
import type { TextKey } from "./i18n.ts";
import { croppedIcon, glyph } from "./icon.ts";
import { layer } from "./viewer.ts";

type T = (key: TextKey) => string;

/** The longest side of the picture drawn in the editor; the icon itself is drawn from the full picture. */
const shownSide = 1600;

/**
 * Loads a picked file as a picture, and a canvas that shows it. No `blob:` address: the page's CSP (SEC-04) allows images
 * only from its own origin. Null when it is not a picture the browser can read.
 */
async function load(file: Blob): Promise<{ bitmap: ImageBitmap; canvas: HTMLCanvasElement } | null> {
  let bitmap: ImageBitmap;
  try {
    bitmap = await createImageBitmap(file);
  } catch {
    return null;
  }
  if (bitmap.width === 0 || bitmap.height === 0) return null;
  const scale = Math.min(1, shownSide / Math.max(bitmap.width, bitmap.height));
  const canvas = h("canvas", { width: String(Math.max(1, Math.round(bitmap.width * scale))), height: String(Math.max(1, Math.round(bitmap.height * scale))) });
  canvas.getContext("2d")!.drawImage(bitmap, 0, 0, canvas.width, canvas.height);
  return { bitmap, canvas };
}

/**
 * CLI-50: opens the editor for a picked file. Resolves with the icon (at most `maxKb`), null when the user cancels, or "bad"
 * when the file is not a picture or no encoding fits.
 */
export async function editIcon(t: T, file: Blob, maxKb: number): Promise<Blob | null | "bad"> {
  const loaded = await load(file);
  if (!loaded) return "bad";
  const { bitmap, canvas: picture } = loaded;
  const size: Size = { width: bitmap.width, height: bitmap.height };
  let crop = startCrop(size);

  return new Promise(resolve => {
    let result: Blob | null | "bad" = null;
    const view = layer("crop", t("iconEdit"), () => {
      window.removeEventListener("resize", draw);
      bitmap.close();
      resolve(result);
    });

    const stage = h("div", { class: "crop-stage" }, picture, h("div", { class: "crop-ring", "aria-hidden": "true" }));
    const slider = h("input", {
      type: "range", "aria-label": t("zoom"), min: String(Math.log(leastZoom(size))), max: String(Math.log(mostZoom)), step: "any",
    });
    const save = h("button", { type: "button", class: "primary" }, t("iconSet"));
    const step = (factor: number) => () => { crop = zoomAt(crop, size, crop.zoom * factor); draw(); };
    view.element.append(h("div", { class: "crop-box" },
      h("h2", {}, t("iconEdit")),
      stage,
      h("div", { class: "crop-zoom" },
        h("button", { type: "button", class: "tool", "aria-label": t("zoomOut"), title: t("zoomOut"), onclick: step(1 / 1.25) }, glyph("minus")),
        slider,
        h("button", { type: "button", class: "tool", "aria-label": t("zoomIn"), title: t("zoomIn"), onclick: step(1.25) }, glyph("plus"))),
      h("p", { class: "note" }, t("iconEditNote")),
      h("div", { class: "crop-actions" }, h("button", { type: "button", onclick: view.close }, t("cancel")), save)));

    /** The frame's side in CSS pixels. */
    const side = () => stage.clientWidth || 1;
    function draw(): void {
      const shown = shownSize(size, crop.zoom);
      const px = side();
      picture.style.width = `${shown.width * px}px`;
      picture.style.height = `${shown.height * px}px`;
      picture.style.transform = `translate(${crop.x * px}px, ${crop.y * px}px)`;
      slider.value = String(Math.log(crop.zoom));
    }
    window.addEventListener("resize", draw);
    slider.addEventListener("input", () => { crop = zoomAt(crop, size, Math.exp(Number(slider.value))); draw(); });

    // A point of the frame in frame units; physical left and top, so a right-to-left page moves the same way.
    const at = (x: number, y: number) => {
      const rect = stage.getBoundingClientRect();
      return { x: (x - rect.left) / rect.width, y: (y - rect.top) / rect.height };
    };
    const pointers = new Map<number, { x: number; y: number }>();
    let pinchStart: { crop: Crop; distance: number } | null = null;
    const two = () => [...pointers.values()] as [{ x: number; y: number }, { x: number; y: number }];
    const distance = () => { const [a, b] = two(); return Math.hypot(a.x - b.x, a.y - b.y); };
    const middle = () => { const [a, b] = two(); return { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 }; };
    stage.addEventListener("pointerdown", event => {
      stage.setPointerCapture(event.pointerId);
      pointers.set(event.pointerId, at(event.clientX, event.clientY));
      if (pointers.size === 2) pinchStart = { crop, distance: distance() };
    });
    stage.addEventListener("pointermove", event => {
      const last = pointers.get(event.pointerId);
      if (!last) return;
      const point = at(event.clientX, event.clientY);
      pointers.set(event.pointerId, point);
      if (pinchStart && pointers.size === 2) {
        crop = zoomAt(pinchStart.crop, size, pinchStart.crop.zoom * distance() / Math.max(0.001, pinchStart.distance), middle());
      } else if (pointers.size === 1) crop = panBy(crop, size, point.x - last.x, point.y - last.y);
      else return;
      draw();
    });
    const up = (event: PointerEvent) => {
      pointers.delete(event.pointerId);
      if (pointers.size < 2) pinchStart = null;
    };
    stage.addEventListener("pointerup", up);
    stage.addEventListener("pointercancel", up);
    stage.addEventListener("wheel", event => {
      event.preventDefault();
      crop = zoomAt(crop, size, crop.zoom * Math.exp(-event.deltaY * 0.002), at(event.clientX, event.clientY));
      draw();
    }, { passive: false });

    save.addEventListener("click", async () => {
      save.disabled = true;
      result = await croppedIcon(bitmap, size, clampCrop(crop, size), maxKb) ?? "bad";
      view.close();
    });
    draw();
    slider.focus();
  });
}
