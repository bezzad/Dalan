// CLI-40: the owner-approved, local 404 artwork. The fixed Latin digits are part of the image.
export function tunnel(code: string): HTMLElement {
  const art = document.createElement("div");
  art.className = "tunnel-art";
  const image = document.createElement("img");
  image.className = "tunnel";
  image.src = "/dalan-tunnel.webp";
  image.alt = code;
  image.width = 773;
  image.height = 960;
  art.append(image);
  return art;
}
