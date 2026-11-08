"use strict";

const icons = {
  iron: "M7,3H17L21,9L17,21H7L3,9L7,3M8.5,6L6.5,9L9,17H15L17.5,9L15.5,6H8.5Z",
  furnace: "M7,2H17L19,7V20A2,2 0 0,1 17,22H7A2,2 0 0,1 5,20V7L7,2M9,4L8,7H16L15,4H9M12,10C12,10 8,14 8,17A4,4 0 0,0 16,17C16,14 12,10 12,10Z",
  assembler: "M9,2H15V5H19A2,2 0 0,1 21,7V18A2,2 0 0,1 19,20H5A2,2 0 0,1 3,18V7A2,2 0 0,1 5,5H9V2M7,9V16H17V9H7M9,11H15V14H9V11Z",
  copper: "M12,2C8,2 5,5 5,9C5,12 7,14 9,15V18H6V21H18V18H15V15C17,14 19,12 19,9C19,5 16,2 12,2M12,5A4,4 0 0,1 16,9A4,4 0 0,1 12,13A4,4 0 0,1 8,9A4,4 0 0,1 12,5Z",
  gear: "M12,8A4,4 0 1,0 12,16A4,4 0 1,0 12,8M4.93,4.93L7.05,7.05M16.95,16.95L19.07,19.07M2,12H5M19,12H22M4.93,19.07L7.05,16.95M16.95,7.05L19.07,4.93M12,2V5M12,19V22",
  plus: "M11,4H13V11H20V13H13V20H11V13H4V11H11Z",
  enter: "M19 5v9H5m5-5-5 5 5 5",
};
const svg = (name) => `<svg viewBox="0 0 24 24" aria-hidden="true" class="${name === 'gear' || name === 'enter' ? 'line-icon' : ''}"><path d="${icons[name]}"/></svg>`;
document.querySelectorAll('[data-icon]').forEach(el => { el.innerHTML = svg(el.dataset.icon); });

// Illustrative recipe-machine pairs, not a live catalog or balance calculation.
const recipes = [
  { name: 'Press gear', machine: 'Gear press', icon: 'gear', inputs: [['Iron ingot', 2, 'iron']], outputs: [['Gear', 1, 'gear']], duration: '1 s' },
  { name: 'Assemble plate', machine: 'Assembler', icon: 'assembler', inputs: [['Iron ingot', 3, 'iron']], outputs: [['Iron plate', 2, 'iron']], duration: '2 s' },
  { name: 'Assemble frame', machine: 'Assembler', icon: 'assembler', inputs: [['Iron ingot', 4, 'iron'], ['Gear', 2, 'gear']], outputs: [['Frame', 1, 'assembler']], duration: '4 s' },
  { name: 'Cast iron pipe', machine: 'Foundry', icon: 'furnace', inputs: [['Iron ingot', 2, 'iron']], outputs: [['Iron pipe', 1, 'iron']], duration: '2 s' },
  { name: 'Smelt iron', machine: 'Smelter', icon: 'iron', inputs: [['Iron ore', 2, 'iron']], outputs: [['Iron ingot', 1, 'iron']], duration: '1 s' },
  { name: 'Smelt copper', machine: 'Smelter', icon: 'copper', inputs: [['Copper ore', 2, 'copper']], outputs: [['Copper ingot', 1, 'copper']], duration: '1 s' },
  { name: 'Wind copper coil', machine: 'Assembler', icon: 'copper', inputs: [['Copper ingot', 2, 'copper']], outputs: [['Copper coil', 1, 'copper']], duration: '2 s' },
];
const workspace = document.getElementById('workspace');
const picker = document.getElementById('picker');
const search = document.getElementById('recipe-search');
const results = document.getElementById('recipe-results');
const preview = document.getElementById('recipe-preview');
const choose = document.getElementById('choose-recipe');
const node = document.getElementById('source-node');
let scenario = 'connect';
let filtered = [];
let selected = 0;
let anchor = { x: 0, y: 0 };
let returnFocus = document.getElementById('connect-recipe');

function localPoint(element, edge = 'right') {
  const rect = element.getBoundingClientRect();
  const canvas = workspace.getBoundingClientRect();
  return { x: (edge === 'right' ? rect.right : rect.left) - canvas.left, y: rect.top - canvas.top + rect.height / 2 };
}

function positionPicker() {
  const pad = 8;
  const width = picker.offsetWidth;
  const height = picker.offsetHeight;
  let left = anchor.x + 14;
  if (left + width > workspace.clientWidth - pad) left = anchor.x - width - 14;
  left = Math.max(pad, Math.min(left, workspace.clientWidth - width - pad));
  let top = Math.max(pad, Math.min(anchor.y - 35, workspace.clientHeight - height - pad));
  if (workspace.clientWidth < 580) top = Math.min(280, workspace.clientHeight - height - pad);
  picker.style.left = `${left}px`;
  picker.style.top = `${top}px`;
}

function updateWires() {
  const point = localPoint(document.getElementById('connect-recipe'));
  const target = { x: Math.min(point.x + 65, workspace.clientWidth - 38), y: point.y };
  document.getElementById('existing-wire').setAttribute('d', `M0 ${point.y}H${node.offsetLeft - 100}`);
  document.getElementById('pending-wire').setAttribute('d', `M${point.x} ${point.y}H${target.x}`);
  const drop = document.getElementById('drop-anchor');
  drop.style.left = `${target.x - 16}px`;
  drop.style.top = `${target.y - 16}px`;
  drop.hidden = scenario !== 'connect';
  document.getElementById('pending-wire').style.display = scenario === 'connect' ? '' : 'none';
  return target;
}

function showPicker(mode, point, origin) {
  scenario = mode;
  returnFocus = origin || document.querySelector(`[data-scenario="${mode}"]`);
  const drop = updateWires();
  anchor = point || (mode === 'connect' ? drop : mode === 'replace' ? localPoint(document.getElementById('change-recipe')) : mode === 'edge' ? { x: workspace.clientWidth - 25, y: workspace.clientHeight - 45 } : { x: Math.min(330, workspace.clientWidth / 2), y: 180 });
  document.getElementById('picker-title').textContent = mode === 'replace' ? 'Change recipe' : 'Add recipe';
  const context = document.getElementById('picker-context');
  context.textContent = mode === 'connect' ? 'Uses Iron ingot' : mode === 'replace' ? `Current: ${document.getElementById('node-recipe').textContent}` : '';
  context.hidden = context.textContent === '';
  choose.textContent = mode === 'replace' ? 'Change recipe' : 'Add recipe';
  document.querySelectorAll('[data-scenario]').forEach(button => button.setAttribute('aria-pressed', String(button.dataset.scenario === mode)));
  document.getElementById('notice').hidden = true;
  picker.hidden = false;
  search.value = '';
  selected = 0;
  filterRecipes();
  positionPicker();
  search.focus({ preventScroll: true });
}

function closePicker() {
  picker.hidden = true;
  returnFocus.focus({ preventScroll: true });
}

function filterRecipes() {
  const terms = search.value.toLowerCase().trim().split(/\s+/).filter(Boolean);
  filtered = recipes.filter(recipe => (scenario !== 'connect' || recipe.inputs.some(([name]) => name === 'Iron ingot')) && terms.every(term => `${recipe.name} ${recipe.machine}`.toLowerCase().includes(term)));
  selected = 0;
  results.innerHTML = filtered.map((recipe, index) => `<button class="recipe-row" id="recipe-${index}" role="option" aria-selected="false" tabindex="-1" data-index="${index}">${svg(recipe.icon)}<span><strong>${recipe.name}</strong><small>${recipe.machine}</small></span><svg class="row-enter line-icon" viewBox="0 0 24 24" aria-hidden="true"><path d="${icons.enter}"/></svg></button>`).join('');
  document.getElementById('result-summary').textContent = `${filtered.length} ${filtered.length === 1 ? 'recipe' : 'recipes'}`;
  document.getElementById('empty').hidden = filtered.length !== 0;
  results.hidden = filtered.length === 0;
  choose.disabled = filtered.length === 0;
  updateSelection();
}

function updateSelection() {
  results.querySelectorAll('.recipe-row').forEach((row, index) => row.setAttribute('aria-selected', String(index === selected)));
  if (!filtered.length) {
    search.removeAttribute('aria-activedescendant');
    preview.innerHTML = '<p class="preview-note">Recipe details appear here when a result is selected.</p>';
    return;
  }
  search.setAttribute('aria-activedescendant', `recipe-${selected}`);
  const recipe = filtered[selected];
  const ingredients = items => items.map(([name, amount, icon]) => `<div class="ingredient">${svg(icon)}<span>${name}</span><b>${amount}</b></div>`).join('');
  preview.innerHTML = `<div class="preview-title">${svg(recipe.icon)}<div><strong>${recipe.name}</strong><small>${recipe.machine}</small></div></div><p class="ingredient-heading">Inputs per craft</p>${ingredients(recipe.inputs)}<p class="ingredient-heading">Outputs per craft</p>${ingredients(recipe.outputs)}<p class="preview-note">${recipe.duration} per craft<br>Illustrative quantities for this study.</p>`;
  document.getElementById(`recipe-${selected}`).scrollIntoView({ block: 'nearest' });
}

function commitSelection() {
  if (!filtered.length) return;
  const recipe = filtered[selected];
  const replacing = scenario === 'replace';
  closePicker();
  if (replacing) {
    document.getElementById('node-recipe').textContent = recipe.name;
    node.querySelector('header').textContent = recipe.machine;
    node.querySelector('.recipe-icon').innerHTML = svg(recipe.icon);
    document.getElementById('change-recipe').setAttribute('aria-label', `Change ${recipe.name} recipe`);
  }
  const notice = document.getElementById('notice');
  notice.textContent = replacing ? `Recipe changed to ${recipe.name}. Prototype only.` : `${recipe.name} selected. A node would be added here in the app.`;
  notice.hidden = false;
}

search.addEventListener('input', filterRecipes);
results.addEventListener('click', event => {
  const row = event.target.closest('[data-index]');
  if (!row) return;
  selected = Number(row.dataset.index);
  updateSelection();
  search.focus();
});
results.addEventListener('dblclick', event => { if (event.target.closest('[data-index]')) commitSelection(); });
picker.addEventListener('keydown', event => {
  if (event.key === 'Escape') { event.preventDefault(); closePicker(); }
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    event.preventDefault();
    if (!filtered.length) return;
    selected = (selected + (event.key === 'ArrowDown' ? 1 : -1) + filtered.length) % filtered.length;
    updateSelection();
  }
  if (event.key === 'Enter' && event.target === search) { event.preventDefault(); commitSelection(); }
});
document.getElementById('close-picker').addEventListener('click', closePicker);
choose.addEventListener('click', commitSelection);
document.getElementById('clear-search').addEventListener('click', () => { search.value = ''; filterRecipes(); search.focus(); });
document.getElementById('toggle-preview').addEventListener('change', event => {
  picker.classList.toggle('with-preview', event.currentTarget.checked);
  positionPicker();
});
document.querySelectorAll('[data-scenario]').forEach(button => button.addEventListener('click', () => showPicker(button.dataset.scenario, undefined, button)));
document.getElementById('change-recipe').addEventListener('click', event => showPicker('replace', undefined, event.currentTarget));
document.getElementById('connect-recipe').addEventListener('click', event => showPicker('connect', undefined, event.currentTarget));
document.getElementById('drop-anchor').addEventListener('click', event => showPicker('connect', undefined, event.currentTarget));
workspace.addEventListener('dblclick', event => {
  if (event.target !== workspace) return;
  const rect = workspace.getBoundingClientRect();
  showPicker('add', { x: event.clientX - rect.left, y: event.clientY - rect.top });
});
document.addEventListener('pointerdown', event => {
  if (!picker.hidden && !picker.contains(event.target) && !event.target.closest('.study-bar, .study-footer')) closePicker();
});
document.addEventListener('keydown', event => {
  if (event.key === '/' && !picker.hidden && event.target !== search) {
    event.preventDefault();
    search.focus();
  }
});
document.getElementById('light-theme').addEventListener('change', event => document.body.classList.toggle('light', event.target.checked));
window.addEventListener('resize', () => { updateWires(); if (!picker.hidden) positionPicker(); });
showPicker('connect');
