const dialog = document.querySelector('#rename-dialog');
const form = document.querySelector('#rename-form');
const subject = document.querySelector('#subject');
const theme = document.querySelector('#theme');
const openButton = document.querySelector('#open-dialog');
const title = document.querySelector('#rename-title');
const label = document.querySelector('#name-label');
const nameInput = document.querySelector('#rename-name');
const feedback = document.querySelector('#name-feedback');
const confirmButton = document.querySelector('#confirm-dialog');
const status = document.querySelector('#preview-status');

const names = { plan: 'Iron components', factory: 'Northern works' };
let activeSubject = 'plan';
let originalName = '';
let validationRequested = false;

function updateFeedback() {
  const name = nameInput.value.trim();
  const unchanged = name === originalName;
  const invalid = validationRequested && !name;
  confirmButton.disabled = unchanged;
  feedback.textContent = invalid ? 'Enter a name.' : unchanged ? 'Choose a different name.' : '';
  feedback.classList.toggle('validation', invalid);
  if (invalid) nameInput.setAttribute('aria-invalid', 'true');
  else nameInput.removeAttribute('aria-invalid');
}

function openPreview() {
  activeSubject = subject.value;
  originalName = names[activeSubject];
  title.textContent = `Rename ${activeSubject}`;
  label.textContent = activeSubject === 'plan' ? 'Plan name' : 'Factory name';
  nameInput.value = originalName;
  validationRequested = false;
  document.documentElement.dataset.theme = theme.value;
  updateFeedback();
  dialog.showModal();
  nameInput.focus();
  nameInput.select();
}

function cancelPreview() {
  status.textContent = 'Rename cancelled. No files changed.';
  dialog.close();
}

nameInput.addEventListener('input', updateFeedback);
nameInput.addEventListener('blur', () => {
  validationRequested = true;
  updateFeedback();
});
openButton.addEventListener('click', openPreview);
document.querySelector('#cancel-dialog').addEventListener('click', cancelPreview);
document.querySelector('#close-dialog').addEventListener('click', cancelPreview);
dialog.addEventListener('cancel', () => {
  status.textContent = 'Rename cancelled. No files changed.';
});
dialog.addEventListener('close', () => openButton.focus());

form.addEventListener('submit', event => {
  event.preventDefault();
  validationRequested = true;
  updateFeedback();
  const name = nameInput.value.trim();
  if (!name) {
    nameInput.focus();
    return;
  }
  if (name === originalName) return;
  names[activeSubject] = name;
  status.textContent = `${activeSubject === 'plan' ? 'Plan' : 'Factory'} renamed to "${name}" in this preview. No files changed.`;
  dialog.close();
});

openPreview();
