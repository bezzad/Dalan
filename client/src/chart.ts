// CLI-114: a bar chart of one number by day, as inline SVG with no library (rule 7). One series: no legend, the card names it.

export interface Bar {
  x: number;
  y: number;
  width: number;
  height: number;
}

/** The bars in a `width` by `height` box: a 2px gap between bars, the tallest bar full height, a 0 day a 1px line on the base. */
export function bars(values: number[], width: number, height: number, gap = 2): Bar[] {
  const max = Math.max(1, ...values);
  const step = width / Math.max(1, values.length);
  const barWidth = Math.max(1, step - gap);
  return values.map((value, index) => {
    const barHeight = value > 0 ? Math.max(2, (value / max) * height) : 1;
    return { x: index * step + (step - barWidth) / 2, y: height - barHeight, width: barWidth, height: barHeight };
  });
}

/** A path with rounded top corners (4px, less on a thin bar) and a square foot on the base. */
export function barPath(bar: Bar): string {
  const r = Math.min(4, bar.width / 2, bar.height);
  const { x, y, width: w, height: h } = bar;
  return `M${x},${y + h}V${y + r}Q${x},${y} ${x + r},${y}H${x + w - r}Q${x + w},${y} ${x + w},${y + r}V${y + h}Z`;
}

const ns = "http://www.w3.org/2000/svg";

export interface ChartDay {
  /** What the hover and the screen reader say, like "28 Nov 2026: 12". */
  label: string;
  value: number;
}

/**
 * The chart: bars that fill the width of their box, a base line, and the top value at the start. Hover (or focus) on a day
 * shows its label in `tip`; a screen reader gets `summary` instead of the picture.
 */
export function barChart(days: ChartDay[], summary: string, top: string): HTMLElement {
  const width = 600;
  const height = 160;
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", `0 0 ${width} ${height}`);
  svg.setAttribute("preserveAspectRatio", "none");
  svg.setAttribute("aria-hidden", "true");
  const tip = document.createElement("div");
  tip.className = "chart-tip";
  tip.hidden = true;
  const shown = bars(days.map(day => day.value), width, height);
  const step = width / Math.max(1, days.length);
  shown.forEach((bar, index) => {
    const day = days[index]!;
    const group = document.createElementNS(ns, "g");
    // The hit target is the whole column, wider and taller than the bar.
    const hit = document.createElementNS(ns, "rect");
    hit.setAttribute("x", String(index * step));
    hit.setAttribute("y", "0");
    hit.setAttribute("width", String(step));
    hit.setAttribute("height", String(height));
    hit.setAttribute("class", "hit");
    const mark = document.createElementNS(ns, "path");
    mark.setAttribute("d", barPath(bar));
    mark.setAttribute("class", day.value > 0 ? "bar" : "bar zero");
    group.append(hit, mark);
    const show = () => {
      tip.textContent = day.label;
      tip.hidden = false;
      // The tip sits over its bar and never leaves the box. In Persian the picture is mirrored (CSS), so time runs from the right.
      const share = (index + 0.5) / days.length;
      tip.style.insetInlineStart = `clamp(0px, calc(${share * 100}% - 5em), calc(100% - 10em))`;
      group.classList.add("on");
    };
    const hide = () => {
      tip.hidden = true;
      group.classList.remove("on");
    };
    group.addEventListener("pointerenter", show);
    group.addEventListener("pointerleave", hide);
    svg.append(group);
  });
  const base = document.createElementNS(ns, "line");
  base.setAttribute("x1", "0");
  base.setAttribute("x2", String(width));
  base.setAttribute("y1", String(height - 0.5));
  base.setAttribute("y2", String(height - 0.5));
  base.setAttribute("class", "base");
  svg.append(base);

  const box = document.createElement("figure");
  box.className = "chart";
  const max = document.createElement("span");
  max.className = "note top";
  max.textContent = top;
  const text = document.createElement("figcaption");
  text.className = "sr-only";
  text.textContent = summary;
  box.append(max, svg, tip, text);
  return box;
}
