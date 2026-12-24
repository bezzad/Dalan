// SITE-75, SITE-76: the words of a passkey page and its language button. PasskeyPage.cs puts this file before passkey.js, device.js or
// bot.js, in the same script. The page holds only its own language: #texts has the words of the script, an element with data-t is a
// text of the page, one with data-label has a label. The button reads this same page in the other language and changes only the
// words, so the script beside it goes on: the token, a typed name, an open passkey window and the QR stay as they are.
const passkeyPage = (() => {
  const root = document.documentElement, button = document.getElementById("language");
  const read = from => JSON.parse(from.getElementById("texts").textContent);
  const said = new Map(), changed = [];
  let texts = read(document), busy = false;
  let complain = () => say(document.getElementById("error"), "failed");

  function draw(node, key, values) {
    // "{site}" in a text is a name: it goes in as text, isolated, so the punctuation beside it stays in place.
    node.replaceChildren(...texts[key].split(/\{(\w+)\}/).map((part, i) => {
      if (i % 2 === 0) return part;
      const name = document.createElement("bdi");
      name.textContent = values[part];
      return name;
    }));
  }
  /** Shows a text of the script and keeps its key, so the button can say it in the other language. */
  function say(node, key, values = {}) {
    node.removeAttribute("data-t");
    said.set(node, [key, values]);
    draw(node, key, values);
  }
  /** Shows something that is not a text of the page (the time left), or nothing. */
  function plain(node, text) {
    said.delete(node);
    node.textContent = text;
  }
  const number = (value, digits = 1) => new Intl.NumberFormat(root.lang, { minimumIntegerDigits: digits, useGrouping: false }).format(value);

  async function change() {
    if (busy) return;
    busy = true;
    button.setAttribute("aria-busy", "true");
    const to = root.lang === "en" ? "fa" : "en";
    const query = new URLSearchParams(location.search);
    query.set("lang", to);
    try {
      const answer = await fetch(location.pathname + "?" + query, { credentials: "same-origin", cache: "no-store" });
      // Its styles are this page's own; without them nothing here meets the policy of another answer.
      const other = new DOMParser().parseFromString((await answer.text()).replace(/<style[^]*?<\/style>/g, ""), "text/html");
      const pairs = name => [...document.querySelectorAll("[" + name + "]")].map(node =>
        [node, other.querySelector("[" + name + "=\"" + node.getAttribute(name) + "\"]")]);
      const words = pairs("data-t"), labels = pairs("data-label");
      if (!answer.ok || other.documentElement.lang !== to || [...words, ...labels].some(pair => !pair[1])) throw new Error("no such page");
      texts = read(other);
      root.lang = to;
      root.dir = other.documentElement.dir;
      document.title = other.title;
      for (const [node, twin] of words) node.replaceChildren(...[...twin.childNodes].map(child => document.importNode(child, true)));
      for (const [node, twin] of labels) for (const name of ["title", "aria-label"])
        if (twin.hasAttribute(name)) node.setAttribute(name, twin.getAttribute(name));
      for (const [node, [key, values]] of said) draw(node, key, values);
      changed.forEach(tell => tell());
      // The host keeps the choice now; a "lang" of the link must not bring the old one back on a reload.
      query.delete("lang");
      history.replaceState(history.state, "", location.pathname + (query.size ? "?" + query : "") + location.hash);
    } catch {
      complain();
    } finally {
      busy = false;
      button.removeAttribute("aria-busy");
    }
  }
  button.addEventListener("click", change);
  return { say, plain, number, lang: () => root.lang, onChange: tell => changed.push(tell), onFailure: tell => { complain = tell; } };
})();
