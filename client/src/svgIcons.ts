// CLI-229, CLI-233 to CLI-236: a bot's own SVGs as pictures of the chat's buttons. The page never gets the SVG itself, only an
// `img` with a data: address, so its ids, classes, styles and scripts stay apart (SEC-20).
import { buttonFace } from "./buttonFace.ts";
import { cleanSvg, type CleanSvg } from "./svgClean.ts";
import type { DrawnLabel } from "./messages.ts";

/** One drawing in one colour. `image` is there as soon as the browser can show it at once. */
export interface SvgPicture {
  image?: HTMLImageElement;
  /** True when it can be shown. */
  ready: Promise<boolean>;
}

interface Kept {
  /** The cleaned text, or why it is not shown. */
  clean: CleanSvg | string;
  pictures: Map<string, SvgPicture>;
  size: number;
}

/** CLI-235: prepared drawings by the SVG's text and the colour, in memory only. */
export class SvgIcons {
  /** The one used last is at the end. */
  private readonly kept = new Map<string, Kept>();
  private readonly limit: number;
  /** Characters of text and address that are kept. */
  size = 0;

  /** `limit`: 8 MB, two bytes a character. A guard of the browser, not a rule of the product. */
  constructor(limit = 4 * 1024 * 1024) {
    this.limit = limit;
  }

  has(svg: string): boolean {
    return this.kept.has(svg);
  }

  /** The picture of this SVG, or the reason (in English) why there is none. */
  get(svg: string, colour: string, still: boolean): SvgPicture | string {
    const old = this.kept.get(svg);
    if (old) {
      this.kept.delete(svg);
      this.kept.set(svg, old);
    }
    const entry = old ?? this.prepare(svg);
    if (typeof entry.clean === "string") return entry.clean;
    const name = `${still} ${colour}`;
    let picture = entry.pictures.get(name);
    if (!picture) {
      const [head, tail] = still ? entry.clean.still : entry.clean.moving;
      const address = "data:image/svg+xml," + encodeURIComponent(tail ? `${head} color="${colour}"${tail}` : head);
      picture = SvgIcons.load(address);
      entry.pictures.set(name, picture);
      this.grow(svg, entry, address.length);
    }
    return picture;
  }

  clear(): void {
    this.kept.clear();
    this.size = 0;
  }

  private prepare(svg: string): Kept {
    let clean: CleanSvg | string;
    try {
      clean = cleanSvg(svg);
    } catch (error) {
      clean = error instanceof Error ? error.message : String(error);
    }
    const entry: Kept = { clean, pictures: new Map(), size: 0 };
    this.kept.set(svg, entry);
    const texts = typeof clean === "string" ? [svg, clean] : [svg, ...clean.moving, ...(clean.still === clean.moving ? [] : clean.still)];
    this.grow(svg, entry, texts.reduce((sum, text) => sum + text.length, 0));
    return entry;
  }

  /** What leaves here stays on the buttons that show it; only the next use makes it again. */
  private grow(svg: string, entry: Kept, more: number): void {
    if (this.kept.get(svg) !== entry) return;
    entry.size += more;
    this.size += more;
    for (const [oldest, old] of this.kept) {
      if (this.size <= this.limit) return;
      this.kept.delete(oldest);
      this.size -= old.size;
    }
  }

  private static load(address: string): SvgPicture {
    const image = new Image();
    const picture: SvgPicture = { ready: new Promise(resolve => {
      image.onload = () => { picture.image = image; resolve(true); };
      image.onerror = () => resolve(false);
    }) };
    image.src = address;
    return picture;
  }
}

/** The picture each button waits for or shows, so a late one never takes the place of a newer one. */
const wanted = new WeakMap<HTMLElement, SvgPicture>();
const reducedMotion = "(prefers-reduced-motion: reduce)";

/**
 * Draws the SVGs of these buttons. They must be in the page: an icon has the colour of its button's text (CLI-233).
 * Until a picture is ready the button keeps what it shows. `bad` hears of each button whose SVG cannot be shown.
 */
export function paintIcons(icons: SvgIcons, faces: Iterable<readonly [HTMLElement, DrawnLabel]>,
  bad: (label: DrawnLabel, reason: string) => void): void {
  const still = matchMedia(reducedMotion).matches;
  // All colours are read before the first change of the page.
  const all = Array.from(faces, ([control, label]) => ({ control, label, colour: getComputedStyle(control).color }));
  for (const { control, label, colour } of all) {
    const fail = (reason: string) => {
      wanted.delete(control);
      buttonFace(control, label);
      bad(label, reason);
    };
    const picture = icons.get(label.svg, colour, still);
    if (typeof picture === "string") {
      fail(picture);
      continue;
    }
    if (wanted.get(control) === picture) continue;
    wanted.set(control, picture);
    const show = () => buttonFace(control, label, { image: picture.image!, tint: false },
      () => bad(label, "the browser cannot draw it"));
    if (picture.image) show();
    else void picture.ready.then(shown => {
      if (!control.isConnected || wanted.get(control) !== picture) return;
      if (shown) show(); else fail("the browser cannot draw it");
    });
  }
}

/** Calls `redraw` when the theme, forced colours or the wish for less motion changes. Gives the function that ends it. */
export function watchLook(redraw: () => void): () => void {
  const theme = new MutationObserver(redraw);
  theme.observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
  const media = ["(forced-colors: active)", reducedMotion].map(query => matchMedia(query));
  for (const query of media) query.addEventListener("change", redraw);
  return () => {
    theme.disconnect();
    for (const query of media) query.removeEventListener("change", redraw);
  };
}
