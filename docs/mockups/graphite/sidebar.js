(() => {
  const $ = selector => document.querySelector(selector);
  const win = $('#window');
  const top = $('#panel-top');
  const body = $('#panel-body');
  const bottom = $('#panel-bottom');
  const status = $('#preview-status');
  const scenarioSelect = $('#scenario');
  const definitionSelect = $('#definition');
  const themeSelect = $('#theme');
  const checkOnOpen = $('#check-on-open');

  const factory = { name: 'Northern works', game: 'Satisfactory', version: '1.0', variant: 'Standard', revision: 12, latest: 14 };
  const manyNames = ['Iron plates', 'Copper wire', 'Circuit boards', 'Steel beams', 'Concrete', 'Plastic', 'Rubber', 'Fuel', 'Computers', 'Motors', 'Heavy frames', 'Turbo motors', 'Nuclear pasta', 'Fused frames'];
  const titles = { plans: 'Plans', trash: 'Trash', settings: 'Workspace settings' };

  const scenarios = {
    typical: {
      plans: [
        { name: 'Iron plates', nodes: 12, state: 'saved' },
        { name: 'Copper wire', nodes: 8, state: 'saved' },
        { name: 'Circuit boards', nodes: 15, state: 'saved' },
        { name: 'Plastics', nodes: 9, state: 'saved', mismatch: true }
      ],
      trash: [{ name: 'Old smelter', nodes: 5 }]
    },
    unsaved: {
      plans: [
        { name: 'Iron plates', nodes: 12, state: 'unsaved', problems: 2 },
        { name: 'Copper wire', nodes: 8, state: 'unsaved' },
        { name: 'Circuit boards', nodes: 15, state: 'saved' },
        { name: 'Steel beams', nodes: 3, state: 'draft' },
        { name: 'Plastics', unavailable: 'The plan file is missing.' }
      ],
      trash: [{ name: 'Old smelter', nodes: 5 }, { name: 'Test bench', nodes: 2 }]
    },
    many: {
      plans: manyNames.map((name, index) => ({ name, nodes: 4 + ((index * 7) % 14), state: index === 2 || index === 9 ? 'unsaved' : index === 11 ? 'draft' : 'saved' })),
      trash: []
    },
    empty: { plans: [], trash: [] }
  };

  const ui = { activity: 'plans', selected: 0, filter: '', sort: 'manual', definition: checkOnOpen.checked ? definitionSelect.value : 'unchecked', timer: 0 };

  const plansOf = () => scenarios[scenarioSelect.value].plans;
  const available = () => plansOf().filter(plan => !plan.unavailable);
  const unsavedCount = () => available().filter(plan => plan.state !== 'saved').length;
  const trashOf = () => scenarios[scenarioSelect.value].trash;
  const result = () => definitionSelect.value;

  function icon(name) { return `<svg class="icon" aria-hidden="true"><use href="#s-${name}"/></svg>`; }
  function escape(text) { return text.replace(/[&<>"]/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[char]); }
  function announce(message) { status.textContent = `${message} Nothing changed.`; }

  function detail(plan, isSelected) {
    const parts = [];
    if (plan.mismatch) parts.push('Version differs');
    if (isSelected && plan.problems) parts.push(`<span class="tag-problem">${plan.problems} problems</span>`);
    if (plan.state === 'unsaved') parts.push('<span class="tag-unsaved">Unsaved</span>');
    if (plan.state === 'draft') parts.push('<span class="tag-draft">Draft</span>');
    if (parts.length < 2 && !plan.mismatch) parts.push(`${plan.nodes} nodes`);
    return parts.join(' · ');
  }

  function glyph(plan, isSelected) {
    if (plan.mismatch || (isSelected && plan.problems)) return `<span class="plan-state warn" title="Needs attention">${icon('alert')}</span>`;
    return '';
  }

  function visiblePlans() {
    const term = ui.filter.trim().toLowerCase();
    let usable = available().filter(plan => plan.name.toLowerCase().includes(term));
    if (ui.sort === 'name') usable = [...usable].sort((a, b) => a.name.localeCompare(b.name));
    if (ui.sort === 'unsaved') usable = [...usable].sort((a, b) => Number(b.state !== 'saved') - Number(a.state !== 'saved'));
    return { usable, unavailable: term ? [] : plansOf().filter(plan => plan.unavailable) };
  }

  function unsavedBar() {
    const count = unsavedCount();
    return count > 0 ? `<div class="unsaved-bar"><span>${count} unsaved</span><button class="button compact" data-action="save-all">Save All</button></div>` : '';
  }

  function renderPlans() {
    const strip = `<div class="strip"><strong>${factory.name}</strong><small>${factory.game} · ${factory.version} · ${factory.variant}</small></div>`;
    if (plansOf().length === 0) {
      body.innerHTML = `${strip}<div class="empty">${icon('plans')}<strong>No plans yet</strong><button class="button primary" data-action="new">${icon('plus')}New plan</button></div>`;
      return;
    }
    const selectedPlan = available()[ui.selected];
    const { usable, unavailable } = visiblePlans();
    const tools = available().length >= 8
      ? `<div class="list-tools"><input type="search" id="filter" placeholder="Filter plans" aria-label="Filter plans" value="${escape(ui.filter)}"><select id="sort" aria-label="Sort plans"><option value="manual">Manual</option><option value="name">A–Z</option><option value="unsaved">Unsaved</option></select></div>`
      : '';
    const rows = usable.map(plan => {
      const isSelected = plan === selectedPlan;
      return `<button class="button plan${isSelected ? ' selected' : ''}" data-plan="${available().indexOf(plan)}" aria-pressed="${isSelected}">
        <span class="plan-thumb">${icon('plan')}</span>
        <span class="plan-text"><strong>${escape(plan.name)}</strong><small>${detail(plan, isSelected)}</small></span>
        ${glyph(plan, isSelected)}</button>`;
    }).join('');
    const none = usable.length === 0 ? '<p class="list-empty">No plans match.</p>' : '';
    const broken = unavailable.map(plan => `<div class="plan-unavailable"><strong>${escape(plan.name)}</strong><p>${escape(plan.unavailable)}</p><div class="row"><button class="button compact secondary" data-action="retry">Retry</button><button class="button compact danger" data-action="remove">Remove</button></div></div>`).join('');
    body.innerHTML = `${strip}${unsavedBar()}${tools}<div class="plans">${rows}${none}</div>${broken}`;
    const sort = $('#sort');
    if (sort) sort.value = ui.sort;
  }

  function renderTrash() {
    const items = trashOf();
    if (items.length === 0) {
      body.innerHTML = `<div class="empty">${icon('trash')}<strong>Trash is empty</strong></div>`;
      return;
    }
    const rows = items.map(item => `<div class="trash-row"><span class="plan-thumb">${icon('plan')}</span><span class="plan-text"><strong>${escape(item.name)}</strong><small>${item.nodes} nodes</small></span><button class="button compact secondary" data-action="restore">Restore</button></div>`).join('');
    body.innerHTML = `<div class="plans">${rows}</div>`;
  }

  function definitionRow() {
    const revision = factory.revision;
    const states = {
      unchecked: [`${revision}`, '', '<button class="button compact" data-action="check">Check</button>'],
      checking: [`${revision} <small>· Checking</small>`, '', `<button class="button compact spin" disabled aria-label="Checking">${icon('refresh')}</button>`],
      current: [`${revision} <small>· Latest</small>`, '', '<button class="button compact" data-action="check">Check</button>'],
      available: [`${revision} → ${factory.latest}`, 'available', '<button class="button compact primary" data-action="update">Update…</button>'],
      offline: [`${revision} <small>· Offline</small>`, 'offline', '<button class="button compact" data-action="check">Retry</button>']
    };
    const [text, kind, action] = states[ui.definition];
    return `<div class="row-item"><small>Revision</small><span class="value ${kind}">${text}</span>${action}</div>`;
  }

  function renderSettings() {
    const plan = available()[ui.selected];
    const current = plan
      ? `<div class="row-item"><small>Name</small><span class="value">${escape(plan.name)}</span><button class="button compact icon-button" data-action="rename-plan" aria-label="Rename plan" title="Rename plan">${icon('edit')}</button></div>
         <div class="row-item"><small>Settings</small><span class="value">Calculation</span><button class="button compact" data-action="calc">Edit…</button></div>`
      : '<div class="row-item plain"><small>Plan</small><span class="value">None selected</span></div>';
    body.innerHTML = `<div class="settings">
      <h3>${icon('factory')}Factory</h3>
      <div class="row-item"><small>Name</small><span class="value">${factory.name}</span><button class="button compact icon-button" data-action="rename-factory" aria-label="Rename factory" title="Rename factory">${icon('edit')}</button></div>
      <div class="row-item plain"><small>Game</small><span class="value">${factory.game}</span></div>
      <div class="row-item plain"><small>Version</small><span class="value">${factory.version}</span></div>
      <div class="row-item"><small>Variant</small><span class="value">${factory.variant}</span><button class="button compact" data-action="retarget" aria-label="Retarget factory">Retarget…</button></div>
      ${definitionRow()}
      <h3>${icon('plan')}Current plan</h3>
      ${current}
    </div>`;
  }

  function barBottom() {
    const update = ui.definition === 'available';
    const press = name => `aria-pressed="${ui.activity === name}"`;
    return `<nav class="bar" aria-label="Workspace navigation">
      <button class="button" data-activity="plans" ${press('plans')}>${icon('plans')}Plans</button>
      <button class="button" data-activity="trash" ${press('trash')} aria-label="Trash${trashOf().length ? `, ${trashOf().length}` : ''}">${icon('trash')}<span>Trash${trashOf().length ? ` <small>${trashOf().length}</small>` : ''}</span></button>
      <button class="button" data-activity="settings" ${press('settings')} aria-label="Workspace settings${update ? ', definition update available' : ''}" title="Workspace settings">${icon('settings')}Settings${update ? '<i class="dot" title="Definition update available"></i>' : ''}</button>
    </nav>`;
  }

  function newPlanButton() {
    return ui.activity === 'plans' ? `<button class="button compact icon-button" data-action="new" aria-label="New plan (Ctrl+N)" title="New plan (Ctrl+N)">${icon('plus')}</button>` : '';
  }

  function collapseButton() {
    return `<button class="button compact icon-button text" data-collapse aria-label="Collapse sidebar" title="Collapse sidebar">${icon('panel')}</button>`;
  }

  function renderChrome() {
    const count = unsavedCount();
    const update = ui.definition === 'available';
    const total = ui.activity === 'plans' ? plansOf().length : ui.activity === 'trash' ? trashOf().length : '';
    top.innerHTML = `<div class="panel-heading"><strong>${titles[ui.activity]}</strong><span class="panel-count">${total}</span>${newPlanButton()}${collapseButton()}</div>`;
    bottom.innerHTML = barBottom();
    $('#reopen-title').textContent = titles[ui.activity];
    $('#reopen-pill').hidden = count === 0;
    $('#reopen-pill').textContent = count;
    $('#reopen-dot').hidden = !update;
    const notes = [];
    if (count) notes.push(`${count} unsaved`);
    if (update) notes.push('definition update available');
    $('#reopen').setAttribute('aria-label', `Expand sidebar, ${titles[ui.activity]}${notes.length ? `, ${notes.join(', ')}` : ''}`);
    $('#reopen').title = `Expand sidebar${notes.length ? ` · ${notes.join(' · ')}` : ''}`;
  }

  function render() {
    document.documentElement.dataset.theme = themeSelect.value;
    renderChrome();
    if (ui.activity === 'plans') renderPlans();
    else if (ui.activity === 'trash') renderTrash();
    else renderSettings();
  }

  function runCheck() {
    ui.definition = 'checking';
    render();
    ui.timer = setTimeout(() => { ui.definition = result(); render(); }, 700);
  }

  scenarioSelect.addEventListener('change', () => { ui.selected = 0; ui.filter = ''; ui.sort = 'manual'; render(); });
  themeSelect.addEventListener('change', render);
  definitionSelect.addEventListener('change', () => {
    clearTimeout(ui.timer);
    if (ui.definition !== 'unchecked') ui.definition = result();
    render();
  });
  checkOnOpen.addEventListener('change', () => {
    document.querySelector('.setting-card .switch-value').textContent = checkOnOpen.checked ? 'On' : 'Off';
    clearTimeout(ui.timer);
    ui.definition = checkOnOpen.checked ? result() : 'unchecked';
    render();
  });
  $('#reopen').addEventListener('click', () => { win.classList.remove('collapsed'); document.querySelector('[data-collapse]').focus(); });

  const messages = {
    new: 'A new plan would be created.',
    'save-all': `Saved ${unsavedCount()} plans.`,
    retry: 'The plan would be reloaded.',
    remove: 'The plan reference would be removed after confirming.',
    restore: 'The plan would return to the factory.',
    'rename-factory': 'The rename dialog would open.',
    'rename-plan': 'The rename dialog would open.',
    calc: 'Calculation settings would open.',
    retarget: 'The retarget dialog would open, then ask where to save the copy.',
    update: 'The update confirmation would open.'
  };

  $('#panel').addEventListener('click', event => {
    const tab = event.target.closest('[data-activity]');
    if (tab) { ui.activity = tab.dataset.activity; render(); return; }
    if (event.target.closest('[data-collapse]')) { win.classList.add('collapsed'); $('#reopen').focus(); return; }
    const plan = event.target.closest('[data-plan]');
    if (plan) { ui.selected = Number(plan.dataset.plan); render(); return; }
    const action = event.target.closest('[data-action]')?.dataset.action;
    if (!action) return;
    if (action === 'check') { runCheck(); return; }
    announce(action === 'save-all' ? `Saved ${unsavedCount()} plans.` : messages[action]);
  });

  $('#panel').addEventListener('input', event => {
    if (event.target.id !== 'filter') return;
    ui.filter = event.target.value;
    const caret = event.target.selectionStart;
    renderPlans();
    const field = $('#filter');
    field.focus();
    field.setSelectionRange(caret, caret);
  });

  $('#panel').addEventListener('change', event => {
    if (event.target.id !== 'sort') return;
    ui.sort = event.target.value;
    renderPlans();
  });

  render();
})();
