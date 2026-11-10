/* Local-only interactions for the unapproved layout and overlay study. */
'use strict';

const byId = id => document.getElementById(id);
let toastTimer;
function announce(message) {
  clearTimeout(toastTimer);
  byId('study-toast').querySelector('span').textContent = message;
  byId('study-toast').hidden = false;
  toastTimer = setTimeout(() => { byId('study-toast').hidden = true; }, 5000);
}
byId('dismiss-toast').addEventListener('click', () => { byId('study-toast').hidden = true; });
document.querySelectorAll('[data-notice]').forEach(button => button.addEventListener('click', () => announce(button.dataset.notice)));

// Native dialogs own modality and focus trapping. Keep their trigger for focus return.
const dialogTriggers = new WeakMap();
function openDialog(id, trigger) {
  const dialog = byId(id);
  dialogTriggers.set(dialog, trigger);
  if (id === 'rename-dialog') {
    byId('rename-input').value = byId('utility-name').value;
    byId('rename-input').removeAttribute('aria-invalid');
    byId('rename-error').hidden = true;
  }
  dialog.showModal();
  if (id === 'rename-dialog') { byId('rename-input').focus(); byId('rename-input').select(); }
}
document.querySelectorAll('[data-dialog]').forEach(button => button.addEventListener('click', () => openDialog(button.dataset.dialog, button)));
document.querySelectorAll('[data-close]').forEach(button => button.addEventListener('click', () => button.closest('dialog').close()));
document.querySelectorAll('dialog').forEach(dialog => dialog.addEventListener('close', () => {
  dialog.querySelectorAll(':popover-open').forEach(popup => popup.hidePopover());
  if (document.activeElement === document.body || dialog.contains(document.activeElement)) {
    dialogTriggers.get(dialog)?.focus();
  }
}));
byId('rename-form').addEventListener('submit', event => {
  event.preventDefault();
  const name = byId('rename-input').value.trim();
  byId('rename-error').hidden = Boolean(name);
  byId('rename-input').setAttribute('aria-invalid', String(!name));
  if (!name) { byId('rename-input').focus(); return; }
  byId('utility-name').value = name;
  byId('rename-dialog').close();
  announce(`Rename preview: “${name}”. No file changed.`);
});
byId('confirm-remove').addEventListener('click', () => {
  byId('remove-dialog').close();
  announce('Removal confirmed in the example only. Nothing was deleted.');
});
const planNames = ['Iron plates', 'Copper plates', 'Steel production', 'Green circuits', 'Red circuits', 'Plastic bars', 'Sulfur', 'Batteries', 'Engines', 'Electric engines', 'Low density structures', 'Processing units', 'Rocket fuel', 'Concrete', 'Rails', 'Oil processing', 'Power generation', 'Science packs'];
for (const [index, name] of planNames.entries()) {
  const row = document.createElement('div');
  const title = document.createElement('span'); title.textContent = name;
  const count = document.createElement('small'); count.textContent = `${index ? index + 3 : 0} nodes`;
  row.append(title, count); byId('long-plan-list').append(row);
}

// Top-layer popovers avoid clipping, including when their trigger belongs to a modal.
let popupOwner = null;
let activePopup = null;
let popupPoint = null;
function positionPopup() {
  if (!activePopup) return;
  const bounds = popupOwner.getBoundingClientRect();
  const popup = activePopup.getBoundingClientRect();
  const x = popupPoint?.x ?? bounds.left;
  const below = popupPoint?.y ?? bounds.bottom + 6;
  const above = (popupPoint?.y ?? bounds.top) - popup.height - 6;
  const top = below + popup.height <= innerHeight - 12 ? below : Math.max(12, above);
  activePopup.style.left = `${Math.max(12, Math.min(x, innerWidth - popup.width - 12))}px`;
  activePopup.style.top = `${Math.min(top, Math.max(12, innerHeight - popup.height - 12))}px`;
}
function showPopup(id, owner, point = null) {
  if (activePopup) {
    const same = activePopup.id === id && popupOwner === owner;
    activePopup.hidePopover();
    if (same) return;
  }
  const popup = byId(id);
  // Reparent under the modal so its controls are not inert behind showModal().
  const modal = owner.closest('dialog');
  (modal || document.body).append(popup);
  popupOwner = owner;
  popupPoint = point;
  activePopup = popup;
  owner.setAttribute('aria-expanded', 'true');
  popup.showPopover();
  positionPopup();
  popup.querySelector('button:not(:disabled)')?.focus();
}
document.querySelectorAll('[data-popup]').forEach(button => button.addEventListener('click', () => showPopup(button.dataset.popup, button)));
document.querySelectorAll('[popover]').forEach(popup => {
  popup.addEventListener('beforetoggle', event => {
    if (event.newState !== 'closed' || activePopup !== popup) return;
    popupOwner?.setAttribute('aria-expanded', 'false');
    activePopup = null;
  });
  popup.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
      event.preventDefault(); event.stopPropagation();
      const owner = popupOwner; popup.hidePopover(); owner?.focus(); return;
    }
    if (popup.getAttribute('role') !== 'menu') return;
    const items = [...popup.querySelectorAll('button:not(:disabled)')];
    const index = items.indexOf(document.activeElement);
    let next;
    if (event.key === 'ArrowDown') next = (index + 1) % items.length;
    if (event.key === 'ArrowUp') next = (index - 1 + items.length) % items.length;
    if (event.key === 'Home') next = 0;
    if (event.key === 'End') next = items.length - 1;
    if (next !== undefined) { event.preventDefault(); items[next].focus(); }
    if (event.key === 'Tab') { popup.hidePopover(); popupOwner?.focus(); }
  });
});
document.querySelectorAll('[data-hide-popup]').forEach(button => button.addEventListener('click', () => {
  const owner = popupOwner; button.closest('[popover]').hidePopover(); owner?.focus();
}));
document.querySelectorAll('[role=menuitem]:not(:disabled)').forEach(button => button.addEventListener('click', () => {
  const owner = popupOwner;
  button.closest('[popover]').hidePopover();
  if (button.dataset.nextDialog) openDialog(button.dataset.nextDialog, owner);
  else { owner?.focus(); if (button.dataset.menuAction) announce(button.dataset.menuAction); }
}));
addEventListener('resize', positionPopup);
addEventListener('scroll', positionPopup, true);
const contextTarget = byId('context-target');
contextTarget.addEventListener('contextmenu', event => { event.preventDefault(); showPopup('actions-menu', contextTarget, { x: event.clientX, y: event.clientY }); });
contextTarget.addEventListener('keydown', event => {
  if ((event.shiftKey && event.key === 'F10') || event.key === 'ContextMenu') { event.preventDefault(); showPopup('actions-menu', contextTarget); }
});
document.querySelectorAll('.tooltip-anchor').forEach(anchor => {
  anchor.addEventListener('keydown', event => { if (event.key === 'Escape') { anchor.classList.add('tooltip-dismissed'); event.stopPropagation(); } });
  anchor.addEventListener('mouseleave', () => anchor.classList.remove('tooltip-dismissed'));
  anchor.addEventListener('focusout', () => anchor.classList.remove('tooltip-dismissed'));
});

// Window states are confined to the illustrated desktop, never the browser window.
const mainWindow = byId('main-window');
const utilityWindow = byId('utility-window');
function closeUtility(restoreFocus = true) {
  utilityWindow.hidden = true; mainWindow.classList.remove('is-inactive');
  if (restoreFocus) byId('show-utility').focus();
}
function openUtility() {
  restoreMainWindow(); utilityWindow.hidden = false;
  mainWindow.classList.add('is-inactive'); byId('utility-name').focus();
}
function restoreMainWindow() {
  mainWindow.hidden = false; byId('window-placeholder').hidden = true;
}
byId('show-utility').addEventListener('click', openUtility);
byId('menu-utility').addEventListener('click', openUtility);
byId('close-utility').addEventListener('click', () => closeUtility());
byId('utility-done').addEventListener('click', () => closeUtility());
byId('reopen-window').addEventListener('click', restoreMainWindow);
byId('restore-window').addEventListener('click', () => {
  closeUtility(false); restoreMainWindow();
  byId('desktop-stage').classList.remove('is-maximized');
  document.querySelector('[data-window-action=maximize]').setAttribute('aria-pressed', 'false');
  utilityWindow.style.left = ''; utilityWindow.style.top = ''; utilityWindow.style.right = '';
});
document.querySelectorAll('[data-window-action]').forEach(button => button.addEventListener('click', () => {
  if (button.dataset.windowAction === 'maximize') {
    const maximized = byId('desktop-stage').classList.toggle('is-maximized');
    button.setAttribute('aria-pressed', String(maximized));
    button.setAttribute('aria-label', maximized ? 'Restore example window size' : 'Maximize example window');
    return;
  }
  closeUtility(false); mainWindow.hidden = true; byId('window-placeholder').hidden = false;
  byId('window-placeholder-label').textContent = button.dataset.windowAction === 'close' ? 'Example window closed. The gallery remains open.' : 'Example window minimized.';
  byId('reopen-window').focus();
}));
mainWindow.addEventListener('pointerdown', () => mainWindow.classList.remove('is-inactive'));
utilityWindow.addEventListener('pointerdown', () => mainWindow.classList.add('is-inactive'));
utilityWindow.addEventListener('keydown', event => { if (event.key === 'Escape') closeUtility(); });
let dragOffset = null;
byId('utility-drag').addEventListener('pointerdown', event => {
  if (event.target.closest('button')) return;
  const bounds = utilityWindow.getBoundingClientRect();
  dragOffset = { x: event.clientX - bounds.left, y: event.clientY - bounds.top };
  byId('utility-drag').setPointerCapture(event.pointerId);
});
byId('utility-drag').addEventListener('pointermove', event => {
  if (!dragOffset) return;
  const stage = byId('desktop-stage').getBoundingClientRect();
  utilityWindow.style.right = 'auto';
  utilityWindow.style.left = `${Math.max(4, Math.min(event.clientX - stage.left - dragOffset.x, stage.width - utilityWindow.offsetWidth - 4))}px`;
  utilityWindow.style.top = `${Math.max(4, Math.min(event.clientY - stage.top - dragOffset.y, stage.height - utilityWindow.offsetHeight - 4))}px`;
});
for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) byId('utility-drag').addEventListener(type, () => { dragOffset = null; });
document.querySelectorAll('.workspace-plan').forEach(button => button.addEventListener('click', () => {
  document.querySelectorAll('.workspace-plan').forEach(row => { row.classList.toggle('selected', row === button); row.setAttribute('aria-pressed', String(row === button)); });
  const name = button.firstChild.textContent.trim();
  document.querySelector('.breadcrumb strong').textContent = name;
  byId('canvas-title').textContent = name;
  byId('canvas-description').textContent = name === 'Iron plates' ? 'Add a machine to begin this plan.' : 'Existing nodes omitted in this layout study.';
}));

// Inspector selection, native-style roving tabs, and bounded pointer/keyboard resizing.
document.querySelectorAll('[data-product]').forEach(button => button.addEventListener('click', () => {
  document.querySelectorAll('[data-product]').forEach(row => row.setAttribute('aria-pressed', String(row === button)));
  byId('inspector-title').textContent = button.dataset.product;
  byId('inspector-rate').textContent = `${button.querySelector('strong').textContent} / min`;
}));
const tabs = [...document.querySelectorAll('[role=tab]')];
function selectTab(tab) {
  for (const item of tabs) {
    const selected = item === tab;
    item.setAttribute('aria-selected', String(selected)); item.tabIndex = selected ? 0 : -1;
    byId(item.getAttribute('aria-controls')).hidden = !selected;
  }
}
tabs.forEach((tab, index) => {
  tab.addEventListener('click', () => selectTab(tab));
  tab.addEventListener('keydown', event => {
    let next;
    if (event.key === 'ArrowRight') next = (index + 1) % tabs.length;
    if (event.key === 'ArrowLeft') next = (index - 1 + tabs.length) % tabs.length;
    if (event.key === 'Home') next = 0;
    if (event.key === 'End') next = tabs.length - 1;
    if (next !== undefined) { event.preventDefault(); selectTab(tabs[next]); tabs[next].focus(); }
  });
});
byId('toggle-inspector').addEventListener('click', event => {
  const hidden = !byId('inspector').hidden;
  byId('inspector').hidden = hidden; byId('splitter').hidden = hidden;
  byId('split-demo').classList.toggle('inspector-hidden', hidden);
  event.currentTarget.setAttribute('aria-expanded', String(!hidden));
  event.currentTarget.textContent = hidden ? 'Show inspector' : 'Hide inspector';
});
function resizeInspector(value) {
  const size = Math.max(26, Math.min(48, value));
  byId('split-demo').style.setProperty('--inspector-size', `${size}%`);
  byId('splitter').setAttribute('aria-valuenow', String(Math.round(size)));
}
byId('splitter').addEventListener('keydown', event => {
  const value = Number(byId('splitter').getAttribute('aria-valuenow'));
  if (['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) {
    event.preventDefault();
    resizeInspector(event.key === 'Home' ? 26 : event.key === 'End' ? 48 : value + (event.key === 'ArrowLeft' ? 2 : -2));
  }
});
let resizing = false;
byId('splitter').addEventListener('pointerdown', event => { resizing = true; byId('splitter').setPointerCapture(event.pointerId); });
byId('splitter').addEventListener('pointermove', event => {
  if (!resizing) return;
  const bounds = byId('split-demo').getBoundingClientRect();
  resizeInspector(100 * (bounds.right - event.clientX) / bounds.width);
});
for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) byId('splitter').addEventListener(type, () => { resizing = false; });

let scanTimer;
function stopScan() { clearInterval(scanTimer); byId('start-scan').disabled = false; byId('cancel-scan').disabled = true; }
byId('start-scan').addEventListener('click', () => {
  clearInterval(scanTimer);
  byId('scan-progress').value = 0; byId('scan-percent').textContent = '0%';
  byId('scan-label').textContent = 'Scanning example catalog…';
  byId('start-scan').disabled = true; byId('cancel-scan').disabled = false;
  scanTimer = setInterval(() => {
    const value = Math.min(100, byId('scan-progress').value + 10);
    byId('scan-progress').value = value; byId('scan-percent').textContent = `${value}%`;
    if (value === 100) { stopScan(); byId('scan-label').textContent = 'Example scan complete'; announce('Example catalog scan complete.'); }
  }, 240);
});
byId('cancel-scan').addEventListener('click', () => { stopScan(); byId('scan-label').textContent = 'Example scan cancelled'; announce('Example scan cancelled. You can restart it.'); });
byId('retry-example').addEventListener('click', event => {
  const recovered = byId('recovery-notice').classList.toggle('success');
  byId('recovery-notice').classList.toggle('error', !recovered);
  byId('recovery-notice').querySelector('use').setAttribute('href', recovered ? '#i-check' : '#i-warning');
  byId('recovery-notice').querySelector('strong').textContent = recovered ? 'Example folder available' : 'Example folder unavailable';
  byId('recovery-notice').querySelector('p').textContent = recovered ? 'Recovery simulated. No folder was accessed.' : 'The factory could not be read. Check its location and try again.';
  event.currentTarget.textContent = recovered ? 'Show error again' : 'Simulate recovery';
});
function filterProducts() {
  const query = byId('empty-search').value.trim().toLowerCase();
  const matches = ['Iron plates', 'Copper plates', 'Steel plates'].filter(name => name.toLowerCase().includes(query));
  byId('search-result').querySelector('strong').textContent = matches.length ? matches.join(', ') : 'No matching products';
  byId('search-result').querySelector('p').textContent = matches.length ? `${matches.length} example product${matches.length === 1 ? '' : 's'} available.` : 'Try another name or clear the filter. Your plan is unchanged.';
}
byId('empty-search').addEventListener('input', filterProducts);
byId('clear-search').addEventListener('click', () => { byId('empty-search').value = ''; filterProducts(); byId('empty-search').focus(); });

const navLinks = [...document.querySelectorAll('.sidebar nav a')];
const sectionObserver = new IntersectionObserver(entries => {
  const visible = entries.filter(entry => entry.isIntersecting).sort((a, b) => a.boundingClientRect.top - b.boundingClientRect.top);
  if (!visible.length) return;
  for (const link of navLinks) {
    if (link.hash === `#${visible[0].target.id}`) link.setAttribute('aria-current', 'location');
    else link.removeAttribute('aria-current');
  }
}, { rootMargin: '-120px 0px -55% 0px', threshold: 0 });
document.querySelectorAll('main > section').forEach(section => sectionObserver.observe(section));
