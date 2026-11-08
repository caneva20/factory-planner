// Demo state is deliberately in memory. This page never writes application settings.
const preferences = {
  grid: true, snap: true, appearance: 'auto', autosave: true, interval: 2,
  strength: 40, major: true, connection: 'orthogonal', position: true, cells: true,
};
const systemTheme = window.matchMedia('(prefers-color-scheme: light)');
const settingsWindow = document.querySelector('#settings-window');
const canvas = document.querySelector('.canvas');

function renderPreferences() {
  document.querySelectorAll('[data-setting]').forEach(control => {
    const value = preferences[control.dataset.setting];
    if (control.matches('button')) control.setAttribute('aria-pressed', String(value));
    else if (control.type === 'checkbox') control.checked = value;
    else control.value = value;
  });
  document.querySelectorAll('[data-appearance]').forEach(button => {
    button.setAttribute('aria-pressed', String(button.dataset.appearance === preferences.appearance));
  });
  const light = preferences.appearance === 'light' || preferences.appearance === 'auto' && systemTheme.matches;
  document.body.classList.toggle('light', light);
  canvas.classList.toggle('no-grid', !preferences.grid);
  canvas.classList.toggle('no-major', !preferences.major);
  const gridColor = light ? '70 92 105' : '132 152 166';
  canvas.style.setProperty('--grid', `rgb(${gridColor} / ${preferences.strength / 100})`);
  canvas.style.setProperty('--major', `rgb(${gridColor} / ${preferences.strength / 180})`);
  document.querySelector('#strength-value').value = `${preferences.strength}%`;
  document.querySelector('[data-setting="interval"]').disabled = !preferences.autosave;
  document.querySelector('#position-readout').hidden = !preferences.position;
  document.querySelector('#cells-readout').hidden = !preferences.cells;
  const paths = {
    orthogonal: 'M200 160H330V295H460M640 295H760V160H940',
    routed: 'M200 160H285V370H420V295H460M640 295H710V220H880V160H940',
    curved: 'M200 160C330 160 330 295 460 295M640 295C760 295 760 160 940 160',
  };
  document.querySelector('.connections path').setAttribute('d', paths[preferences.connection]);
}

document.querySelectorAll('[data-setting]').forEach(control => {
  const eventName = control.matches('button') ? 'click' : 'input';
  control.addEventListener(eventName, () => {
    const key = control.dataset.setting;
    let value;
    if (control.matches('button')) value = !preferences[key];
    else if (control.type === 'checkbox') value = control.checked;
    else if (control.type === 'number' || control.type === 'range') value = Number(control.value);
    else value = control.value;
    if (key === 'interval') {
      const valid = control.value.trim() !== '' && Number.isInteger(value) && value >= 1 && value <= 1440;
      document.querySelector('#interval-error').hidden = valid;
      control.setAttribute('aria-invalid', String(!valid));
      if (!valid) return;
    }
    preferences[key] = value;
    renderPreferences();
  });
});

document.querySelectorAll('[data-appearance]').forEach(button => {
  button.addEventListener('click', () => {
    preferences.appearance = button.dataset.appearance;
    renderPreferences();
  });
});
systemTheme.addEventListener('change', renderPreferences);

document.querySelectorAll('[data-page]').forEach(button => {
  button.addEventListener('click', () => {
    document.querySelectorAll('[data-page]').forEach(item => item.removeAttribute('aria-current'));
    button.setAttribute('aria-current', 'page');
    document.querySelectorAll('.page').forEach(page => { page.hidden = page.id !== `page-${button.dataset.page}`; });
    document.querySelector('.page-area').scrollTop = 0;
  });
});

function openSettings() {
  settingsWindow.hidden = false;
  document.querySelector('[data-page][aria-current="page"]').focus();
}
function closeSettings() {
  settingsWindow.hidden = true;
  document.querySelector('#open-settings').focus();
}
document.querySelector('#open-settings').addEventListener('click', openSettings);
document.querySelector('#close-settings').addEventListener('click', closeSettings);
document.addEventListener('keydown', event => {
  if ((event.ctrlKey || event.metaKey) && event.key === ',') {
    event.preventDefault();
    openSettings();
  } else if (event.key === 'Escape' && !settingsWindow.hidden) {
    closeSettings();
  }
});

const defaultRepositories = [{ title: 'Default game definitions', location: 'https://example.com/default/index.json', state: 'Sample catalog' }];
let repositories = [...defaultRepositories];
const repositoryError = document.querySelector('#repository-error');
function renderRepositories() {
  const list = document.querySelector('#repositories');
  list.replaceChildren();
  repositories.forEach(repository => {
    const row = document.createElement('div');
    row.className = 'repository-row';
    const copy = document.createElement('div');
    const title = document.createElement('strong');
    title.textContent = repository.title;
    const location = document.createElement('p');
    location.textContent = repository.location;
    const state = document.createElement('p');
    state.className = 'repository-state';
    state.textContent = repository.state;
    copy.append(title, location, state);
    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'button';
    remove.textContent = 'Remove';
    remove.setAttribute('aria-label', `Remove ${repository.title}`);
    remove.addEventListener('click', () => {
      repositories = repositories.filter(item => item !== repository);
      renderRepositories();
      document.querySelector('#repository-location').focus();
    });
    row.append(copy, remove);
    list.append(row);
  });
  document.querySelector('#empty-repositories').hidden = repositories.length > 0;
}

document.querySelector('#repository-form').addEventListener('submit', event => {
  event.preventDefault();
  const input = document.querySelector('#repository-location');
  const location = input.value.trim();
  let validLocation = location.startsWith('/') || /^[A-Za-z]:[\\/]/.test(location);
  try {
    const url = new URL(location);
    validLocation ||= ['https:', 'http:', 'file:'].includes(url.protocol);
  } catch { /* Absolute local paths do not need to parse as URLs. */ }
  const error = !validLocation ? 'Enter an HTTP URL or an absolute local path.'
    : repositories.some(item => item.location === location) ? 'This repository is already in the list.' : '';
  repositoryError.textContent = error;
  repositoryError.hidden = !error;
  input.setAttribute('aria-invalid', String(Boolean(error)));
  if (error) { input.focus(); return; }
  repositories.push({ title: 'Added repository', location, state: 'Not checked in this mockup' });
  input.value = '';
  renderRepositories();
});
document.querySelector('#reset-repositories').addEventListener('click', () => {
  repositories = [...defaultRepositories];
  renderRepositories();
});

renderPreferences();
renderRepositories();
