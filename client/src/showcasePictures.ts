// CLI-214: the pictures in the admin's showcase forms: one for both languages, or one for each. The browser draws a picked
// file again (CLI-211), so only pixels are sent. Nothing changes on the server before the form is saved.
import { choose } from "./ask.ts";
import type { PictureSlot, PicturesChange, ShowcaseListedBot, ShowcaseItem } from "./api.ts";
import { smallButton } from "./buttons.ts";
import { h } from "./dom.ts";
import type { TextKey } from "./i18n.ts";
import { firstThatFits, iconSide } from "./icon.ts";
import { choiceCard } from "./oauthCard.ts";
import { toast } from "./toast.ts";

type Size = { width: number; height: number };

/** CLI-211: the size of a card's picture on the public page. */
export const cardPicture: Size = { width: 1088, height: 600 };

/** CLI-214: a bot's picture, shown round like its icon. */
export const botPicture: Size = { width: iconSide, height: iconSide };

/** The part of a picture that fills `to`: as wide or as high as it can be, from the middle; a wide card shows the top of a long page. */
export function cardCrop(width: number, height: number, to: Size = cardPicture): { x: number; y: number; width: number; height: number } {
  const scale = Math.max(to.width / width, to.height / height);
  const [w, tall] = [to.width / scale, to.height / scale];
  return { x: (width - w) / 2, y: to.width > to.height ? 0 : (height - tall) / 2, width: w, height: tall };
}

/** Draws a picked file again at the size `to`. Null when it is no picture or cannot fit `maxKb`. */
async function drawnPicture(file: Blob, to: Size, maxKb: number): Promise<{ canvas: HTMLCanvasElement; blob: Blob } | null> {
  let bitmap: ImageBitmap;
  try {
    bitmap = await createImageBitmap(file);
  } catch {
    return null;
  }
  const canvas = h("canvas", { width: String(to.width), height: String(to.height) });
  const context = canvas.getContext("2d")!;
  const part = cardCrop(bitmap.width, bitmap.height, to);
  context.fillStyle = "#fff";
  context.fillRect(0, 0, canvas.width, canvas.height);
  context.imageSmoothingQuality = "high";
  context.drawImage(bitmap, part.x, part.y, part.width, part.height, 0, 0, canvas.width, canvas.height);
  bitmap.close();
  const encode = (type: string) => (quality: number) => new Promise<Blob>((resolve, reject) =>
    canvas.toBlob(blob => blob ? resolve(blob) : reject(new Error("no image")), type, quality));
  // A browser that cannot write WebP gives another type; then a JPEG.
  const webp = await firstThatFits(encode("image/webp"), maxKb * 1024);
  const blob = webp?.type === "image/webp" ? webp : await firstThatFits(encode("image/jpeg"), maxKb * 1024);
  return blob && { canvas, blob };
}

const base64 = async (blob: Blob): Promise<string> => {
  let text = "";
  for (const byte of new Uint8Array(await blob.arrayBuffer())) text += String.fromCharCode(byte);
  return btoa(text);
};

/** A picture in the form: one the entry has (`keep`), or a new one. */
type Held = { keep: PictureSlot; address: string } | { canvas: HTMLCanvasElement; blob: Blob };

export interface PictureFields {
  element: HTMLElement;
  /** True while no picture is in the form. */
  empty: () => boolean;
  /** What to send; null when nothing was touched. */
  change: () => Promise<PicturesChange | null>;
}

interface PictureOptions {
  /** The entry of an edit, with its present pictures. */
  entry: Pick<ShowcaseItem | ShowcaseListedBot, "fa" | "en" | "pictures"> | null;
  size: Size;
  maxKb: number;
  label: TextKey;
  help: TextKey;
  /** The line when there is no picture. */
  none?: TextKey;
  onchange?: () => void;
}

/** CLI-214: the choice, then one or two pictures. */
export function pictureFields(t: (key: TextKey) => string, options: PictureOptions): PictureFields {
  const { entry } = options;
  let held: Partial<Record<PictureSlot, Held>> = {};
  for (const slot of entry?.pictures ?? []) {
    const address = entry![slot === "en" ? "en" : "fa"]?.picture;
    if (address) held[slot] = { keep: slot, address };
  }
  let split = held.fa !== undefined || held.en !== undefined;
  let touched = false;
  const places = h("div", { class: "fields" });
  const note = h("p", { class: "note" });

  function changed(): void {
    touched = true;
    draw();
    options.onchange?.();
  }

  /** The place of one picture: its label, the preview, and its buttons. */
  function place(slot: PictureSlot): HTMLElement {
    const label = slot === "both" ? t(options.label) : `${t(options.label)} (${t(slot === "fa" ? "showcaseInFa" : "showcaseInEn")})`;
    const present = held[slot];
    const file = h("input", { type: "file", accept: "image/png,image/jpeg,image/webp", hidden: true, "aria-label": label });
    file.addEventListener("change", async () => {
      const picked = file.files?.[0];
      if (!picked) return;
      const drawn = await drawnPicture(picked, options.size, options.maxKb);
      if (!drawn) {
        file.value = "";
        toast(t("showcasePictureBad"), "error");
        return;
      }
      // The choice may have changed while the file was read.
      if (!places.contains(file)) return;
      held[slot] = drawn;
      changed();
      focus(slot);
    });
    // The browser's own file button speaks the browser's language, not the page's.
    const words = t(present ? "showcaseReplace" : "showcasePick");
    const pick = h("button", { type: "button", id: `showcase-pick-${slot}`, "aria-label": `${words}: ${label}`, onclick: () => file.click() }, words);
    const clear = smallButton(t("showcaseRemove"), () => {
      delete held[slot];
      changed();
      focus(slot);
    }, "danger");
    clear.dataset.act = "clear";
    clear.setAttribute("aria-label", `${clear.textContent}: ${label}`);
    // SEC-04: the page's policy shows no blob: picture, so a new one is shown as the canvas it was drawn on.
    const preview = !present ? [] : ["canvas" in present ? present.canvas : h("img", { src: present.address, alt: "" })];
    return h("div", { class: "field showcase-picture", "data-slot": slot },
      h("label", { for: pick.id }, label), h("div", { class: "showcase-preview" }, ...preview),
      h("div", { class: "row wrap" }, pick, ...(present ? [clear] : [])), file);
  }

  const focus = (slot: PictureSlot) => places.querySelector<HTMLElement>(`[data-slot=${slot}] button`)?.focus();
  const empty = () => Object.keys(held).length === 0;

  function draw(): void {
    const slots: PictureSlot[] = split ? ["fa", "en"] : ["both"];
    places.replaceChildren(...slots.map(place));
    note.textContent = [t(options.help), ...(split ? [t("showcaseOneMissing")] : []), ...(empty() && options.none ? [t(options.none)] : [])].join(" ");
  }

  async function toOne(): Promise<void> {
    const { fa, en } = held;
    // Nothing is lost by accident: with two pictures the admin says which one stays.
    const stays = fa && en ? await choose(t, t("showcaseWhichStays"), ["showcaseInFa", "showcaseInEn"]) : fa ? "showcaseInFa" : "showcaseInEn";
    if (!stays) {
      const two = choices.querySelector<HTMLInputElement>("input[value=two]")!;
      two.checked = true;
      two.dispatchEvent(new Event("change"));
      two.focus();
      return;
    }
    const kept = stays === "showcaseInFa" ? fa : en;
    split = false;
    held = kept ? { both: kept } : {};
    changed();
  }

  const choices = h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("showcasePictures") },
    choiceCard("showcase-pictures", "one", !split, t("showcaseOnePicture"), "", null, () => {
      if (split) void toOne();
    }),
    choiceCard("showcase-pictures", "two", split, t("showcaseTwoPictures"), "", null, () => {
      if (split) return;
      split = true;
      held = held.both ? { fa: held.both } : {};
      changed();
    }));
  draw();
  return {
    element: h("div", { class: "column showcase-pictures" }, choices, places, note),
    empty,
    change: async () => {
      if (!touched) return null;
      const change: PicturesChange = {};
      for (const [slot, picture] of Object.entries(held) as [PictureSlot, Held][])
        change[slot] = "keep" in picture ? { keep: picture.keep } : { data: await base64(picture.blob) };
      return change;
    },
  };
}
