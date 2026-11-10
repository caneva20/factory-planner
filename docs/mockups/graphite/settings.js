const settingsWindow = document.querySelector('.settings-window');
initializeSettingsPatterns(settingsWindow);
initializeSettingsPatterns(document.querySelector('#pattern-review'));
initializeSettingsPatterns(document.querySelector('#slider-review'));

const preferences = {};
const saveStatus = document.querySelector('#save-status');
function storeSetting(key, value) {
  preferences[key] = value;
  saveStatus.textContent = 'Updated in demo · No files changed';
}
settingsWindow.querySelectorAll('input[data-setting], select[data-setting]').forEach(input => {
  const read = () => input.type === 'checkbox' ? input.checked : input.type === 'number' ? Number(input.value) : input.value;
  preferences[input.dataset.setting] = read();
  input.addEventListener('change', () => {
    if (!input.validity.valid || input.value === '') return;
    storeSetting(input.dataset.setting, read());
  });
});
settingsWindow.querySelectorAll('.segments[data-setting]').forEach(group => {
  preferences[group.dataset.setting] = group.querySelector('[aria-checked=true]').dataset.value;
});
settingsWindow.querySelectorAll('[data-slider][data-setting]').forEach(slider => {
  preferences[slider.dataset.setting] = Number(slider.querySelector('input[type=range]').value);
});
settingsWindow.addEventListener('setting-choice', event => storeSetting(event.target.dataset.setting, event.detail));
settingsWindow.addEventListener('setting-slider', event => storeSetting(event.target.dataset.setting, event.detail));
document.querySelector('#autosave').addEventListener('change', event => {
  document.querySelector('#save-interval').disabled = !event.target.checked;
});

const connectionStyle = document.querySelector('#connection-style');
const wireLayout = document.querySelector('#wire-layout');
function updateWireLayoutAvailability() {
  const available = connectionStyle.value === 'Auto-routed orthogonal';
  wireLayout.disabled = !available;
}
connectionStyle.addEventListener('change', updateWireLayoutAvailability);
updateWireLayoutAvailability();

function showPage(id) {
  settingsWindow.querySelectorAll('.settings-content > section').forEach(page => { page.hidden = page.id !== id; });
  settingsWindow.querySelectorAll('[data-page]').forEach(button => {
    if (button.dataset.page === id) button.setAttribute('aria-current', 'page');
    else button.removeAttribute('aria-current');
  });
  document.querySelector('.settings-content').scrollTop = 0;
}
document.querySelectorAll('[data-page]').forEach(button => button.addEventListener('click', () => showPage(button.dataset.page)));

const defaultLocation = 'https://definitions.factory-planner.invalid/index.json';
const sampleRepository = () => ({ title: 'Local test definitions', location: '/demo/dev-repository/index.json', error: false });
let repositories = [sampleRepository()];
const list = document.querySelector('#repository-list');
const scenario = document.querySelector('#repository-scenario');
function renderRepositories() {
  list.replaceChildren();
  list.setAttribute('aria-busy', String(scenario.value === 'loading'));
  if (scenario.value === 'loading' || repositories.length === 0) {
    const empty = document.createElement('div');
    empty.className = 'empty-state';
    const text = document.createElement('p');
    text.textContent = scenario.value === 'loading' ? 'Checking repositories…' : 'No repositories configured. Add a URL or a local path below.';
    empty.append(text);
    list.append(empty);
  } else repositories.forEach((repository, index) => {
    const row = document.createElement('article');
    row.className = 'repository-row';
    const header = document.createElement('header');
    const title = document.createElement('strong');
    title.textContent = repository.title;
    const remove = document.createElement('button');
    remove.className = 'button text compact danger-text';
    remove.textContent = 'Remove';
    remove.setAttribute('aria-label', `Remove ${repository.title}`);
    remove.addEventListener('click', () => {
      repositories.splice(index, 1);
      storeSetting('repositories', repositories.map(item => item.location));
      renderRepositories();
      document.querySelector('#repository-location').focus();
    });
    header.append(title, remove);
    const location = document.createElement('p');
    location.textContent = repository.location;
    const status = document.createElement('p');
    status.className = `repository-status${repository.error ? ' danger-text' : ''}`;
    status.textContent = repository.error ? 'Simulated error: repository unavailable. Check the location or remove it.' : 'Demo result · Offers 3 game variants';
    row.append(header, location, status);
    list.append(row);
  });
  document.querySelector('#repository-form button').disabled = scenario.value === 'loading';
  document.querySelector('#restore-default').disabled = scenario.value === 'loading';
}
scenario.addEventListener('change', () => {
  showPage('definitions');
  repositories = scenario.value === 'sample' ? [sampleRepository()] : scenario.value === 'error'
    ? [{ title: 'Default repository', location: defaultLocation, error: true }] : [];
  renderRepositories();
});
document.querySelector('#restore-default').addEventListener('click', () => {
  if (!repositories.some(repository => repository.location === defaultLocation)) {
    repositories.push({ title: 'Default repository', location: defaultLocation, error: true });
    storeSetting('repositories', repositories.map(item => item.location));
  }
  renderRepositories();
});
const locationInput = document.querySelector('#repository-location');
const repositoryError = document.querySelector('#repository-error');
function setRepositoryError(message) {
  repositoryError.textContent = message;
  repositoryError.hidden = !message;
  locationInput.setAttribute('aria-invalid', String(Boolean(message)));
}
locationInput.addEventListener('input', () => setRepositoryError(''));
document.querySelector('#repository-form').addEventListener('submit', event => {
  event.preventDefault();
  if (scenario.value === 'loading') return;
  const location = locationInput.value.trim();
  let error = !location ? 'Enter a repository index URL or path.' : '';
  if (repositories.some(repository => repository.location === location)) error = 'That repository is already configured.';
  if (location.includes('://')) {
    try { new URL(location); } catch { error = `'${location}' is not a valid location.`; }
  }
  setRepositoryError(error);
  if (error) { locationInput.focus(); return; }
  repositories.push({ title: 'Added repository · Demo', location, error: true });
  storeSetting('repositories', repositories.map(item => item.location));
  locationInput.value = '';
  renderRepositories();
});
document.querySelector('#open-folder').addEventListener('click', () => { document.querySelector('#folder-notice').hidden = false; });
renderRepositories();
