const dialog = document.querySelector('#unsaved-dialog');
const scenario = document.querySelector('#scenario');
const theme = document.querySelector('#theme');
const openButton = document.querySelector('#open-dialog');
const prompt = document.querySelector('#unsaved-prompt');
const list = document.querySelector('#plan-list');
const note = document.querySelector('#unsaved-note');
const saveButton = document.querySelector('#save-dialog');
const discardButton = document.querySelector('#discard-dialog');
const status = document.querySelector('#preview-status');

const maxRows = 4;
const discardNote = '';

const plans = [
  { name: 'Iron components', state: 'Changed' },
  { name: 'Circuit board line', state: 'Draft' },
  { name: 'Steel smelting', state: 'Changed' },
  { name: 'Oil processing', state: 'Changed' },
  { name: 'Rocket fuel', state: 'Draft' },
  { name: 'Water supply', state: 'Changed' }
];

const scenarios = {
  quit: { prompt: 'Save changes before quitting?', plans, save: 'Save all', discard: 'Discard all', note: discardNote, verb: 'quit' },
  close: { prompt: 'Save changes before closing Northern works?', plans: plans.slice(0, 3), save: 'Save all', discard: 'Discard all', note: discardNote, verb: 'close the factory' },
  open: { prompt: 'Save changes before opening another factory?', plans: plans.slice(0, 2), save: 'Save all', discard: 'Discard all', note: discardNote, verb: 'open another factory' },
  'trash-changed': { prompt: 'Save changes to "Iron components" before moving it to Trash?', plans: [], save: 'Save', discard: 'Discard', note: 'Discard restores the saved content before the plan moves to Trash.', verb: 'move the plan to Trash' },
  'trash-draft': { prompt: 'Save "Circuit board line" before moving it to Trash?', plans: [], save: 'Save draft', discard: 'Discard draft', note: 'Discard removes this draft instead of adding it to Trash.', verb: 'move the draft to Trash' }
};

let active = scenarios.quit;

function renderPlans(items) {
  list.replaceChildren();
  const shown = items.length > maxRows ? maxRows - 1 : items.length;
  for (const plan of items.slice(0, shown)) {
    const row = document.createElement('li');
    const name = document.createElement('span');
    name.className = 'name';
    name.textContent = plan.name;
    const tag = document.createElement('span');
    tag.className = `tag ${plan.state.toLowerCase()}`;
    tag.textContent = plan.state;
    row.append(name, tag);
    list.append(row);
  }
  if (items.length > shown) {
    const row = document.createElement('li');
    row.className = 'more';
    row.textContent = `and ${items.length - shown} more`;
    list.append(row);
  }
}

function openPreview() {
  active = scenarios[scenario.value];
  document.documentElement.dataset.theme = theme.value;
  prompt.textContent = active.prompt;
  note.textContent = active.note;
  saveButton.textContent = active.save;
  discardButton.textContent = active.discard;
  renderPlans(active.plans);
  dialog.showModal();
  saveButton.focus();
}

function finish(message) {
  status.textContent = `${message} No files changed.`;
  dialog.close();
}

openButton.addEventListener('click', openPreview);
saveButton.addEventListener('click', () => finish(`Saved, then continued to ${active.verb}.`));
discardButton.addEventListener('click', () => finish(`Discarded, then continued to ${active.verb}.`));
document.querySelector('#cancel-dialog').addEventListener('click', () => finish('Cancelled. Nothing was interrupted.'));
document.querySelector('#close-dialog').addEventListener('click', () => finish('Cancelled. Nothing was interrupted.'));
dialog.addEventListener('cancel', () => {
  status.textContent = 'Cancelled. Nothing was interrupted. No files changed.';
});
dialog.addEventListener('close', () => openButton.focus());

openPreview();
