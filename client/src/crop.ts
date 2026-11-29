// CLI-50: the icon editor's math. Everything is in frame units: the round frame's square is 1 by 1, its top-left corner is
// (0, 0). The picture's top-left corner is at (x, y). At zoom 1 the picture just covers the frame (its short side is 1).

export interface Crop { zoom: number; x: number; y: number }
export interface Size { width: number; height: number }

/** The most zoom in. */
export const mostZoom = 4;

/** The least zoom: the picture's long side is half the frame, the rest is transparent. */
export function leastZoom(picture: Size): number {
  return Math.min(picture.width, picture.height) / Math.max(picture.width, picture.height) / 2;
}

/** The picture's size in frame units at this zoom. */
export function shownSize(picture: Size, zoom: number): Size {
  const short = Math.min(picture.width, picture.height);
  return { width: picture.width / short * zoom, height: picture.height / short * zoom };
}

/**
 * Keeps the picture in reach: a side bigger than the frame always covers the frame, a smaller one stays inside it
 * (zooming out leaves a transparent edge, never a picture half out of the frame).
 */
export function clampCrop(crop: Crop, picture: Size): Crop {
  const zoom = Math.min(mostZoom, Math.max(leastZoom(picture), crop.zoom));
  const shown = shownSize(picture, zoom);
  const clamp = (value: number, side: number) => Math.min(Math.max(0, 1 - side), Math.max(Math.min(0, 1 - side), value)) + 0;
  return { zoom, x: clamp(crop.x, shown.width), y: clamp(crop.y, shown.height) };
}

/** The first view: the middle square, as the picker cut it before the editor. */
export function startCrop(picture: Size): Crop {
  const shown = shownSize(picture, 1);
  return { zoom: 1, x: (1 - shown.width) / 2, y: (1 - shown.height) / 2 };
}

/** Zooms to `zoom` and keeps `point` (frame units) on the same spot of the picture. */
export function zoomAt(crop: Crop, picture: Size, zoom: number, point = { x: 0.5, y: 0.5 }): Crop {
  const next = Math.min(mostZoom, Math.max(leastZoom(picture), zoom));
  const factor = next / crop.zoom;
  return clampCrop({ zoom: next, x: point.x - (point.x - crop.x) * factor, y: point.y - (point.y - crop.y) * factor }, picture);
}

/** Moves the picture by (dx, dy) frame units. */
export function panBy(crop: Crop, picture: Size, dx: number, dy: number): Crop {
  return clampCrop({ zoom: crop.zoom, x: crop.x + dx, y: crop.y + dy }, picture);
}

/** Where the picture is drawn on a square canvas of `side` pixels. */
export function drawRect(crop: Crop, picture: Size, side: number): { x: number; y: number; width: number; height: number } {
  const shown = shownSize(picture, crop.zoom);
  return { x: crop.x * side, y: crop.y * side, width: shown.width * side, height: shown.height * side };
}
