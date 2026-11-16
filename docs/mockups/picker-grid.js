const $ = selector => document.querySelector(selector);
const picker = $('#picker');
const status = $('#preview-status');

const paths = {
  ore: 'm4 16 4-8 5 3 3-6 4 11-8 4Z', plate: 'M4 9h16l-2 8H6ZM4 9l3-3h13', rod: 'm5 19 14-14M8 19l11-11',
  ingot: 'M5 17l2-7h10l2 7ZM9 10l1-3h4l1 3', coil: 'M12 4c5 0 7 3 4 5s-8 1-8 4 5 2 5 5', gear: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8ZM12 3v3m0 12v3M3 12h3m12 0h3',
  bolt: 'M13 3 5 13h6l-1 8 8-10h-6Z', cube: 'm12 3 8 4v10l-8 4-8-4V7ZM4 7l8 4 8-4M12 11v10', drop: 'M12 3s6 6 6 11a6 6 0 0 1-12 0c0-5 6-11 6-11Z',
  supply: 'M12 4v12m-5-5 5 5 5-5M5 20h14', goal: 'M5 20V4h11l-2 4 2 4H5'
};
const g = (name, glyph, extra = {}) => ({ name, glyph, ...extra });
const R = (name, glyph, machine, time, inn, out) => g(name, glyph, { machine, time, in: inn, out });
const recipes = [
  R('Crude Oil', 'drop', 'Pumpjack', 1, [], [['Crude Oil', 10, 'drop']]),
  R('Water', 'drop', 'Offshore pump', 1, [], [['Water', 1200, 'drop']]),
  R('Petroleum Gas', 'drop', 'Oil refinery', 5, [['Crude Oil', 100, 'drop']], [['Petroleum Gas', 45, 'drop']]),
  R('Iron Ore', 'ore', 'Burner mining drill', 2, [], [['Iron Ore', 1, 'ore']]),
  R('Copper Ore', 'ore', 'Electric mining drill', 2, [], [['Copper Ore', 1, 'ore']]),
  R('Stone Brick', 'cube', 'Stone furnace', 3, [['Stone', 2, 'ore']], [['Stone Brick', 1, 'cube']]),
  R('Iron Ingot', 'ingot', 'Stone furnace', 3, [['Iron Ore', 1, 'ore']], [['Iron Ingot', 1, 'ingot']]),
  R('Copper Ingot', 'ingot', 'Stone furnace', 3, [['Copper Ore', 1, 'ore']], [['Copper Ingot', 1, 'ingot']]),
  R('Steel', 'ingot', 'Steel furnace', 8, [['Iron Ingot', 5, 'ingot']], [['Steel', 1, 'ingot']]),
  R('Plastic Bar', 'cube', 'Chemical plant', 1, [['Petroleum Gas', 20, 'drop'], ['Coal', 1, 'ore']], [['Plastic Bar', 2, 'cube']]),
  R('Sulfur', 'ore', 'Chemical plant', 1, [['Petroleum Gas', 30, 'drop'], ['Water', 30, 'drop']], [['Sulfur', 2, 'ore']]),
  R('Iron Plate', 'plate', 'Assembling machine 1', 6, [['Iron Ingot', 3, 'ingot']], [['Iron Plate', 2, 'plate']]),
  R('Iron Rod', 'rod', 'Assembling machine 1', 4, [['Iron Ingot', 1, 'ingot']], [['Iron Rod', 1, 'rod']]),
  R('Wire', 'coil', 'Assembling machine 1', 4, [['Copper Ingot', 1, 'ingot']], [['Wire', 2, 'coil']]),
  R('Screw', 'rod', 'Assembling machine 1', 6, [['Iron Rod', 1, 'rod']], [['Screw', 4, 'rod']]),
  R('Reinforced Iron Plate', 'plate', 'Assembling machine 2', 12, [['Iron Plate', 6, 'plate'], ['Screw', 12, 'rod']], [['Reinforced Iron Plate', 1, 'plate']]),
  R('Rotor', 'gear', 'Assembling machine 2', 15, [['Iron Rod', 5, 'rod'], ['Screw', 25, 'rod']], [['Rotor', 1, 'gear']]),
  R('Battery', 'bolt', 'Assembling machine 2', 3, [['Wire', 2, 'coil']], [['Battery', 1, 'bolt']])
];
const machines = [...new Set(recipes.map(r => r.machine))];
const machineGlyphs = Object.fromEntries(machines.map((m, i) => [m, ['gear', 'drop', 'cube', 'bolt', 'coil', 'ingot'][i % 6]]));
const glyphs = Object.keys(paths).slice(0, 10);
const itemNames = ['Iron Ore', 'Copper Ore', 'Limestone', 'Coal', 'Water', 'Crude Oil', 'Iron Ingot', 'Copper Ingot', 'Iron Plate', 'Iron Rod', 'Screw', 'Wire', 'Cable', 'Concrete', 'Steel Beam', 'Steel Pipe', 'Rotor', 'Stator', 'Battery', 'Computer', 'Plastic', 'Rubber', 'Fuel', 'Packaged Water'];
const items = itemNames.map((name, i) => g(name, glyphs[i % glyphs.length]));
const ports = [g('External supply', 'supply', { boundary: true }), g('Production goal', 'goal', { boundary: true })];

const scenarios = {
  recipe: { kind: 'recipe', title: 'Add node', context: '', action: 'Add recipe', search: 'Search recipes or machines' },
  'recipe-change': { kind: 'recipe', title: 'Change recipe', context: 'Iron Plate · Assembling machine 1', action: 'Change recipe', search: 'Search recipes or machines' },
  'recipe-port': { kind: 'recipe', title: 'Add node', context: 'Output: Iron Plate', action: 'Add recipe', search: 'Search recipes or machines', ports: true },
  'boundary-supply': { kind: 'boundary', title: 'External supply', action: 'Select', search: 'Search items', supply: true },
  'boundary-goal': { kind: 'boundary', title: 'Production goal', action: 'Select', search: 'Search items' }
};
const snaps = [30, 60, 120, 240, 480, 600];

let sc = scenarios.recipe;
let selected = null;
let machine = 'All';
let filterStyle = 'dropdown';
let rate = '';
let unlimited = false;

const svg = glyph => `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="${paths[glyph]}"/></svg>`;

function tile(entry, isSelected, onClick) {
  const el = document.createElement('button');
  el.type = 'button';
  el.className = 'tile';
  el.setAttribute('role', 'option');
  el.setAttribute('aria-selected', String(isSelected));
  el.title = entry.machine ? `${entry.name} · ${entry.machine}` : entry.name;
  el.innerHTML = `<span class="glyph">${svg(entry.glyph)}</span><span class="label"></span>`;
  el.querySelector('.label').textContent = entry.name;
  el.addEventListener('click', onClick);
  el.addEventListener('dblclick', choose);
  return el;
}

function chip(list) {
  return list.map(([name, amount, glyph]) => `<span class="chip">${amount}× ${svg(glyph)}${name}</span>`).join('');
}

function renderDetail() {
  const el = $('#detail');
  if (sc.kind === 'recipe') {
    el.classList.add('recipe-card');
    el.style.visibility = selected && !selected.boundary ? '' : 'hidden';
    if (!selected || selected.boundary) { el.innerHTML = '<div class="title"><strong>&nbsp;</strong></div>'; return; }
    const col = (label, list) => `<div class="col"><h5>${label}</h5><ul>${list.map(([name, amount, glyph]) =>
      `<li><span class="amount">${amount}×</span><span class="glyph">${svg(glyph)}</span><span class="name">${name}</span></li>`).join('')}</ul></div>`;
    el.innerHTML = `<div class="title"><strong></strong><span class="muted"></span></div>
      <div class="io">${col('Inputs', selected.in)}<span class="arrow" aria-hidden="true">→</span>${col('Outputs', selected.out)}</div>`;
    el.querySelector('strong').textContent = selected.name;
    el.querySelector('.muted').textContent = `${selected.machine} · ${selected.time} s per craft`;
    return;
  }
  el.classList.remove('recipe-card');
  el.style.visibility = '';
  const label = sc.supply ? 'Supply rate' : 'Goal rate';
  const item = selected
    ? `<span class="glyph">${svg(selected.glyph)}</span><span></span>`
    : '<span class="none">Choose an item</span>';
  el.innerHTML = `<div class="rate"><div class="item">${item}</div>
    <div class="unlimited" ${sc.supply ? '' : 'hidden'}><label for="unl">Unlimited</label><label class="switch"><input id="unl" type="checkbox" role="switch"><span aria-hidden="true"></span><span class="switch-value">Off</span></label></div>
    <div class="range-control"><div class="slider-track"><input id="range" type="range" min="0" max="600" step="1" value="0" aria-label="${label}"><div class="snap-points" aria-label="${label} presets"></div></div>
    <div class="range-number"><input id="rate" type="number" min="0" max="600" step="any" aria-label="${label} value" placeholder="0"><span>/ min</span></div></div>
    <div class="error" id="err"></div></div>`;
  if (selected) el.querySelector('.item span:last-child').textContent = selected.name;
  const range = $('#range'), rateInput = $('#rate'), unl = $('#unl'), control = $('.range-control');
  const buttons = snaps.map(v => {
    const b = document.createElement('button');
    b.type = 'button';
    b.dataset.value = v;
    b.textContent = v;
    b.style.setProperty('--position', v / 600);
    b.addEventListener('click', () => setRate(v));
    $('.snap-points').append(b);
    return b;
  });
  function setRate(v) {
    rate = String(v);
    rateInput.value = rate;
    range.value = v;
    refresh();
    validate();
  }
  function refresh() {
    const v = Number(rate) || 0;
    control.style.setProperty('--progress', Math.min(1, v / 600));
    buttons.forEach(b => b.setAttribute('aria-pressed', String(Number(b.dataset.value) === v)));
    const off = unlimited || !selected;
    range.disabled = rateInput.disabled = off;
    buttons.forEach(b => { b.disabled = off; });
  }
  unl.checked = unlimited;
  rateInput.value = unlimited ? '' : rate;
  range.value = Number(rate) || 0;
  unl.addEventListener('change', () => { unlimited = unl.checked; unl.parentElement.querySelector('.switch-value').textContent = unlimited ? 'On' : 'Off'; refresh(); validate(); });
  range.addEventListener('input', () => { rate = range.value; rateInput.value = rate; refresh(); validate(); });
  rateInput.addEventListener('input', () => { rate = rateInput.value; range.value = Number(rate) || 0; refresh(); validate(); });
  refresh();
  validate();
}

function validate() {
  const err = $('#err');
  if (err) err.textContent = unlimited || rate === '' || (Number(rate) > 0) ? '' : 'Enter a rate above zero.';
  updateAction();
}

function updateAction() {
  let ok = Boolean(selected);
  if (sc.kind === 'boundary') ok = ok && (unlimited || Number(rate) > 0);
  $('#choose').disabled = !ok;
  $('#choose').textContent = selected?.boundary ? `Add ${selected.name.toLowerCase()}` : sc.action;
}

function render() {
  $('#search').placeholder = sc.search;
  $('#picker-title').textContent = sc.title;
  $('#picker-context').textContent = sc.context ?? '';

  const terms = $('#search').value.toLowerCase().split(' ').filter(Boolean);
  const match = (...texts) => terms.every(t => texts.some(x => x.toLowerCase().includes(t)));
  const list = sc.kind === 'recipe'
    ? recipes.filter(r => match(r.name, r.machine) && (machine === 'All' || r.machine === machine))
    : items.filter(i => match(i.name));
  const bounds = sc.ports && machine === 'All' ? ports.filter(p => match(p.name)) : [];
  if (!list.includes(selected) && !bounds.includes(selected)) selected = null;

  const grid = $('#grid');
  const boundaryTiles = bounds.map(p => tile(p, p === selected, () => { selected = p; render(); }));
  if (sc.kind === 'recipe' && machine === 'All') {
    const nodes = [...boundaryTiles];
    for (const m of machines) {
      const part = list.filter(r => r.machine === m);
      if (!part.length) continue;
      const h = document.createElement('div');
      h.className = 'group';
      h.textContent = m;
      nodes.push(h, ...part.map(r => tile(r, r === selected, () => { selected = r; render(); })));
    }
    grid.replaceChildren(...nodes);
  } else {
    grid.replaceChildren(...boundaryTiles, ...list.map(r => tile(r, r === selected, () => { selected = r; render(); })));
  }
  $('#empty').hidden = list.length + bounds.length > 0;
  renderDetail();
  updateAction();
}

function renderMachines() {
  const on = sc.kind === 'recipe';
  $('#machine-select').hidden = !(on && filterStyle === 'dropdown');
  $('#kinds').hidden = !(on && filterStyle === 'icons');
  $('#rail').hidden = !(on && filterStyle === 'rail');
  const names = ['All', ...machines];
  const pick = m => { machine = m; renderMachines(); render(); };
  const select = $('#machine-select');
  select.replaceChildren(...names.map(m => new Option(m === 'All' ? 'All machines' : m, m)));
  select.value = machine;
  select.onchange = () => pick(select.value);
  const button = (m, content) => {
    const b = document.createElement('button');
    b.type = 'button';
    b.setAttribute('role', 'radio');
    b.setAttribute('aria-checked', String(m === machine));
    b.title = m;
    b.innerHTML = content;
    b.addEventListener('click', () => pick(m));
    return b;
  };
  $('#rail').replaceChildren(...names.map(m => { const b = button(m, ''); b.textContent = m; return b; }));
  $('#kinds').replaceChildren(...names.map(m => button(m, m === 'All' ? 'All' : svg(machineGlyphs[m]))));
}

function choose() {
  if ($('#choose').disabled) return;
  const extra = sc.kind === 'boundary' ? (unlimited ? ' (unlimited)' : ` at ${rate}/min`) : '';
  status.textContent = `Preview: would use "${selected.name}"${extra}. Nothing changed.`;
  picker.hidden = true;
}

function open() {
  document.documentElement.dataset.theme = $('#theme').value;
  sc = scenarios[$('#scenario').value];
  $('#search').value = '';
  selected = null; machine = 'All'; rate = ''; unlimited = false;
  picker.hidden = false;
  renderMachines();
  renderDetail();
  render();
  $('#search').focus();
}

$('#search').addEventListener('input', render);
$('#clear').addEventListener('click', () => { $('#search').value = ''; render(); $('#search').focus(); });
$('#choose').addEventListener('click', choose);
$('#cancel').addEventListener('click', () => { picker.hidden = true; status.textContent = 'Cancelled. Nothing changed.'; });
$('#close-picker').addEventListener('click', () => { picker.hidden = true; status.textContent = 'Closed. Nothing changed.'; });
$('#open-picker').addEventListener('click', open);
$('#scenario').addEventListener('change', open);
$('#filter-style').addEventListener('change', () => { filterStyle = $('#filter-style').value; machine = 'All'; renderMachines(); render(); });
$('#theme').addEventListener('change', () => { document.documentElement.dataset.theme = $('#theme').value; });
document.addEventListener('keydown', event => { if (event.key === 'Escape' && !picker.hidden) picker.hidden = true; });
open();
