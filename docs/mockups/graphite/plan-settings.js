const dialog = document.querySelector('#plan-dialog');
const form = document.querySelector('#plan-form');
const scenario = document.querySelector('#scenario');
const theme = document.querySelector('#theme');
const openButton = document.querySelector('#open-dialog');
const title = document.querySelector('#plan-title');
const nameField = document.querySelector('#name-field');
const nameInput = document.querySelector('#plan-name');
const nameError = document.querySelector('#name-error');
const modes = [...form.querySelectorAll('input[name="mode"]')];
const targetObjectives = document.querySelector('#target-objectives');
const capacityObjective = document.querySelector('#capacity-objective');
const confirmButton = document.querySelector('#confirm-dialog');
const status = document.querySelector('#preview-status');

let creating = false;

function updateObjectives() {
  const capacityDriven = form.elements.mode.value === 'capacity';
  targetObjectives.hidden = capacityDriven;
  targetObjectives.disabled = capacityDriven;
  capacityObjective.hidden = !capacityDriven;
  form.querySelector('input[name="objective"][value="external"]').checked = true;
}

function showNameError(visible) {
  nameError.hidden = !visible;
  if (visible) nameInput.setAttribute('aria-invalid', 'true');
  else nameInput.removeAttribute('aria-invalid');
}

function openPreview() {
  creating = scenario.value === 'create' || scenario.value === 'validation';
  title.textContent = creating ? 'New Plan' : 'Plan Settings';
  confirmButton.textContent = creating ? 'Create' : 'Save';
  nameField.hidden = !creating;
  nameInput.value = scenario.value === 'validation' ? '' : 'Iron components';
  form.elements.mode.value = scenario.value === 'capacity' ? 'capacity' : 'target';
  updateObjectives();
  showNameError(scenario.value === 'validation');
  document.documentElement.dataset.theme = theme.value;
  dialog.showModal();
  (creating ? nameInput : modes.find(mode => mode.checked)).focus();
}

function cancelPreview() {
  status.textContent = 'Preview dismissed. No files changed.';
  dialog.close();
}

modes.forEach(mode => mode.addEventListener('change', updateObjectives));
openButton.addEventListener('click', openPreview);
document.querySelector('#close-dialog').addEventListener('click', cancelPreview);
document.querySelector('#cancel-dialog').addEventListener('click', cancelPreview);
dialog.addEventListener('cancel', () => {
  status.textContent = 'Preview dismissed. No files changed.';
});
dialog.addEventListener('close', () => openButton.focus());

form.addEventListener('submit', event => {
  event.preventDefault();
  showNameError(false);
  if (creating && !nameInput.value.trim()) {
    showNameError(true);
    nameInput.focus();
    return;
  }
  status.textContent = `${creating ? 'Create' : 'Save'} preview completed. No files changed.`;
  dialog.close();
});

openPreview();
