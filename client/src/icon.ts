// CLI-50: bot icons. The round face (the icon, or the first letter), and the square drawn on the device before upload.
import { drawRect, type Crop, type Size } from "./crop.ts";
import { h } from "./dom.ts";
import { initial, type Lang, type ShowcaseBot } from "./pages.ts";

/** The address of a bot's icon (REL-51); the version makes a changed icon a new address. Null when the bot has none. */
export function botIconUrl(botId: number, iconVersion: number | undefined): string | null {
  return iconVersion ? `/api/bots/${botId}/icon?v=${iconVersion}` : null;
}

/** A round face: the bot's icon, or its first letter when it has none or the icon fails to load. */
export function botFace(bot: { id: number; name: string; icon_version?: number }): HTMLElement {
  const letter = () => h("span", { class: "avatar", "aria-hidden": "true" }, initial(bot.name));
  const url = botIconUrl(bot.id, bot.icon_version);
  if (!url) return letter();
  const image: HTMLImageElement = h("img", { class: "avatar", src: url, alt: "", loading: "lazy" });
  image.addEventListener("error", () => image.replaceWith(letter()));
  return image;
}

/** CLI-213: a bot's face in the showcase: the admin's picture for the page's language (REL-73), else the bot's own icon or letter. */
export function showcaseFace(bot: Pick<ShowcaseBot, "id" | "name" | "icon_version" | Lang>, lang: Lang): HTMLElement {
  const shown = bot[lang];
  if (!shown || !/^\/api\/showcase\/\d+\/picture\?v=\d+(&lang=(fa|en))?$/.test(shown.picture)) return botFace(bot);
  const image = h("img", { class: "avatar", src: shown.picture, alt: shown.alt, loading: "lazy" });
  image.addEventListener("error", () => image.replaceWith(botFace(bot)));
  return image;
}

/** JPEG qualities tried from best to worst until the picture fits. */
export const qualities = [0.9, 0.8, 0.7, 0.6, 0.5, 0.4, 0.3];

/** The first encoding that fits `maxBytes`, trying `qualities` in order; null when none fits. */
export async function firstThatFits(encode: (quality: number) => Promise<Blob>, maxBytes: number): Promise<Blob | null> {
  for (const quality of qualities) {
    const blob = await encode(quality);
    if (blob.size <= maxBytes) return blob;
  }
  return null;
}

/** Side of the uploaded icon in pixels. */
export const iconSide = 512;

/** True when any pixel of RGBA data is not fully opaque. */
export function hasTransparency(rgba: Uint8ClampedArray): boolean {
  for (let i = 3; i < rgba.length; i += 4) if (rgba[i]! < 255) return true;
  return false;
}

/** Encodes the drawn square as a type, at a quality where the type has one. */
export type IconEncoder = (type: "image/png" | "image/webp" | "image/jpeg", quality?: number) => Promise<Blob>;

/**
 * CLI-50: the upload of a drawn square. A picture with transparency stays transparent: PNG, else WebP at the first quality
 * that fits (a browser that cannot write WebP gives another type, which is skipped). Else, or when neither fits, a JPEG
 * on white (`flatten` paints the ground first), as before. Null when nothing fits `maxBytes`.
 */
export async function pickIconEncoding(transparent: boolean, encode: IconEncoder, flatten: () => void, maxBytes: number): Promise<Blob | null> {
  if (transparent) {
    const png = await encode("image/png");
    if (png.size <= maxBytes) return png;
    const webp = await firstThatFits(quality => encode("image/webp", quality), maxBytes);
    if (webp?.type === "image/webp") return webp;
  }
  flatten();
  return firstThatFits(quality => encode("image/jpeg", quality), maxBytes);
}

/**
 * CLI-50: the icon as the editor shows it in its frame, 512 by 512, of at most `maxKb`. What the picture does not cover is
 * transparent, so it stays transparent (PNG or WebP). Null when it cannot fit.
 */
export async function croppedIcon(picture: CanvasImageSource, size: Size, crop: Crop, maxKb: number): Promise<Blob | null> {
  const canvas = h("canvas", { width: String(iconSide), height: String(iconSide) });
  const context = canvas.getContext("2d", { willReadFrequently: true })!;
  const rect = drawRect(crop, size, iconSide);
  context.imageSmoothingQuality = "high";
  context.drawImage(picture, rect.x, rect.y, rect.width, rect.height);
  const transparent = hasTransparency(context.getImageData(0, 0, iconSide, iconSide).data);
  // JPEG has no transparency: a white ground behind the picture, like Telegram.
  const flatten = () => {
    context.globalCompositeOperation = "destination-over";
    context.fillStyle = "#fff";
    context.fillRect(0, 0, iconSide, iconSide);
  };
  const encode: IconEncoder = (type, quality) => new Promise<Blob>((resolve, reject) =>
    canvas.toBlob(blob => blob ? resolve(blob) : reject(new Error("no image")), type, quality));
  return pickIconEncoding(transparent, encode, flatten, maxKb * 1024);
}

/** CLI-77, CLI-78: the line icons of the settings area and the user menu, on a 24 by 24 grid, drawn in the page (rule 7). */
export const glyphs = {
  profile: ["M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2", "M12 11a4 4 0 1 0 0-8a4 4 0 0 0 0 8z"],
  lock: ["M5 11h14v10H5z", "M8 11V7a4 4 0 0 1 8 0v4"],
  shield: ["M12 3l8 3v6c0 5-3.5 8-8 9c-4.5-1-8-4-8-9V6z"],
  bell: ["M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9", "M10.3 21a1.9 1.9 0 0 0 3.4 0"],
  sliders: ["M4 21v-7", "M4 10V3", "M12 21v-9", "M12 8V3", "M20 21v-5", "M20 12V3", "M1 14h6", "M9 8h6", "M17 16h6"],
  wrench: ["M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z"],
  key: ["M7 21a4 4 0 1 1 0-8a4 4 0 0 1 0 8z", "M10 14L21 3", "M17 7l3 3"],
  bots: ["M5 9h14v10H5z", "M12 9V5", "M12 5h.01", "M9 14h.01", "M15 14h.01"],
  chats: ["M21 12a8 8 0 0 1-11.6 7.1L3 21l1.9-5.4A8 8 0 1 1 21 12z"],
  apps: ["M4 4h6v6H4z", "M14 4h6v6h-6z", "M4 14h6v6H4z", "M14 14h6v6h-6z"],
  settings: ["M12 15a3 3 0 1 0 0-6a3 3 0 0 0 0 6z", "M12 2v3", "M12 19v3", "M2 12h3", "M19 12h3", "M4.9 4.9L7 7", "M17 17l2.1 2.1", "M4.9 19.1L7 17", "M17 7l2.1-2.1"],
  logout: ["M9 21H5V3h4", "M16 17l5-5l-5-5", "M21 12H9"],
  phone: ["M7 2h10v20H7z", "M11 18h2"],
  mail: ["M3 5h18v14H3z", "M3 7l9 6l9-6"],
  github: ["M9 19c-4 1.5-4-2-6-2", "M15 22v-3.9a3.4 3.4 0 0 0-1-2.6c3.3-.4 6.5-1.6 6.5-7.1A5.4 5.4 0 0 0 19 4.8A5 5 0 0 0 18.9 1S17.7.6 15 2.5a13.4 13.4 0 0 0-7 0C5.3.6 4.1 1 4.1 1A5 5 0 0 0 4 4.8a5.4 5.4 0 0 0-1.5 3.7c0 5.5 3.2 6.7 6.5 7.1a3.4 3.4 0 0 0-1 2.6V22"],
  chevron: ["M9 6l6 6l-6 6"],
  // CLI-81: the admin group.
  grid: ["M4 4h7v7H4z", "M13 4h7v7h-7z", "M4 13h7v7H4z", "M13 13h7v7h-7z"],
  inbox: ["M3 13h5l2 3h4l2-3h5", "M5 5h14l2 8v6H3v-6z"],
  users: ["M17 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2", "M9.5 11a4 4 0 1 0 0-8a4 4 0 0 0 0 8z", "M22 21v-2a4 4 0 0 0-3-3.9", "M16 3.1a4 4 0 0 1 0 7.8"],
  star: ["M12 3l2.8 5.7l6.2.9l-4.5 4.4l1.1 6.2L12 17.3l-5.6 2.9l1.1-6.2L3 9.6l6.2-.9z"],
  archive: ["M3 4h18v4H3z", "M5 8v12h14V8", "M10 12h4"],
  // CLI-110: the "New …" button, the Documentation menu and its open mark.
  plus: ["M12 5v14", "M5 12h14"],
  // CLI-50: the icon editor's zoom out.
  minus: ["M5 12h14"],
  book: ["M4 19.5A2.5 2.5 0 0 1 6.5 17H20", "M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z"],
  down: ["M6 9l6 6l6-6"],
  // CLI-210: a row of an ordered list goes up.
  up: ["M6 15l6-6l6 6"],
  // CLI-111: the setup flows: Copy, a tick, and one plain picture per device (never a brand's mark).
  copy: ["M9 9h11v11H9z", "M5 15H4V4h11v1"],
  tick: ["M5 12l5 5l9-10"],
  terminal: ["M3 5h18v14H3z", "M7 10l3 2l-3 2", "M12 15h5"],
  board: ["M5 5h14v14H5z", "M9 9h6v6H9z", "M9 2v3", "M15 2v3", "M9 19v3", "M15 19v3", "M2 9h3", "M2 15h3", "M19 9h3", "M19 15h3"],
  window: ["M3 4h18v16H3z", "M3 9h18", "M7 6.5h.01", "M10 6.5h.01"],
  laptop: ["M5 5h14v10H5z", "M2 19h20", "M4 15l-2 4", "M20 15l2 4"],
  box: ["M3 7l9-4l9 4v10l-9 4l-9-4z", "M3 7l9 4l9-4", "M12 11v10"],
  code: ["M8 7l-5 5l5 5", "M16 7l5 5l-5 5", "M14 4l-4 16"],
  list: ["M8 6h13", "M8 12h13", "M8 18h13", "M3 6h.01", "M3 12h.01", "M3 18h.01"],
  // CLI-149: "With AI".
  sparkle: ["M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8z", "M19 15l.7 1.8l1.8.7l-1.8.7L19 20l-.7-1.8l-1.8-.7l1.8-.7z"],
  // CLI-223: Send in the chat, a paper plane (mirrored in Persian).
  send: ["M22 2L11 13", "M22 2l-7 20l-4-9l-9-4z"],
  // CLI-224, CLI-225: delete a message, clear a chat.
  trash: ["M4 7h16", "M9 7V4h6v3", "M6 7l1 13h10l1-13", "M10 11v5", "M14 11v5"],
  // CLI-112, CLI-111: the password eye (also a secret in a setup flow) and the language button.
  eye: ["M2 12s3.6-7 10-7s10 7 10 7s-3.6 7-10 7S2 12 2 12z", "M12 15a3 3 0 1 0 0-6a3 3 0 0 0 0 6z"],
  eyeOff: ["M3 3l18 18", "M10.6 5.1A10.4 10.4 0 0 1 12 5c6.4 0 10 7 10 7a17.6 17.6 0 0 1-3.2 4.1", "M6.6 6.6C3.9 8.4 2 12 2 12s3.6 7 10 7a9.7 9.7 0 0 0 5.4-1.6", "M9.9 9.9a3 3 0 0 0 4.2 4.2"],
  // CLI-131: the cookie pill: the gear of the preferences page and Reject.
  cog: ["M12.2 2h-.4a2 2 0 0 0-2 2v.2a2 2 0 0 1-1 1.7l-.4.3a2 2 0 0 1-2 0l-.2-.1a2 2 0 0 0-2.7.7l-.2.4a2 2 0 0 0 .7 2.7l.2.1a2 2 0 0 1 1 1.7v.5a2 2 0 0 1-1 1.7l-.2.1a2 2 0 0 0-.7 2.7l.2.4a2 2 0 0 0 2.7.7l.2-.1a2 2 0 0 1 2 0l.4.3a2 2 0 0 1 1 1.7v.2a2 2 0 0 0 2 2h.4a2 2 0 0 0 2-2v-.2a2 2 0 0 1 1-1.7l.4-.3a2 2 0 0 1 2 0l.2.1a2 2 0 0 0 2.7-.7l.2-.4a2 2 0 0 0-.7-2.7l-.2-.1a2 2 0 0 1-1-1.7v-.5a2 2 0 0 1 1-1.7l.2-.1a2 2 0 0 0 .7-2.7l-.2-.4a2 2 0 0 0-2.7-.7l-.2.1a2 2 0 0 1-2 0l-.4-.3a2 2 0 0 1-1-1.7V4a2 2 0 0 0-2-2z", "M12 15a3 3 0 1 0 0-6a3 3 0 0 0 0 6z"],
  x: ["M18 6L6 18", "M6 6l12 12"],
  // CLI-170: Back (mirrored in Persian) and a link that opens another site in a new tab.
  back: ["M15 6l-6 6l6 6"],
  out: ["M14 4h6v6", "M20 4L10 14", "M18 14v6H4V6h6"],
  globe: ["M12 3a9 9 0 1 0 0 18a9 9 0 0 0 0-18z", "M3 12h18", "M12 3c3 3 3 15 0 18", "M12 3c-3 3-3 15 0 18"],
} as const;

export type GlyphName = keyof typeof glyphs;

/** A line icon from `glyphs`, hidden from screen readers (the name beside it says what it is). */
export function glyph(name: GlyphName): SVGSVGElement {
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("aria-hidden", "true");
  svg.classList.add("icon", "glyph");
  for (const d of glyphs[name]) {
    const path = document.createElementNS(ns, "path");
    path.setAttribute("d", d);
    svg.append(path);
  }
  return svg;
}
