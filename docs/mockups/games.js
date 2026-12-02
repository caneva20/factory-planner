const root = document.documentElement;
const windowEl = document.getElementById('window');
const list = document.getElementById('game-list');
const count = document.getElementById('game-count');
let previousScene = 'first-run';

// FOUNDRY is the real catalog entry; the others show the remaining statuses and the initial fallback.
const folder = '/home/player/.steam/steam/steamapps/common/FOUNDRY';
const games = [
  { name: 'FOUNDRY', hue: 28, status: 'missing', art: true, folder },
  { name: 'Sample Game', hue: 200, status: 'installed', version: '0.3.0', folder: '/home/player/games/sample' },
  { name: 'Example Game', hue: 140, status: 'update', version: '1.1.0', latest: '1.2.0', folder: '/home/player/games/example' }
];

const icon = id => `<svg class="icon"><use href="#${id}"/></svg>`;
const button = (variant, label, iconId, attrs = '') =>
  `<button class="button ${variant} compact" type="button" ${attrs}>${iconId ? icon(iconId) : ''}${label}</button>`;
const guide = button('secondary', 'Guide', 'h-external');

function status(game, stage) {
  if (game.status === 'missing') return ['', 'Not installed'];
  if (stage === 'now') return ['installed', 'Installed'];
  if (game.status === 'update') return ['update', `Update available · ${game.version} → ${game.latest}`];
  return ['installed', `Installed · ${game.version}`];
}

// Current layout: every action is a button on the card.
function allActions(game, stage) {
  if (stage === 'now') {
    return game.status === 'missing' ? button('primary', 'Download', 'h-download') + guide : guide;
  }
  if (game.status === 'missing') return button('primary', 'Install', 'h-download') + guide;
  if (game.status === 'update') return button('primary', 'Update', 'h-download') + guide + button('secondary', 'Reinstall') + button('text danger-text', 'Remove');
  return button('secondary', 'Start game', 'h-play') + guide + button('secondary', 'Reinstall') + button('text danger-text', 'Remove');
}

const primary = game =>
  game.status === 'missing' ? button('primary', 'Install', 'h-download')
    : game.status === 'update' ? button('primary', 'Update', 'h-download')
      : button('secondary', 'Start game', 'h-play');

const item = (label, danger) => `<button role="menuitem"${danger ? ' class="danger-text"' : ''}>${label}</button>`;
const moreButton = id =>
  `<button class="button icon-button compact secondary" type="button" aria-haspopup="menu" aria-label="More actions" data-menu="${id}">${icon('h-more')}</button>`;

// What the menu holds depends on what the card already shows.
function menuItems(game, withGuide) {
  const items = withGuide ? [item('Guide')] : [];
  if (game.status === 'missing') items.push(item('Download zip'));
  if (game.status === 'installed') items.push(item('Reinstall'));
  if (game.status !== 'missing') items.push('<hr>', item('Remove', true));
  return items.join('');
}

function menuActions(game, index, withGuide) {
  const id = `menu-${index}`;
  return `${primary(game)}${withGuide ? guide : ''}<span class="spacer"></span>${moreButton(id)}
    <div popover id="${id}" role="menu" aria-label="${game.name} actions">${menuItems(game, !withGuide)}</div>`;
}

function detailsActions(game, index) {
  return `${primary(game)}<span class="spacer"></span>${button('secondary', 'Details', '', `data-details="${index}"`)}`;
}

function actions(game, index, stage, style) {
  if (stage === 'now' || style === 'all') return allActions(game, stage);
  if (style === 'menu') return menuActions(game, index, false);
  if (style === 'menu-guide') return menuActions(game, index, true);
  return detailsActions(game, index);
}

function render() {
  const { scene, stage, style } = windowEl.dataset;
  const shown = scene === 'first-run' ? games.map(game => ({ ...game, status: 'missing' })) : games;
  list.innerHTML = shown.map((game, index) => {
    const [kind, text] = status(game, stage);
    return `<article class="game" style="--hue:${game.hue}">
      <div class="game-art${game.art ? ' has-art' : ''}" aria-hidden="true">${game.art ? '' : game.name[0]}</div>
      <div class="game-main">
        <span class="game-name">${game.name}</span>
        <span class="game-status ${kind}">${text}</span>
      </div>
      <div class="game-actions">${actions(game, index, stage, style)}</div>
    </article>`;
  }).join('');
  count.textContent = shown.length;
}

function setScene(scene) {
  if (scene !== 'games') previousScene = scene;
  windowEl.dataset.scene = scene;
  document.getElementById('scene').value = scene;
  render();
}

document.getElementById('scene').addEventListener('change', event => setScene(event.target.value));
document.getElementById('layout').addEventListener('change', event => { windowEl.dataset.layout = event.target.value; });
document.getElementById('stage').addEventListener('change', event => { windowEl.dataset.stage = event.target.value; render(); });
document.getElementById('style').addEventListener('change', event => { windowEl.dataset.style = event.target.value; render(); });

// Menus are anchored to their button, right aligned, like the other action menus.
list.addEventListener('click', event => {
  const trigger = event.target.closest('[data-menu]');
  if (trigger) {
    const menu = document.getElementById(trigger.dataset.menu);
    const box = trigger.getBoundingClientRect();
    menu.showPopover();
    menu.style.cssText = `position:fixed;inset:auto;top:${box.bottom + 4}px;left:${Math.max(8, box.right - 236)}px`;
    return;
  }
  const details = event.target.closest('[data-details]');
  if (details) openDetails(games[Number(details.dataset.details)]);
});

// C · Details: the rarely used actions live in one dialog instead of on the card.
const dialog = document.getElementById('details-dialog');
function openDetails(game) {
  document.getElementById('details-title').textContent = `${game.name} extractor`;
  const [, text] = status(game, 'install');
  const rows = [['Status', text], ['Game folder', game.folder || '—'], ['Source', 'Factory Planner']];
  document.getElementById('details-facts').innerHTML = rows.map(([label, value]) =>
    `<div class="row"><dt>${label}</dt><dd>${value}</dd></div>`).join('');
  document.getElementById('details-actions').innerHTML = [
    button('secondary', 'Guide', 'h-external'),
    game.status === 'installed' ? button('secondary', 'Reinstall') : '',
    game.status === 'missing' ? button('secondary', 'Download zip', 'h-download') : '',
    game.status !== 'missing' ? button('text danger-text', 'Remove') : ''
  ].join('');
  dialog.showModal();
}
document.getElementById('close-details').addEventListener('click', () => dialog.close());
document.getElementById('done-details').addEventListener('click', () => dialog.close());
document.getElementById('theme').addEventListener('change', event => { root.dataset.theme = event.target.value; });

for (const link of document.querySelectorAll('[data-go]')) {
  link.addEventListener('click', () => setScene(link.dataset.go === 'back' ? previousScene : link.dataset.go));
}

render();
