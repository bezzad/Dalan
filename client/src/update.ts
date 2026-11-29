// CLI-124: an open or installed app takes a new release by itself. The build writes a hash of the client into
// sw.js, so a new release is a new service worker. The app asks for it each time it comes back to the screen; the new
// worker takes over (skipWaiting, clients.claim) and the page loads again. Drafts are kept (Drafts), so a reload loses nothing.

/** True when the page may load again now: it is hidden, or nobody is typing in it. */
export function mayReload(hidden: boolean, typing: boolean): boolean {
  return hidden || !typing;
}

function typing(): boolean {
  const active = document.activeElement;
  return active instanceof HTMLTextAreaElement || active instanceof HTMLInputElement
    || (active instanceof HTMLElement && active.isContentEditable);
}

export function keepUpdated(container: ServiceWorkerContainer): void {
  // The first worker of a new install also takes control; that is not a new release.
  let hadController = container.controller !== null;
  let waiting = false;

  const reload = (): void => {
    if (mayReload(document.visibilityState === "hidden", typing())) location.reload();
    else waiting = true;
  };

  container.addEventListener("controllerchange", () => {
    if (hadController) reload();
    hadController = true;
  });

  const check = (): void => {
    void container.getRegistration().then(registration => registration?.update()).catch(() => {});
  };
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible") check();
    else if (waiting) location.reload();
  });
  window.addEventListener("online", check);
}
