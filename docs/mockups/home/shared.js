// Mockup harness: theme, state and size toggles, plus the icon sprite and graph thumbnails.
(function () {
  const sprite = `
  <svg width="0" height="0" style="position:absolute" aria-hidden="true"><defs>
    <symbol id="i-folder-plus" viewBox="0 0 24 24"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/><path d="M12 11v5M9.5 13.5h5"/></symbol>
    <symbol id="i-folder-open" viewBox="0 0 24 24"><path d="M3 8a2 2 0 0 1 2-2h4l2 2h7a2 2 0 0 1 2 2v1"/><path d="M3.5 19l2.4-7.2A2 2 0 0 1 7.8 10.5H21a1 1 0 0 1 .95 1.3L19.7 18a2 2 0 0 1-1.9 1.4H5a1.5 1.5 0 0 1-1.5-1.4z"/></symbol>
    <symbol id="i-clock" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/></symbol>
    <symbol id="i-x" viewBox="0 0 24 24"><path d="M6 6l12 12M18 6L6 18"/></symbol>
    <symbol id="i-search" viewBox="0 0 24 24"><circle cx="11" cy="11" r="6.5"/><path d="M16 16l4 4"/></symbol>
    <symbol id="i-arrow" viewBox="0 0 24 24"><path d="M5 12h14M13 6l6 6-6 6"/></symbol>
    <symbol id="i-layers" viewBox="0 0 24 24"><path d="M12 3l9 5-9 5-9-5z"/><path d="M3 13l9 5 9-5"/></symbol>
    <symbol id="i-alert" viewBox="0 0 24 24"><path d="M12 4l9 16H3z"/><path d="M12 10v4M12 17v.01"/></symbol>
    <symbol id="i-external" viewBox="0 0 24 24"><path d="M14 4h6v6M20 4l-9 9"/><path d="M18 14v4a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4"/></symbol>
    <symbol id="i-down" viewBox="0 0 24 24"><path d="M12 4v11M7 11l5 5 5-5M5 20h14"/></symbol>
    <symbol id="i-play" viewBox="0 0 24 24"><path d="M8 5l11 7-11 7z"/></symbol>
    <symbol id="i-dots" viewBox="0 0 24 24"><circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/></symbol>
    <symbol id="i-plan" viewBox="0 0 24 24"><rect x="3" y="4" width="7" height="6" rx="1.5"/><rect x="14" y="14" width="7" height="6" rx="1.5"/><path d="M10 7h3a3 3 0 0 1 3 3v4"/></symbol>
  </defs></svg>`;
  document.body.insertAdjacentHTML("afterbegin", sprite);

  window.icon = (name, cls = "") =>
    `<svg class="i ${cls}" aria-hidden="true"><use href="#i-${name}"/></svg>`;
  document.querySelectorAll("[data-icon]").forEach((el) => {
    el.insertAdjacentHTML("afterbegin", icon(el.dataset.icon));
  });

  // Seeded node-graph thumbnail in the editor's own colors.
  window.graphThumb = function (seed = 1, nodes = 6) {
    let s = seed * 9301 + 49297;
    const rnd = () => ((s = (s * 9301 + 49297) % 233280) / 233280);
    const cols = 3;
    const pts = [];
    for (let i = 0; i < nodes; i++) {
      const c = i % cols, r = Math.floor(i / cols);
      pts.push({ x: 18 + c * 72 + rnd() * 8, y: 14 + r * 44 + (c % 2) * 10 + rnd() * 10, w: 46, h: 26 });
    }
    let out = `<svg viewBox="0 0 240 112" preserveAspectRatio="xMidYMid slice">`;
    for (let i = 0; i < nodes - 1; i++) {
      if (i % cols === cols - 1 && i + 1 < nodes && (i + 1) % cols === 0) continue;
      const a = pts[i], b = pts[i + 1];
      if (Math.floor((i + 1) / cols) !== Math.floor(i / cols)) continue;
      const x1 = a.x + a.w, y1 = a.y + 13, x2 = b.x, y2 = b.y + 13, mx = (x1 + x2) / 2;
      out += `<path class="w" d="M${x1} ${y1}C${mx} ${y1} ${mx} ${y2} ${x2} ${y2}"/>`;
    }
    for (let i = 0; i < nodes - cols; i++) {
      const a = pts[i], b = pts[i + cols];
      const x1 = a.x + a.w, y1 = a.y + 13, x2 = b.x, y2 = b.y + 13, mx = (x1 + x2) / 2 + 12;
      out += `<path class="w" d="M${x1} ${y1}C${mx} ${y1} ${mx - 24} ${y2} ${x2} ${y2}"/>`;
    }
    pts.forEach((p) => {
      out += `<rect class="n" x="${p.x}" y="${p.y}" width="${p.w}" height="${p.h}" rx="5"/>`;
      out += `<rect class="tt" x="${p.x + 6}" y="${p.y + 6}" width="${20 + rnd() * 14}" height="3.5" rx="1.7"/>`;
      out += `<rect class="dt" x="${p.x + 6}" y="${p.y + 14}" width="18" height="6" rx="3"/>`;
      out += `<circle class="pi" cx="${p.x}" cy="${p.y + 13}" r="3.2"/>`;
      out += `<circle class="po" cx="${p.x + p.w}" cy="${p.y + 13}" r="3.2"/>`;
    });
    return out + `</svg>`;
  };
  document.querySelectorAll("[data-thumb]").forEach((el) => {
    const [seed, n] = el.dataset.thumb.split(",").map(Number);
    el.insertAdjacentHTML("beforeend", graphThumb(seed, n || 6));
  });

  // Harness
  const body = document.body;
  const states = (body.dataset.states || "populated,empty,drag,problem").split(",");
  const labels = { populated: "Recents", empty: "First run", drag: "Drag over", problem: "Problem rows" };
  new URLSearchParams(location.hash.slice(1)).forEach((v, k) => (body.dataset[k] = v));
  new URLSearchParams(location.hash.slice(1)).forEach((v, k) => (body.dataset[k] = v));
  body.dataset.theme = body.dataset.theme || "light";
  body.dataset.state = body.dataset.state || states[0];
  body.dataset.size = body.dataset.size || "wide";

  const bar = document.createElement("div");
  bar.className = "harness";
  bar.innerHTML = [
    `<a href="index.html">All mockups</a><span class="sep"></span>`,
    ...states.map((s) => `<button data-set="state:${s}">${labels[s] || s}</button>`),
    `<span class="sep"></span>`,
    `<button data-set="theme:light">Light</button><button data-set="theme:dark">Dark</button>`,
    `<span class="sep"></span>`,
    `<button data-set="size:wide">Wide</button><button data-set="size:min">720px</button>`,
  ].join("");
  body.appendChild(bar);

  const sync = () => {
    bar.querySelectorAll("button").forEach((b) => {
      const [k, v] = b.dataset.set.split(":");
      b.setAttribute("aria-pressed", String(body.dataset[k] === v));
    });
    // Drag-over shows the populated screen under the overlay.
    const content = body.dataset.state === "drag" ? "populated" : body.dataset.state;
    document.querySelectorAll("[data-only]").forEach((el) => {
      el.hidden = !el.dataset.only.split(" ").includes(content);
    });
  };
  bar.addEventListener("click", (e) => {
    const b = e.target.closest("button");
    if (!b) return;
    const [k, v] = b.dataset.set.split(":");
    body.dataset[k] = v;
    sync();
  });
  sync();
})();
