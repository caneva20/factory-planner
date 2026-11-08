/* Standalone appearance study. Geometry mirrors NodeLayout; no workspace persistence. */
(() => {
  const $ = (selector) => document.querySelector(selector);
  const canvas = $('#canvas'), world = $('#world'), nodesElement = $('#nodes');
  const colours = { ore: '#c69f78', ingot: '#a6c3d9', plate: '#92c8b3', binder: '#dab776' };
  const itemNames = { ore: 'Iron ore', ingot: 'Iron ingot', plate: 'Iron plate', binder: 'Binder' };
  const drawings = {
    ore: '<path fill="#705e50" d="m7 43 5-24 19-9 20 10 6 26-21 9z"/><path fill="#b69878" d="m12 19 19-9 8 19-20 8z"/><path fill="#927b66" d="m39 29 12-9 6 26-21 9z"/><path fill="#d0b595" d="m19 37 20-8-3 26-29-12z"/><path fill="#e1cbb0" d="m20 21 9-5 4 8-9 5zm19 18 7-4 4 9-8 4z"/>',
    ingot: '<path fill="#607c8e" d="m7 36 10-17 31-4 10 17-8 15-33 5z"/><path fill="#d4e4ec" d="m17 19 31-4 10 17-33 6z"/><path fill="#8eafc3" d="m25 38 33-6-8 15-33 5z"/><path fill="#abc8d9" d="m7 36 10-17 8 19-8 14z"/><path stroke="#f3f9fc" stroke-width="2" d="m19 21 27-4"/>',
    plate: '<path fill="#466f62" d="m6 35 35-15 17 11v10L24 56 6 45z"/><path fill="#83b7a4" d="m6 35 35-15 17 11-34 15z"/><path stroke="#c5e5d7" stroke-width="2" d="m12 35 28-12 11 7"/><path stroke="#2b5145" stroke-width="2" d="m24 46 34-15M24 51l34-15"/>',
    binder: '<path fill="#695635" d="M19 17h26l7 36H12z"/><path fill="#b79456" d="M20 13h24v8H20zM19 23h26l4 28H15z"/><path fill="#e3c382" d="M25 25h8l-3 24h-9z"/><path fill="#826b44" d="M20 13l5-5h15l4 5z"/>',
    miner: '<path fill="#566c78" d="M9 12h46v10H9zM14 22h8v29h-8zm28 0h8v29h-8z"/><path fill="#a6bcc6" d="M8 9h48v7H8zM11 51h43v7H11z"/><path fill="#c29e5e" d="M26 17h13v21H26z"/><path fill="#ced9df" d="m23 34 19-5-2 7-15 6zm2 10 15-5-7 16z"/><path fill="#233640" d="M13 18h7v5h-7zm31 0h7v5h-7z"/>',
    furnace: '<path fill="#52616b" d="M10 13h44v44H10z"/><path fill="#9baab2" d="M8 10h48v7H8zM9 53h46v6H9z"/><path fill="#74838b" d="M15 17h34v34H15z"/><path fill="#141e26" d="M20 24h24v24H20z"/><path fill="#bb7137" d="M22 45V33l5-5 5 8 4-12 6 9v12z"/><path fill="#f5bd62" d="m27 45 2-8 5 4 3-6 3 10z"/><path stroke="#c5d0d4" stroke-width="2" d="M18 20h28"/><path fill="#28363e" d="M13 5h8v5h-8zm30 0h8v5h-8z"/>',
    press: '<path fill="#68796f" d="M9 12h46v11H9zM12 23h9v30h-9zm31 0h9v30h-9z"/><path fill="#a0b9ac" d="M7 9h50v8H7zM8 52h48v8H8z"/><path fill="#d1b97c" d="M27 23h11v15H27z"/><path fill="#8ba99a" d="M22 36h22v8H22z"/><path fill="#d3e2d9" d="M22 36h22v3H22z"/><path fill="#293d34" d="M23 47h20v5H23z"/>',
  };
  const art = (key) => `<svg class="art" viewBox="0 0 64 64" aria-hidden="true">${drawings[key]}</svg>`;
  const recipes = {
    miner: [{ name: 'Iron ore', rate: 60 }, { name: 'Rich iron ore', rate: 90 }],
    furnace: [{ name: 'Iron ingot', rate: 30 }, { name: 'Refined iron', rate: 45 }],
    press: [{ name: 'Iron plate', rate: 30, binderRate: 7.5 }, { name: 'Heavy plate', rate: 15, binderRate: 3.75 }],
  };
  const nodes = [
    { id: 'miner', machine: 'miner', name: 'Miner', x: 50, y: 150, count: 1, recipe: 0, inputs: [], outputs: ['ore'] },
    { id: 'furnace', machine: 'furnace', name: 'Electric furnace', x: 600, y: 150, count: 2, recipe: 0, inputs: ['ore'], outputs: ['ingot'] },
    { id: 'press', machine: 'press', name: 'Forming press', x: 1150, y: 150, count: 2, recipe: 0, inputs: ['ingot', 'binder'], outputs: ['plate'] },
  ];
  let selected = 'furnace', pending = null;
  let connections = [['miner:o:0', 'furnace:i:0'], ['furnace:o:0', 'press:i:0']];
  let scale = 1, offset = { x: 0, y: 0 };
  const anchors = new Map();
  // Match .NET's midpoint-to-even rounding for independent port-bank snapping.
  const snap = (value) => { const n = value / 25, floor = Math.floor(n); return (n - floor === .5 ? floor + floor % 2 : Math.round(n)) * 25; };
  function geometry(node) {
    const count = Math.max(node.inputs.length, node.outputs.length);
    const body = { x: 100, y: 0, width: 225, height: Math.max(count === 2 ? 225 : 200, count * 75 + 25) };
    return { body, width: 425, height: body.height };
  }
  function port(node, key, index, input, geometry) {
    const { body, width } = geometry;
    const count = input ? node.inputs.length : node.outputs.length;
    const side = input ? 'left' : 'right';
    const x = input ? 0 : width - 125;
    const y = snap((body.height - (count - 1) * 75 - 50) / 2) + index * 75;
    const id = `${node.id}:${input ? 'i' : 'o'}:${index}`;
    anchors.set(id, { x: node.x + x + (input ? 0 : 125), y: node.y + y + 25, vector: input ? [-1, 0] : [1, 0], key, input });
    const recipe = recipes[node.machine][node.recipe];
    const rate = Number(((key === 'binder' ? recipe.binderRate : recipe.rate) * node.count).toFixed(2));
    const connected = connections.some(pair => pair.includes(id));
    return `<button class="port ${side}${connected ? '' : ' unconnected'}${pending === id ? ' pending' : ''}" data-port="${id}" title="${input ? 'Input' : 'Output'}: ${itemNames[key]}, ${connected ? 'connected' : 'unconnected'}" aria-label="${node.name} ${input ? 'input' : 'output'} ${itemNames[key]}, ${connected ? 'connected' : 'unconnected'}" aria-pressed="${pending === id}" style="left:${x}px;top:${y}px;width:125px;height:50px;--item:${colours[key]}">${art(key)}<span class="port-copy"><span class="item-name">${itemNames[key]}</span><span class="rate">${rate}<small>/ min</small></span></span></button>`;
  }
  function render() {
    anchors.clear();
    nodesElement.innerHTML = nodes.map(node => {
      const g = geometry(node), b = g.body, recipe = recipes[node.machine][node.recipe];
      const ports = node.inputs.map((key, i) => port(node, key, i, true, g)).join('') + node.outputs.map((key, i) => port(node, key, i, false, g)).join('');
      return `<article class="node${selected === node.id ? ' selected' : ''}" data-node="${node.id}" style="left:${node.x}px;top:${node.y}px;width:${g.width}px;height:${g.height}px">${ports}<div class="housing" style="left:${b.x}px;top:${b.y}px;width:${b.width}px;height:${b.height}px"><div class="node-title"><span>${node.name}</span></div><div class="machine-bay"><button class="machine-picker" data-recipe="${node.id}" aria-label="Choose ${node.name} recipe">${art(node.machine)}</button><div class="recipe-copy"><strong>${recipe.name}</strong><span>${recipe.rate} / min per machine</span></div></div><div class="node-fields"><label class="count-field"><span>×</span><input type="number" min="0.1" max="999" step="0.1" value="${node.count}" data-count="${node.id}" aria-label="${node.name} count"></label><div class="output-field" role="status" aria-label="${node.name} total output"><span>${Number((recipe.rate * node.count).toFixed(2))}</span><small>/ min</small></div></div></div></article>`;
    }).join('');
    drawWires();
  }
  function drawWires() {
    $('#wires').innerHTML = connections.map(([from, to]) => {
      const a = anchors.get(from), b = anchors.get(to), distance = Math.max(80, Math.hypot(a.x - b.x, a.y - b.y) / 2);
      const path = `M ${a.x} ${a.y} C ${a.x + a.vector[0] * distance} ${a.y + a.vector[1] * distance}, ${b.x + b.vector[0] * distance} ${b.y + b.vector[1] * distance}, ${b.x} ${b.y}`;
      return `<path class="wire-shadow" d="${path}"/><path class="wire-core" d="${path}" stroke="${colours[a.key]}"/><path class="wire" d="${path}" stroke="${colours[a.key]}"/>`;
    }).join('');
  }
  function transform() { world.style.transform = `translate(${offset.x}px, ${offset.y}px) scale(${scale})`; $('#zoom-label').textContent = `${Math.round(scale * 100)}%`; }
  function fit() { scale = Math.min(1, (canvas.clientWidth - 70) / 1625, (canvas.clientHeight - 120) / 420); offset = { x: (canvas.clientWidth - 1625 * scale) / 2, y: (canvas.clientHeight - 500 * scale) / 2 }; transform(); }
  function zoom(factor, x = canvas.clientWidth / 2, y = canvas.clientHeight / 2) { const next = Math.max(.3, Math.min(1.6, scale * factor)); offset = { x: x - (x - offset.x) * next / scale, y: y - (y - offset.y) * next / scale }; scale = next; transform(); }
  nodesElement.addEventListener('click', event => {
    const article = event.target.closest('[data-node]');
    if (!article) return;
    selected = article.dataset.node;
    nodesElement.querySelectorAll('.node').forEach(element => element.classList.toggle('selected', element.dataset.node === selected));
    const portButton = event.target.closest('[data-port]');
    if (portButton) {
      const id = portButton.dataset.port, anchor = anchors.get(id);
      if (pending && pending !== id && anchors.get(pending).input !== anchor.input && anchors.get(pending).key === anchor.key) {
        const from = anchor.input ? pending : id, to = anchor.input ? id : pending;
        connections = connections.filter(pair => pair[1] !== to); connections.push([from, to]); pending = null;
        $('#status').textContent = 'Ports connected.';
      } else { pending = pending === id ? null : id; $('#status').textContent = pending ? 'Choose an opposite port with the same item. Escape cancels.' : 'Connection cancelled.'; }
      render();
    }
    const recipeButton = event.target.closest('[data-recipe]');
    if (recipeButton) {
      const node = nodes.find(n => n.id === selected);
      $('#recipe-machine').textContent = node.name;
      $('#recipe-options').innerHTML = recipes[node.machine].map((recipe, index) => `<button value="${index}">${recipe.name}<small>${recipe.rate} / min per machine</small></button>`).join('');
      $('#recipe-dialog').showModal();
    }
  });
  nodesElement.addEventListener('change', event => {
    if (!event.target.matches('[data-count]')) return;
    const node = nodes.find(n => n.id === event.target.dataset.count), value = Number(event.target.value);
    if (Number.isFinite(value) && value >= .1 && value <= 999) node.count = value;
    render();
  });
  $('#recipe-dialog').addEventListener('close', event => {
    const value = event.target.returnValue;
    if (value !== 'cancel' && value !== '') { nodes.find(n => n.id === selected).recipe = Number(value); render(); }
  });
  $('#theme').onclick = () => { $('#theme').setAttribute('aria-pressed', String(document.body.classList.toggle('light'))); };
  $('#grid').onclick = () => { $('#grid').setAttribute('aria-pressed', String(!canvas.classList.toggle('no-grid'))); };
  $('#zoom-in').onclick = () => zoom(1.15); $('#zoom-out').onclick = () => zoom(1 / 1.15);
  $('#fit').onclick = fit; $('#reset').onclick = fit;
  canvas.addEventListener('wheel', event => { if (event.target.closest('.zoom-controls')) return; event.preventDefault(); const rect = canvas.getBoundingClientRect(); zoom(event.deltaY < 0 ? 1.08 : 1 / 1.08, event.clientX - rect.left, event.clientY - rect.top); }, { passive: false });
  let drag = null;
  canvas.addEventListener('pointerdown', event => { if (event.target.closest('.node, button, input') || event.button !== 0) return; drag = { x: event.clientX - offset.x, y: event.clientY - offset.y }; canvas.setPointerCapture(event.pointerId); canvas.style.cursor = 'grabbing'; });
  canvas.addEventListener('pointermove', event => { if (!drag) return; offset = { x: event.clientX - drag.x, y: event.clientY - drag.y }; transform(); });
  const stopDrag = () => { drag = null; canvas.style.cursor = ''; };
  canvas.addEventListener('pointerup', stopDrag); canvas.addEventListener('pointercancel', stopDrag);
  document.addEventListener('keydown', event => { if (event.key === 'Escape' && pending) { pending = null; render(); $('#status').textContent = 'Connection cancelled.'; } });
  window.addEventListener('resize', fit);
  render(); fit();
})();
