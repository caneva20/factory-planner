const root = document.documentElement;
const dialog = document.querySelector('#review-dialog');
const scenario = document.querySelector('#scenario');
const theme = document.querySelector('#theme');
const title = document.querySelector('#review-title');
const notice = document.querySelector('#review-notice');
const noticeText = document.querySelector('#review-notice-text');
const folder = document.querySelector('#review-folder');
const rows = document.querySelector('#review-rows');
const confirmButton = document.querySelector('#confirm-button');
const status = document.querySelector('#preview-status');

const steamFolder = '/home/player/.steam/steam/steamapps/common/FOUNDRY';
const update = {
  title: 'Update FOUNDRY Extractor',
  rows: [
    ['Download', 'FOUNDRY extractor 0.2.0 from GitHub'],
    ['Replace', 'The installed extractor (0.1.0) in Mods']
  ],
  confirm: 'Update',
  done: 'Updated the extractor.'
};

const scenarios = {
  install: {
    title: 'Install FOUNDRY Extractor',
    rows: [
      ['Download', 'FOUNDRY extractor 0.1.0 from GitHub'],
      ['Add', 'The extractor to Mods']
    ],
    confirm: 'Install',
    done: 'Installed the extractor.'
  },
  update,
  remove: {
    title: 'Remove FOUNDRY Extractor',
    rows: [['Delete', 'The files the extractor installed in Mods']],
    removed: true,
    confirm: 'Remove',
    done: 'Removed the extractor.'
  },
  changed: {
    ...update,
    notice: 'The game folder changed. Nothing was updated.',
    folder: '/mnt/games/SteamLibrary/steamapps/common/FOUNDRY'
  },
  locked: {
    ...update,
    notice: 'FOUNDRY is running. Close it, then try again. Nothing was updated.',
    confirm: 'Try Again'
  }
};

function open() {
  const current = scenarios[scenario.value];
  title.textContent = current.title;
  notice.hidden = !current.notice;
  noticeText.textContent = current.notice ?? '';
  folder.textContent = current.folder ?? steamFolder;
  confirmButton.textContent = current.confirm;
  rows.innerHTML = current.rows.map(([action, what]) =>
    `<tr><td${current.removed ? ' class="removed"' : ''}>${action}</td><td>${what}</td></tr>`
  ).join('');
  if (!dialog.open) dialog.showModal();
}

const close = text => {
  status.textContent = text;
  dialog.close();
};

document.querySelector('#open-dialog').addEventListener('click', open);
scenario.addEventListener('change', open);
theme.addEventListener('change', () => { root.dataset.theme = theme.value; });
confirmButton.addEventListener('click', () => close(scenarios[scenario.value].done));
document.querySelector('#cancel-dialog').addEventListener('click', () => close('Cancelled. Nothing changed.'));
document.querySelector('#close-dialog').addEventListener('click', () => close('Cancelled. Nothing changed.'));
