const home = document.getElementById('home');
const update = document.getElementById('home-update');
const notice = document.getElementById('home-notice');
const text = document.getElementById('home-notice-text');
const icon = document.getElementById('home-notice-icon').firstElementChild;
const actions = [document.getElementById('home-action'), document.getElementById('home-action-inside')];
const states = {
  available: ['info', 'Factory Planner 0.3.0 is available.', 'Update to 0.3.0', false],
  downloading: ['info', 'Downloading Factory Planner 0.3.0.', 'Downloading 40%', true],
  ready: ['success', 'Factory Planner 0.3.0 is ready.', 'Restart', false],
  manual: ['info', 'Factory Planner 0.3.0 is available.', 'View release', false],
  failed: ['warning', 'The update failed: no connection to GitHub.', 'Retry', false]
};
const icons = { info: '#u-info', success: '#u-ok', warning: '#u-warn' };

function render() {
  const key = home.dataset.state;
  update.hidden = key === 'none';
  if (key === 'none') return;
  const [severity, message, label, disabled] = states[key];
  notice.className = `notice ${severity}`;
  icon.setAttribute('href', icons[severity]);
  text.textContent = message;
  for (const action of actions) {
    action.textContent = label;
    action.disabled = disabled;
  }
}

document.getElementById('layout').addEventListener('change', event => { home.dataset.layout = event.target.value; });
document.getElementById('state').addEventListener('change', event => { home.dataset.state = event.target.value; render(); });
document.getElementById('theme').addEventListener('change', event => { document.documentElement.dataset.theme = event.target.value; });

const version = document.getElementById('version');
const check = document.getElementById('check');
check.addEventListener('click', () => {
  check.disabled = true;
  check.textContent = 'Checking…';
  version.textContent = '0.2.0 · Checking…';
  setTimeout(() => {
    check.disabled = false;
    check.textContent = 'Check for updates';
    version.textContent = '0.2.0 · Up to date';
  }, 800);
});
const startup = document.getElementById('startup-check');
startup.addEventListener('change', () => {
  startup.parentElement.querySelector('.switch-value').textContent = startup.checked ? 'On' : 'Off';
});
render();
