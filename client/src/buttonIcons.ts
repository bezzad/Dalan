// CLI-231: a list per bot, and one bounded picture queue for the signed-in app.
import type { ButtonIcon } from "./api.ts";
import { ApiError } from "./caller.ts";

const cacheName = "dalan-button-icons";
type List = { version: number; icons: ButtonIcon[] };
type Picture = { image?: HTMLImageElement; failed?: boolean };
export type LoadedIcon = { image: HTMLImageElement; tint: boolean };

async function load(url: string): Promise<HTMLImageElement> {
  const image = new Image();
  image.src = url;
  await image.decode();
  return image;
}

export async function clearIconCache(): Promise<void> {
  try { await caches.delete(cacheName); } catch { /* Storage is optional. */ }
}

async function prune(id: number, keep: Set<string>): Promise<void> {
  try {
    if (!await caches.has(cacheName)) return;
    const cache = await caches.open(cacheName);
    for (const request of await cache.keys()) {
      const path = new URL(request.url).pathname;
      if (path.startsWith(`/button-icons/${id}/`) && !keep.has(path)) await cache.delete(request);
    }
  } catch { /* Browsers without storage still have their HTTP cache. */ }
}

export class ButtonIcons {
  private readonly lists = new Map<number, List>();
  private readonly requests = new Map<number, Promise<void>>();
  private readonly pictures = new Map<string, Picture>();
  private readonly queue: { id: number; url: string; picture: Picture }[] = [];
  private active = 0;
  private ended = false;
  private readonly read: (id: number) => Promise<List>;
  private readonly load: (url: string) => Promise<HTMLImageElement>;
  // Only the current chat listens. It updates the buttons in place, keeping focus.
  changed?: (id: number, url?: string) => void;

  constructor(read: (id: number) => Promise<List>, fetchImage = load) {
    this.read = read;
    this.load = fetchImage;
  }

  /** No version on open. The status poll supplies one afterwards. */
  async refresh(id: number, version?: number): Promise<void> {
    if (this.ended || (version !== undefined && this.lists.get(id)?.version === version)) return;
    const pending = this.requests.get(id);
    if (pending) {
      await pending;
      // A newer status can arrive while the first list is on its way.
      const current = this.lists.get(id);
      if (current && version !== undefined && version !== current.version && (version === 0 || version > current.version))
        await this.refresh(id, version);
      return;
    }
    const request: Promise<void> = this.read(id).then(list => {
      if (this.requests.get(id) === request) this.replace(id, list);
    }).catch(error => {
      // A network failure keeps the last known list. Revoked access must not.
      if (this.requests.get(id) !== request) return;
      if (error instanceof ApiError && error.status === 401) void this.clear();
      else if (error instanceof ApiError && [403, 404].includes(error.status)) this.forget(id);
    }).finally(() => { if (this.requests.get(id) === request) this.requests.delete(id); });
    this.requests.set(id, request);
    return request;
  }

  private replace(id: number, list: List): void {
    const icons = list.icons.filter(icon => icon.url.startsWith(`/button-icons/${id}/`) &&
      /^\/button-icons\/\d+\/[a-zA-Z0-9_-]{22}\.png$/.test(icon.url));
    this.lists.set(id, { version: list.version, icons });
    const keep = new Set(icons.map(icon => icon.url));
    for (const [url, entry] of this.pictures) {
      if (url.startsWith(`/button-icons/${id}/`) && (!keep.has(url) || entry.failed)) this.pictures.delete(url);
    }
    void prune(id, keep);
    this.changed?.(id);
  }

  forget(id: number): void {
    this.requests.delete(id);
    this.replace(id, { version: 0, icons: [] });
    this.lists.delete(id);
  }

  get(id: number, name: string): LoadedIcon | undefined {
    const icon = this.lists.get(id)?.icons.find(entry => entry.name === name);
    if (!icon) return;
    const saved = this.pictures.get(icon.url);
    if (saved) return saved.image && { image: saved.image, tint: icon.tint };
    const picture: Picture = {};
    this.pictures.set(icon.url, picture);
    this.queue.push({ id, url: icon.url, picture });
    this.pump();
  }

  private pump(): void {
    while (this.active < 4 && this.queue.length) {
      const { id, url, picture } = this.queue.shift()!;
      if (this.pictures.get(url) !== picture) continue;
      this.active++;
      void this.load(url).then(image => {
        if (this.pictures.get(url) === picture) {
          picture.image = image;
          this.changed?.(id, url);
        } else if (!this.ended) {
          // A worker might have finished saving the old picture after the list changed.
          void prune(id, new Set(this.lists.get(id)?.icons.map(icon => icon.url)));
        }
      }, () => { picture.failed = true; }).finally(() => { this.active--; this.pump(); });
    }
  }

  clear(): Promise<void> {
    this.ended = true;
    this.requests.clear();
    const ids = [...this.lists.keys()];
    this.lists.clear();
    this.pictures.clear();
    this.queue.length = 0;
    for (const id of ids) this.changed?.(id);
    this.changed = undefined;
    return clearIconCache();
  }
}
