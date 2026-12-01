const root = document.documentElement;
const windowEl = document.getElementById('window');
const list = document.getElementById('game-list');
const count = document.getElementById('game-count');
let previousScene = 'first-run';

// FOUNDRY is the real catalog entry; the others show the remaining statuses and the initial fallback.
const games = [
  { name: 'FOUNDRY', hue: 28, status: 'missing', art: true },
  { name: 'Sample Game', hue: 200, status: 'installed', version: '0.3.0' },
  { name: 'Example Game', hue: 140, status: 'update', version: '1.1.0', latest: '1.2.0' }
];

const icon = id => `<svg class="icon"><use href="#${id}"/></svg>`;
const button = (variant, label, iconId) =>
  `<button class="button ${variant} compact" type="button">${iconId ? icon(iconId) : ''}${label}</button>`;
const guide = button('secondary', 'Guide', 'h-external');

function status(game, stage) {
  if (game.status === 'missing') return ['', 'Not installed'];
  if (stage === 'now') return ['installed', 'Installed'];
  if (game.status === 'update') return ['update', `Update available · ${game.version} → ${game.latest}`];
  return ['installed', `Installed · ${game.version}`];
}

function actions(game, stage) {
  if (stage === 'now') {
    return game.status === 'missing' ? button('primary', 'Download', 'h-download') + guide : guide;
  }
  if (game.status === 'missing') return button('primary', 'Install', 'h-download') + guide;
  if (game.status === 'update') return button('primary', 'Update', 'h-download') + guide;
  return button('secondary', 'Start game', 'h-play') + guide + button('text danger-text', 'Remove');
}

function render() {
  const { scene, stage } = windowEl.dataset;
  const shown = scene === 'first-run' ? games.map(game => ({ ...game, status: 'missing' })) : games;
  list.innerHTML = shown.map(game => {
    const [kind, text] = status(game, stage);
    return `<article class="game" style="--hue:${game.hue}">
      <div class="game-art${game.art ? ' has-art' : ''}" aria-hidden="true">${game.art ? '' : game.name[0]}</div>
      <div class="game-main">
        <span class="game-name">${game.name}</span>
        <span class="game-status ${kind}">${text}</span>
      </div>
      <div class="game-actions">${actions(game, stage)}</div>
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
document.getElementById('theme').addEventListener('change', event => { root.dataset.theme = event.target.value; });

for (const link of document.querySelectorAll('[data-go]')) {
  link.addEventListener('click', () => setScene(link.dataset.go === 'back' ? previousScene : link.dataset.go));
}

render();
