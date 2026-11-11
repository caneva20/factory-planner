const $ = selector => document.querySelector(selector);
const $$ = selector => [...document.querySelectorAll(selector)];
let messageTimer, loadingTimer;
function announce(message) {
  clearTimeout(messageTimer);
  $('#announcement span').textContent = message;
  $('#announcement').hidden = false;
  messageTimer = setTimeout(() => { $('#announcement').hidden = true; }, 5000);
}
function selectChoice(button) {
  const group = button.closest('[role=radiogroup]');
  group.querySelectorAll('[role=radio]').forEach(option => {
    const selected = option === button;
    option.setAttribute('aria-checked', String(selected));
    option.tabIndex = selected ? 0 : -1;
  });
}
function selectPlan(button) {
  if (button.getAttribute('aria-disabled') === 'true') return;
  $$('.plan-row').forEach(row => {
    const selected = row === button;
    row.setAttribute('aria-selected', String(selected));
    row.tabIndex = selected ? 0 : -1;
  });
  $('#selected-plan').textContent = button.querySelector('strong').textContent;
}
function updateSwitches() {
  $$('.switch').forEach(label => { label.querySelector('.switch-value').textContent = label.querySelector('input').checked ? 'On' : 'Off'; });
}
$$('.check-label').forEach(label => {
  const input = label.querySelector('input');
  const title = label.textContent.trim();
  label.className = 'switch';
  input.setAttribute('role', 'switch');
  const track = document.createElement('span');
  track.setAttribute('aria-hidden', 'true');
  const state = document.createElement('span');
  state.className = 'switch-value';
  state.setAttribute('aria-hidden', 'true');
  label.replaceChildren(input, track, state, document.createTextNode(title));
});
const sliders = $$('[data-slider]').map(control => {
  const range = control.querySelector('[type=range]');
  const number = control.querySelector('[type=number]');
  const snaps = range.dataset.snaps ? range.dataset.snaps.split(',').map(Number) : [];
  const min = Number(range.min), max = Number(range.max);
  const buttons = [];
  function update(value) {
    range.value = String(value);
    if (number) number.value = range.value;
    const progress = (Number(range.value) - min) / (max - min);
    control.style.setProperty('--progress', progress);
    range.setAttribute('aria-valuetext', `${range.value}${range.dataset.unit}`);
    buttons.forEach(button => button.setAttribute('aria-pressed', String(Number(button.dataset.value) === Number(range.value))));
  }
  snaps.forEach(value => {
    const button = document.createElement('button');
    button.type = 'button';
    button.disabled = range.disabled;
    button.dataset.value = value;
    button.textContent = `${value}${range.dataset.unit}`;
    button.setAttribute('aria-label', `Set ${range.labels[0].textContent.toLowerCase()} to ${value}${range.dataset.unit}`);
    button.style.setProperty('--position', (value - min) / (max - min));
    button.addEventListener('click', () => update(value));
    control.querySelector('.snap-points').append(button);
    buttons.push(button);
  });
  range.addEventListener('input', () => update(Number(range.value)));
  range.addEventListener('change', () => {
    const value = Number(range.value);
    update(snaps.length ? snaps.reduce((closest, snap) => Math.abs(snap - value) < Math.abs(closest - value) ? snap : closest) : value);
  });
  range.addEventListener('keydown', event => {
    if (!snaps.length || !['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(event.key)) return;
    event.preventDefault();
    const value = Number(range.value), forward = ['ArrowRight', 'ArrowUp'].includes(event.key);
    const next = forward ? snaps.find(snap => snap > value) : snaps.findLast(snap => snap < value);
    update(next === undefined ? value : next);
  });
  if (number) {
    number.addEventListener('input', () => { if (number.validity.valid && number.value !== '') update(number.valueAsNumber); });
    number.addEventListener('change', () => {
      const value = number.value === '' ? Number(range.value) : number.valueAsNumber;
      update(Number.isFinite(value) ? Math.min(max, Math.max(min, value)) : Number(range.value));
    });
  }
  update(range.value);
  return {range, update};
});
function validateField(input, error, invalid) {
  input.setAttribute('aria-invalid', String(invalid));
  $(error).hidden = !invalid;
  return !invalid;
}
function validateName() { return validateField($('#factory-name'), '#name-error', !$('#factory-name').value.trim()); }
function validateCount() {
  const value = Number($('#machine-count').value);
  return validateField($('#machine-count'), '#count-error', !Number.isFinite(value) || value <= 0 || value > 1000000);
}
function positionMenu() {
  const rect = $('#menu-trigger').getBoundingClientRect(), menu = $('#plan-menu');
  menu.style.left = `${Math.max(8, Math.min(rect.left, innerWidth - menu.offsetWidth - 8))}px`;
  menu.style.top = `${Math.max(8, rect.bottom + menu.offsetHeight + 8 <= innerHeight ? rect.bottom + 6 : rect.top - menu.offsetHeight - 6)}px`;
}
function resetExamples() {
  $('#factory-form').reset(); $('#plan-settings').reset();
  for (const id of ['factory-name', 'machine-count']) $(`#${id}`).removeAttribute('aria-invalid');
  $('#name-error').hidden = $('#count-error').hidden = true;
  $('#form-result').textContent = 'Edit the name or count to try validation.';
  selectChoice($('[role=radio]'));
  $('#autosave').checked = $('#show-grid').checked = $('#node-selection').checked = true;
  $('.graph-world').style.backgroundImage = '';
  $('#locked-choice').checked = $('#node-warning').checked = false;
  sliders.forEach(slider => slider.update(slider.range.dataset.default)); updateSwitches();
  $('#show-names').checked = false; document.body.classList.remove('show-names');
  $$('.added-plan').forEach(row => row.remove()); selectPlan($('.plan-row'));
  $('#graph-node').classList.add('is-selected'); $('#graph-warning').hidden = true;
  clearTimeout(loadingTimer); $('#loading-example').disabled = false; $('#loading-example').removeAttribute('aria-busy'); $('#loading-example').textContent = 'Check catalog';
  announce('Examples reset.');
}
document.addEventListener('click', event => {
  const open = event.target.closest('[data-open-dialog]');
  if (open) { if ($('#plan-menu').matches(':popover-open')) $('#plan-menu').hidePopover(); document.getElementById(open.dataset.openDialog).showModal(); }
  const close = event.target.closest('[data-close-dialog]');
  if (close) close.closest('dialog').close();
  const feedback = event.target.closest('[data-feedback]');
  if (feedback) { announce(feedback.dataset.feedback); if ($('#plan-menu').matches(':popover-open')) { $('#plan-menu').hidePopover(); $('#menu-trigger').focus(); } }
  const radio = event.target.closest('[role=radio]'); if (radio) selectChoice(radio);
  const plan = event.target.closest('.plan-row'); if (plan) selectPlan(plan);
});
document.addEventListener('keydown', event => {
  const radio = event.target.closest('[role=radio]'), plan = event.target.closest('.plan-row'), menuItem = event.target.closest('[role=menuitem]');
  const group = radio ? [...radio.parentElement.querySelectorAll('[role=radio]')] : plan ? $$('.plan-row:not([aria-disabled=true])') : menuItem ? $$('#plan-menu [role=menuitem]:not(:disabled)') : [];
  if (!group.length || !['ArrowLeft','ArrowRight','ArrowUp','ArrowDown','Home','End'].includes(event.key)) return;
  event.preventDefault();
  const current = radio || plan || menuItem, index = group.indexOf(current);
  const next = event.key === 'Home' ? 0 : event.key === 'End' ? group.length - 1 : (index + (['ArrowRight','ArrowDown'].includes(event.key) ? 1 : -1) + group.length) % group.length;
  group[next].focus(); if (radio) selectChoice(group[next]); if (plan) selectPlan(group[next]);
});
$('#show-names').addEventListener('change', event => document.body.classList.toggle('show-names', event.target.checked));
$('#reset').addEventListener('click', resetExamples);
$('#announcement button').addEventListener('click', () => { $('#announcement').hidden = true; });
$('#loading-example').addEventListener('click', event => {
  const button = event.currentTarget; button.setAttribute('aria-busy', 'true'); button.disabled = true; button.textContent = 'Checking…';
  loadingTimer = setTimeout(() => { button.disabled = false; button.removeAttribute('aria-busy'); button.textContent = 'Check catalog'; announce('Demo check complete. No catalog was accessed.'); }, 1400);
});
$('#factory-form').addEventListener('submit', event => {
  event.preventDefault(); const nameValid = validateName(), countValid = validateCount();
  $('#form-result').textContent = nameValid && countValid ? 'Example is valid. No factory was created.' : 'Check the highlighted fields.';
  if (!nameValid) $('#factory-name').focus(); else if (!countValid) $('#machine-count').focus();
});
$('#factory-name').addEventListener('blur', validateName); $('#machine-count').addEventListener('blur', validateCount);
for (const [selector, validate] of [['#factory-name', validateName], ['#machine-count', validateCount]]) $(selector).addEventListener('input', () => { if ($(selector).getAttribute('aria-invalid') === 'true') validate(); });
$$('.switch input').forEach(input => input.addEventListener('change', updateSwitches));
$('#zoom-reset').addEventListener('click', () => sliders[0].update(100));
$('#add-plan').addEventListener('click', () => {
  const row = $('.plan-row').cloneNode(true), count = $$('.added-plan').length + 1;
  row.classList.add('added-plan'); row.querySelector('strong').textContent = `Example plan ${count}`; row.querySelector('small').textContent = 'Not saved to the factory yet'; row.querySelector('.row-status').textContent = 'Draft';
  $('.plan-list').append(row); selectPlan(row); row.focus(); announce('Example plan added to this gallery only.');
});
$('#plan-settings').addEventListener('submit', event => { event.preventDefault(); $('#settings-dialog').close(); announce('Example settings applied. The factory is unchanged.'); });
$('#confirm-forget').addEventListener('click', () => { $('#forget-dialog').close(); announce('Confirmation demonstrated. No recent entries were removed.'); });
$('#plan-menu').addEventListener('toggle', event => { const open = event.newState === 'open'; $('#menu-trigger').setAttribute('aria-expanded', String(open)); if (open) { positionMenu(); $('#plan-menu button').focus(); } });
$('#plan-menu').addEventListener('keydown', event => { if (event.key === 'Escape') { event.preventDefault(); $('#plan-menu').hidePopover(); $('#menu-trigger').focus(); } });
window.addEventListener('resize', () => { if ($('#plan-menu').matches(':popover-open')) positionMenu(); });
document.addEventListener('scroll', () => { if ($('#plan-menu').matches(':popover-open')) positionMenu(); }, true);
$('#node-selection').addEventListener('change', event => $('#graph-node').classList.toggle('is-selected', event.target.checked));
$('#node-warning').addEventListener('change', event => { $('#graph-warning').hidden = !event.target.checked; });
$('#show-grid').addEventListener('change', event => { $('.graph-world').style.backgroundImage = event.target.checked ? '' : 'none'; });
const links = $$('.sidebar nav a');
function updateNavigation() {
  const offset = innerWidth <= 600 ? 120 : 90;
  const current = $$('main>section').filter(section => section.getBoundingClientRect().top <= offset).at(-1) || $('main>section');
  links.forEach(link => { if (link.hash === `#${current.id}`) link.setAttribute('aria-current', 'location'); else link.removeAttribute('aria-current'); });
}
document.addEventListener('scroll', updateNavigation, {passive:true});
updateSwitches(); updateNavigation();
