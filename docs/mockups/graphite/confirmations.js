const dialog = document.querySelector('#confirm-dialog');
const scenario = document.querySelector('#scenario');
const theme = document.querySelector('#theme');
const openButton = document.querySelector('#open-dialog');
const title = document.querySelector('#confirm-title');
const prompt = document.querySelector('#confirm-prompt');
const detail = document.querySelector('#confirm-detail');
const facts_ = document.querySelector('#confirm-facts');
const confirmButton = document.querySelector('#confirm-button');
const cancelButton = document.querySelector('#cancel-dialog');
const status = document.querySelector('#preview-status');

const scenarios = {
  trash: {
    title: 'Move Plan to Trash?',
    prompt: "Move 'Iron components' to Trash?",
    detail: 'You can restore it from Trash.',
    confirm: 'Move to Trash',
    cancel: 'Cancel',
    done: 'Moved the plan to Trash.'
  },
  remove: {
    title: 'Remove Plan Reference?',
    prompt: 'Remove this unavailable plan from the factory?',
    detail: 'The plan file is not deleted.',
    confirm: 'Remove Reference',
    cancel: 'Cancel',
    done: 'Removed the plan reference.'
  },
  export: {
    title: 'Save Plan Before Export?',
    prompt: "Save 'Iron components' before exporting it?",
    detail: '',
    confirm: 'Save and Export',
    cancel: 'Cancel',
    done: 'Saved, then exported the plan.'
  },
  mismatch: {
    title: 'Import Mismatched Plan?',
    prompt: "Import 'Iron components' anyway?",
    detail: "It uses Satisfactory 1.0. The factory uses Satisfactory 0.8.\nThe imported plan keeps its source context.",
    confirm: 'Import',
    cancel: 'Cancel',
    done: 'Imported the plan.'
  },
  'save-first': {
    title: 'Save Plans First?',
    prompt: 'Save every active plan before cloning the factory?',
    detail: '',
    confirm: 'Save All',
    cancel: 'Cancel',
    done: 'Saved all plans, then cloned the factory.'
  },
  copy: {
    title: 'Factory Copied',
    prompt: 'The copy is ready. Open it now?',
    facts: [
      ['Name', 'Northern works'],
      ['Location', '/home/player/factories/northern-works-copy'],
      ['Plans', '6']
    ],
    detail: 'You stay in the current factory if you choose Stay Here.',
    confirm: 'Switch Factory',
    cancel: 'Stay Here',
    done: 'Switched to the copied factory.'
  },
  retarget: {
    title: 'Factory Retargeted',
    prompt: 'The retargeted copy is ready. Open it now?',
    facts: [
      ['Name', 'Northern works'],
      ['Location', '/home/player/factories/northern-works-v08'],
      ['Game', 'Satisfactory 1.0 \u2192 0.8'],
      ['Plans', '6']
    ],
    detail: 'You stay in the current factory if you choose Stay Here.',
    confirm: 'Switch Factory',
    cancel: 'Stay Here',
    done: 'Switched to the retargeted factory.'
  },
  update: {
    title: 'Update Game Definition',
    prompt: 'Update to revision 14?',
    facts: [
      ['Revision', '12 \u2192 14'],
      ['Items', '3 added \u00b7 1 changed'],
      ['Machines', '1 changed'],
      ['Recipes', '8 added \u00b7 <span class="removed">2 removed</span>']
    ],
    detail: 'Check your plans after updating. Plans that use removed recipes need attention.',
    caution: true,
    confirm: 'Update',
    cancel: 'Cancel',
    done: 'Updated the game definition.'
  },
  'update-small': {
    title: 'Update Game Definition',
    prompt: 'Update to revision 13?',
    facts: [
      ['Revision', '12 \u2192 13'],
      ['Items', 'No changes'],
      ['Machines', 'No changes'],
      ['Recipes', 'No changes']
    ],
    detail: 'Only metadata or icons changed.',
    confirm: 'Update',
    cancel: 'Cancel',
    done: 'Updated the game definition.'
  }
};

let active = scenarios.trash;

function renderFacts(facts) {
  facts_.replaceChildren();
  for (const [label, value] of facts) {
    const row = document.createElement('div');
    row.className = 'row';
    const term = document.createElement('dt');
    term.textContent = label;
    const description = document.createElement('dd');
    description.innerHTML = value;
    description.classList.toggle('none', value === 'No changes');
    row.append(term, description);
    facts_.append(row);
  }
}

function openPreview() {
  active = scenarios[scenario.value];
  document.documentElement.dataset.theme = theme.value;
  title.textContent = active.title;
  prompt.textContent = active.prompt;
  detail.textContent = active.detail ?? '';
  detail.classList.toggle('caution', Boolean(active.caution));
  renderFacts(active.facts ?? []);
  confirmButton.textContent = active.confirm;
  cancelButton.textContent = active.cancel;
  dialog.showModal();
  confirmButton.focus();
}

function finish(message) {
  status.textContent = `${message} Nothing changed.`;
  dialog.close();
}

openButton.addEventListener('click', openPreview);
confirmButton.addEventListener('click', () => finish(`Confirmed. ${active.done}`));
cancelButton.addEventListener('click', () => finish('Cancelled.'));
document.querySelector('#close-dialog').addEventListener('click', () => finish('Cancelled.'));
dialog.addEventListener('cancel', () => {
  status.textContent = 'Cancelled. Nothing changed.';
});
dialog.addEventListener('close', () => openButton.focus());

openPreview();
