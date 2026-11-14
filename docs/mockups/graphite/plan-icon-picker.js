const $ = selector => document.querySelector(selector);
const dialog = $('#picker-dialog');
const status = $('#preview-status');
const list = $('#choices');

const paths = {
  Default: 'M4 5h16v14H4ZM4 10h16M9 10v9',
  ore: 'm4 16 4-8 5 3 3-6 4 11-8 4Z',
  plate: 'M4 9h16l-2 8H6ZM4 9l3-3h13',
  rod: 'm5 19 14-14M8 19l11-11',
  ingot: 'M5 17l2-7h10l2 7ZM9 10l1-3h4l1 3',
  coil: 'M12 4c5 0 7 3 4 5s-8 1-8 4 5 2 5 5M12 4c-5 0-6 3-3 5',
  gear: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8ZM12 3v3m0 12v3M3 12h3m12 0h3M6 6l2 2m8 8 2 2M18 6l-2 2M8 16l-2 2',
  bolt: 'M13 3 5 13h6l-1 8 8-10h-6Z',
  drop: 'M12 3s6 6 6 11a6 6 0 0 1-12 0c0-5 6-11 6-11Z',
  cube: 'm12 3 8 4v10l-8 4-8-4V7ZM4 7l8 4 8-4M12 11v10',
  bottle: 'M10 3h4v4l2 3v10a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1V10l2-3Z',
  frame: 'M4 4h16v16H4ZM4 4l16 16M20 4 4 20',
  tank: 'M7 6h10v14H7ZM9 3h6v3H9ZM7 11h10',
  factory: 'M3 21V10l6 4V8l6 4V3h4v18Z',
  arm: 'M5 20h6M8 20V12l8-8 4 4-8 8',
  belt: 'M3 9h18v6H3ZM7 9v6m5-6v6m5-6v6',
  list: 'M5 7h14M5 12h14M5 17h9'
};
const items = ['ore','plate','rod','ingot','coil','gear','bolt','drop','cube','bottle','frame','tank'];
const names = {
  ore: 'Iron Ore', plate: 'Iron Plate', rod: 'Iron Rod', ingot: 'Copper Ingot', coil: 'Copper Wire', gear: 'Gear', bolt: 'Battery',
  drop: 'Water', cube: 'Concrete', bottle: 'Packaged Fuel', frame: 'Modular Frame', tank: 'Fluid Tank'
};
const choices = [{ name: 'Default plan icon', kind: 'Default', glyph: 'Default' }]
  .concat(items.map(g => ({ name: names[g], kind: 'Item', glyph: g })))
  .concat(['Screw', 'Cast Screw', 'Iron Alloy Ingot', 'Wire', 'Reinforced Plate', 'Rotor', 'Stator', 'Computer', 'Cable', 'Cooling System']
    .map((name, i) => ({ name, kind: 'Recipe', glyph: items[(i * 5 + 2) % items.length] })))
  .concat([['Smelter', 'factory'], ['Constructor', 'arm'], ['Assembler', 'arm'], ['Foundry', 'factory'], ['Miner', 'belt'], ['Refinery', 'tank'], ['Manufacturer', 'factory'], ['Generator', 'bolt']]
    .map(([name, glyph]) => ({ name, kind: 'Machine', glyph })));

let kind = 'all';
let selected = null;

function render() {
  const query = $('#search').value.trim().toLowerCase();
  const shown = choices.filter(c => (kind === 'all' || c.kind === kind || c.kind === 'Default') && c.name.toLowerCase().includes(query));
  list.replaceChildren(...shown.map(c => {
    const tile = document.createElement('button');
    tile.className = 'tile';
    tile.type = 'button';
    tile.setAttribute('role', 'option');
    tile.setAttribute('aria-label', `${c.name}, ${c.kind}`);
    tile.setAttribute('aria-selected', String(c === selected));
    tile.innerHTML = `<span class="glyph"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="${paths[c.glyph]}"/></svg></span>`;
    tile.addEventListener('click', () => { selected = c; render(); });
    tile.addEventListener('dblclick', confirm);
    tile.title = c.name;
    return tile;
  }));
  const empty = shown.filter(c => c.kind !== 'Default').length === 0;
  $('#empty').hidden = !empty;
  list.hidden = empty;
  $('#confirm').disabled = !selected;
}

function confirm() {
  if (!selected) return;
  status.textContent = `Preview: would use "${selected.name}". Nothing changed.`;
  dialog.close();
}

function open() {
  document.documentElement.dataset.theme = $('#theme').value;
  selected = null;
  kind = 'all';
  $('#search').value = '';
  document.querySelectorAll('#kinds button').forEach(b => {
    b.setAttribute('aria-checked', String(b.dataset.kind === 'all'));
    b.tabIndex = b.dataset.kind === 'all' ? 0 : -1;
  });
  render();
  dialog.showModal();
  $('#search').focus();
}

$('#kinds').addEventListener('click', event => {
  const button = event.target.closest('button');
  if (!button) return;
  kind = button.dataset.kind;
  document.querySelectorAll('#kinds button').forEach(b => {
    b.setAttribute('aria-checked', String(b === button));
    b.tabIndex = b === button ? 0 : -1;
  });
  render();
});
$('#search').addEventListener('input', render);
$('#open-dialog').addEventListener('click', open);
$('#confirm').addEventListener('click', confirm);
$('#cancel').addEventListener('click', () => { status.textContent = 'Cancelled. Nothing changed.'; dialog.close(); });
$('#close-dialog').addEventListener('click', () => dialog.close());
dialog.addEventListener('close', () => $('#open-dialog').focus());
$('#theme').addEventListener('change', () => { document.documentElement.dataset.theme = $('#theme').value; });
open();
