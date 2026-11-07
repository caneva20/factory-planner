// Editor mockup helpers: icon sprite, window shell and the sample graphs.
(function () {
  const sprite = `
  <svg width="0" height="0" style="position:absolute" aria-hidden="true"><defs>
    <symbol id="e-home" viewBox="0 0 24 24"><path d="M4 11l8-7 8 7v8a1 1 0 0 1-1 1h-4v-6H9v6H5a1 1 0 0 1-1-1z"/></symbol>
    <symbol id="e-plans" viewBox="0 0 24 24"><path d="M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2z"/><path d="M9 4v14M15 6v14"/></symbol>
    <symbol id="e-trash" viewBox="0 0 24 24"><path d="M4 7h16M10 7V4h4v3M6 7l1 13h10l1-13M10 11v6M14 11v6"/></symbol>
    <symbol id="e-factory" viewBox="0 0 24 24"><path d="M4 7h9M17 7h3M4 17h3M11 17h9M4 12h3M11 12h9"/><circle cx="15" cy="7" r="2"/><circle cx="9" cy="17" r="2"/></symbol>
    <symbol id="e-doc" viewBox="0 0 24 24"><path d="M6 3h8l4 4v14H6z"/><path d="M14 3v4h4M9 12h6M9 16h6"/></symbol>
    <symbol id="e-plus" viewBox="0 0 24 24"><path d="M12 5v14M5 12h14"/></symbol>
    <symbol id="e-minus" viewBox="0 0 24 24"><path d="M5 12h14"/></symbol>
    <symbol id="e-fit" viewBox="0 0 24 24"><path d="M4 9V5h4M20 9V5h-4M4 15v4h4M20 15v4h-4"/><rect x="9" y="9" width="6" height="6" rx="1"/></symbol>
    <symbol id="e-grid" viewBox="0 0 24 24"><path d="M4 4h16v16H4zM4 12h16M12 4v16"/></symbol>
    <symbol id="e-warn" viewBox="0 0 24 24"><path d="M12 4l9 16H3z"/><path d="M12 10v4M12 17v.01"/></symbol>
    <symbol id="e-plan" viewBox="0 0 24 24"><rect x="3" y="4" width="7" height="6" rx="1.5"/><rect x="14" y="14" width="7" height="6" rx="1.5"/><path d="M10 7h3a3 3 0 0 1 3 3v4"/></symbol>
    <symbol id="e-chev" viewBox="0 0 24 24"><path d="M7 10l5 5 5-5"/></symbol>
    <symbol id="e-check" viewBox="0 0 24 24"><path d="M5 12.5l4.5 4.5L19 7.5"/></symbol>
    <symbol id="e-rotate" viewBox="0 0 24 24"><path d="M20 12a8 8 0 1 1-2.5-5.8M20 4v5h-5"/></symbol>
    <symbol id="m-miner" viewBox="0 0 24 24"><path d="M12 3v8M7 11h10l-5 10z"/><path d="M5 6l3 2M19 6l-3 2"/></symbol>
    <symbol id="m-smelter" viewBox="0 0 24 24"><path d="M12 3c1 4 5 5 5 10a5 5 0 0 1-10 0c0-2 1-3 2-4 0 2 1 3 2 3 0-3-1-5 1-9z"/></symbol>
    <symbol id="m-press" viewBox="0 0 24 24"><path d="M5 4h14M12 4v9M7 13h10v3H7zM5 20h14"/></symbol>
    <symbol id="m-kiln" viewBox="0 0 24 24"><path d="M4 20V10a8 8 0 0 1 16 0v10zM9 20v-5a3 3 0 0 1 6 0v5"/></symbol>
  </defs></svg>`;
  document.body.insertAdjacentHTML("afterbegin", sprite);

  const eic = (n) => `<svg class="i" aria-hidden="true"><use href="#e-${n}"/></svg>`;
  const mic = (n) => `<svg class="i" aria-hidden="true"><use href="#m-${n}"/></svg>`;

  function shell({ active = "plans", panel = "", canvas = "", crumb = "Test 1 - Renamed › Sample Game › <b>supoer ultra mega long factory plan</b>" }) {
    const rail = [["plans", "Plans"], ["trash", "Trash"], ["factory", "Factory Settings"], ["doc", "Plan Settings"]]
      .map(([ic, t]) => `<button title="${t}" aria-label="${t}"${ic === active ? " aria-current=\"page\"" : ""}>${eic(ic)}</button>`)
      .join("");
    return `
    <div class="titlebar">
      <span class="home-ic">${eic("home")}</span>
      <div class="menu"><span>File</span><span>View</span><span>Options</span><span>Help</span></div>
      <div class="crumb">${crumb}</div>
      <div class="ctl"><span>—</span><span>☐</span><span>✕</span></div>
    </div>
    <div class="editor-body">
      <nav class="rail">${rail}</nav>
      ${panel}
      <div class="canvas">${canvas}</div>
    </div>`;
  }

  const item = (p) => (p.k ? `<i class="it" data-k="${p.k}"></i>` : "");
  const rate = (p) => (p.r != null ? `<span class="rate${p.short ? " short" : ""}">${p.r}<small>/min</small></span>` : `<span class="none">—</span>`);
  const num = (p) => (p.r != null ? `<span class="rate${p.short ? " short" : ""}">${p.r}</span>` : "");

  // Wire between two anchors [x, y, dir]. dir is the side the port faces: l, r, u or d.
  const V = { l: [-1, 0], r: [1, 0], u: [0, -1], d: [0, 1] };
  function wire(a, b, label) {
    const d = Math.max(40, Math.hypot(b[0] - a[0], b[1] - a[1]) / 2.2);
    const c1 = [a[0] + V[a[2]][0] * d, a[1] + V[a[2]][1] * d];
    const c2 = [b[0] + V[b[2]][0] * d, b[1] + V[b[2]][1] * d];
    const mx = (a[0] + 3 * c1[0] + 3 * c2[0] + b[0]) / 8, my = (a[1] + 3 * c1[1] + 3 * c2[1] + b[1]) / 8;
    const chip = label ? `<g class="chip"><rect x="${mx - 25}" y="${my - 9}" width="50" height="18" rx="9"/><text x="${mx}" y="${my}">${label}</text></g>` : "";
    return `<path class="w" d="M${a[0]} ${a[1]}C${c1[0]} ${c1[1]} ${c2[0]} ${c2[1]} ${b[0]} ${b[1]}"/>${chip}`;
  }

  // Row-style node, used by the older mockups.
  const rowsGraph = (() => {
    const D = {
      miner: { name: "Miner", n: "×1", ins: [], outs: [{ k: "ore", r: 60 }] },
      smelter: { name: "Smelter", n: "×2", ins: [{ k: "ore", r: 60 }], outs: [{ k: "ingot", r: 60 }] },
      press: { name: "Press", n: "×1", ins: [{ k: "ingot", r: 60 }, { k: "binder", r: 15, free: true, short: true }], outs: [{ k: "plate", r: 30 }] },
      empty: { name: "New node", empty: true, ins: [{ free: true }], outs: [{ free: true }] },
    };
    const pos = { miner: [20, 70], smelter: [280, 40], press: [540, 80], empty: [300, 250] };
    const node = (d, x, y) => {
      const n = Math.max(d.ins.length, d.outs.length, 1);
      const body = Array.from({ length: n }, (_, i) => {
        const a = d.ins[i], b = d.outs[i];
        const l = a ? `<div class="c"><span class="port${a.free ? " free" : ""}"></span>${item(a)}${rate(a)}</div>` : `<div class="c"></div>`;
        const r = b ? `<div class="c o">${rate(b)}${item(b)}<span class="port o${b.free ? " free" : ""}"></span></div>` : `<div class="c o"></div>`;
        return `<div class="row">${l}${r}</div>`;
      }).join("");
      return {
        html: `<div class="nA${d.empty ? " empty" : ""}" style="left:${x}px;top:${y}px"><div class="hd">${d.name}${d.n ? `<small>${d.n}</small>` : ""}</div><div class="bd">${body}</div></div>`,
        i: (k) => [x, y + 47 + 24 * k, "l"],
        o: (k) => [x + 176, y + 47 + 24 * k, "r"],
      };
    };
    return () => {
      const N = {};
      let html = "";
      for (const id of Object.keys(D)) { N[id] = node(D[id], ...pos[id]); html += N[id].html; }
      const wires = wire(N.miner.o(0), N.smelter.i(0), "60/min") + wire(N.smelter.o(0), N.press.i(0), "60/min");
      return `<div class="world"><svg class="wires">${wires}</svg>${html}</div>`;
    };
  })();

  // Machine node, game-panel style: name header, item slots flanking the machine slot, count and group output in a footer.
  // Horizontal nodes put ports on the left and right, vertical nodes on the top and bottom.
  // Clicking the machine slot picks the machine and recipe together. Group output is count × per-machine rate.
  const HUE = { ore: 45, ingot: 245, plate: 165, binder: 325 };
  const M = {
    miner: { m: "miner", name: "Miner", rate: 60, count: 1, ins: [], outs: [{ k: "ore", r: 60 }] },
    smelter: { m: "smelter", name: "Smelter", rate: 60, count: 2, ins: [{ k: "ore", r: 60 }], outs: [{ k: "ingot", r: 60 }] },
    press: { m: "press", name: "Press", rate: 30, count: 1.5, sel: true, ins: [{ k: "ingot", r: 60 }, { k: "binder", r: 15, free: true, short: true }], outs: [{ k: "plate", r: 30 }] },
    empty: { empty: true, ins: [{ free: true }], outs: [{ free: true }] },
  };
  const ZOOM = 1, SLOT = 28, GAP = 3, HEAD = 18, FOOT = 18, HW = 140, HBODY = 64, VW = 104, VROW = 36, VMID = 60;
  const HH = 2 + HEAD + HBODY + FOOT, VH = 2 + HEAD + VROW + VMID + VROW + FOOT;
  const span = (n) => n * SLOT + (n - 1) * GAP;

  const slot = (p) => `<div class="slot${p.k ? "" : " vacant"}">${item(p)}${p.r != null ? `<b class="n${p.short ? " short" : ""}">${p.r}</b>` : ""}</div>`;
  const machine = (d) => d.empty
    ? `<button class="gm vacant" title="Select machine and recipe">${eic("plus")}</button>`
    : `<button class="gm" title="Change machine and recipe">${mic(d.m)}</button>`;
  const head = (d) => `<div class="gh">${d.empty ? "No machine" : d.name}</div>`;
  const foot = (d) => d.empty
    ? `<div class="gf"><span class="gv">—</span><span class="gv">—</span></div>`
    : `<div class="gf"><label class="gv" title="Machine count"><small>×</small>${d.count}</label><label class="gv" title="Group output">${d.rate}<small>/min</small></label></div>`;
  const nub = (p, side, at) => `<span class="nub ${side}${p.free ? " free" : ""}" style="${side === "l" || side === "r" ? "top" : "left"}:${at}px"></span>`;

  function machineNode(d, x, y, o) {
    const cls = `gp ${o}${d.empty ? " empty" : ""}${d.sel ? " sel" : ""}`;
    if (o === "h") {
      const cy = (n, k) => 1 + HEAD + (HBODY - span(n)) / 2 + SLOT / 2 + (SLOT + GAP) * k;
      const col = (list) => `<div class="gs">${list.map(slot).join("")}</div>`;
      const nubs = d.ins.map((p, k) => nub(p, "l", cy(d.ins.length, k))).join("") + d.outs.map((p, k) => nub(p, "r", cy(d.outs.length, k))).join("");
      return {
        html: `<div class="${cls}" style="left:${x}px;top:${y}px;width:${HW}px;height:${HH}px">${head(d)}<div class="gb">${col(d.ins)}${machine(d)}${col(d.outs)}</div>${foot(d)}${nubs}</div>`,
        i: (k) => [x, y + cy(d.ins.length, k), "l"],
        o: (k) => [x + HW, y + cy(d.outs.length, k), "r"],
      };
    }
    const cx = (n, k) => (VW - span(n)) / 2 + SLOT / 2 + (SLOT + GAP) * k;
    const row = (list) => `<div class="gs row">${list.map(slot).join("")}</div>`;
    const nubs = d.ins.map((p, k) => nub(p, "u", cx(d.ins.length, k))).join("") + d.outs.map((p, k) => nub(p, "d", cx(d.outs.length, k))).join("");
    return {
      html: `<div class="${cls}" style="left:${x}px;top:${y}px;width:${VW}px;height:${VH}px">${row(d.ins)}<div class="gc">${head(d)}<div class="gmw">${machine(d)}</div>${foot(d)}</div>${row(d.outs)}${nubs}</div>`,
      i: (k) => [x + cx(d.ins.length, k), y, "u"],
      o: (k) => [x + cx(d.outs.length, k), y + VH, "d"],
    };
  }

  // Belt: dark underlay, item-colored core and a direction arrow at the midpoint.
  function belt(a, b, k) {
    const d = Math.max(36, Math.hypot(b[0] - a[0], b[1] - a[1]) / 2.4);
    const c1 = [a[0] + V[a[2]][0] * d, a[1] + V[a[2]][1] * d];
    const c2 = [b[0] + V[b[2]][0] * d, b[1] + V[b[2]][1] * d];
    const mx = (a[0] + 3 * c1[0] + 3 * c2[0] + b[0]) / 8, my = (a[1] + 3 * c1[1] + 3 * c2[1] + b[1]) / 8;
    const tx = 0.75 * (c1[0] - a[0]) + 1.5 * (c2[0] - c1[0]) + 0.75 * (b[0] - c2[0]);
    const ty = 0.75 * (c1[1] - a[1]) + 1.5 * (c2[1] - c1[1]) + 0.75 * (b[1] - c2[1]);
    const deg = Math.atan2(ty, tx) * 180 / Math.PI;
    const p = `M${a[0]} ${a[1]}C${c1[0]} ${c1[1]} ${c2[0]} ${c2[1]} ${b[0]} ${b[1]}`;
    const col = `oklch(0.72 0.13 ${HUE[k]})`;
    return `<path class="bu" d="${p}"/><path class="bc" style="stroke:${col}" d="${p}"/><path class="ba" style="fill:${col}" transform="translate(${mx} ${my}) rotate(${deg})" d="M-5 -5.5L5 0L-5 5.5z"/>`;
  }

  // layout: horizontal, vertical or mixed.
  const LAYOUTS = {
    horizontal: { o: { miner: "h", smelter: "h", press: "h", empty: "h" }, pos: { miner: [20, 40], smelter: [240, 100], press: [460, 40], empty: [240, 260] } },
    vertical: { o: { miner: "v", smelter: "v", press: "v", empty: "v" }, pos: { miner: [30, 10], smelter: [190, 230], press: [350, 450], empty: [520, 10] } },
    mixed: { o: { miner: "h", smelter: "v", press: "h", empty: "h" }, pos: { miner: [20, 20], smelter: [250, 150], press: [440, 400], empty: [20, 260] } },
  };

  function machineGraph(layout) {
    const L = LAYOUTS[layout];
    const N = {};
    let html = "";
    for (const id of Object.keys(M)) { N[id] = machineNode(M[id], ...L.pos[id], L.o[id]); html += N[id].html; }
    const wires = belt(N.miner.o(0), N.smelter.i(0), "ore") + belt(N.smelter.o(0), N.press.i(0), "ingot");
    return `<div class="world" style="left:0;top:0;width:1000px;height:760px;zoom:${ZOOM}"><svg class="wires">${wires}</svg>${html}</div>`;
  }

  // Replace harness button text after shared.js builds it.
  function labels(map) {
    document.querySelectorAll('.harness [data-set^="state:"]').forEach((b) => {
      const id = b.dataset.set.slice(6);
      if (map[id]) b.textContent = map[id];
    });
  }

  // shared.js applies data-only before the page script adds its content, so re-run it.
  function mount(win, html) {
    win.innerHTML = html;
    document.querySelector('.harness [aria-pressed="true"][data-set^="state:"]').click();
  }

  window.Editor = { ZOOM, eic, mic, shell, graph: rowsGraph, machineGraph, labels, mount };
})();
