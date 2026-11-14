(() => {
  const workspace = document.querySelector('#workspace');
  const canvas = document.querySelector('#canvas');
  const graph = document.querySelector('#production-graph');
  const content = document.querySelector('#panel-content');
  const stateControl = document.querySelector('#study-state');
  const gameIcons = [
    { id: 'iron-plate', name: 'Iron plate' },
    { id: 'iron-gear-wheel', name: 'Iron gear wheel' },
    { id: 'copper-cable', name: 'Copper cable' },
    { id: 'electronic-circuit', name: 'Electronic circuit' },
    { id: 'advanced-circuit', name: 'Advanced circuit' },
    { id: 'plastic-bar', name: 'Plastic bar' },
    { id: 'assembling-machine-2', name: 'Assembling machine 2' },
  ];
  const plans = [
    { name: 'Iron plates', detail: '3 nodes', state: 'Saved', icon: 'iron-plate' },
    { name: 'Copper plates', detail: '3 nodes', state: 'Modified', icon: 'copper-cable' },
    { name: 'New plan', detail: '0 nodes', state: 'Draft', icon: 'assembling-machine-2' },
  ];
  let selectedPlan = 0;
  let activity = 'plans';
  let zoom = 1;
  let statusTimer;

  function icon(name) {
    return `<svg class="icon" aria-hidden="true"><use href="#w-${name}"/></svg>`;
  }

  function gameIcon(id) {
    return `<img class="plan-icon" src="../../../FactoryPlanner.GraphitePreview/Assets/Nodes/${id}.png" width="32" height="32" alt="">`;
  }

  function openIconPicker() {
    closePopups();
    const popup = document.querySelector('#plan-icon-picker');
    popup.querySelector('h3').textContent = `Icon for ${plans[selectedPlan].name}`;
    popup.querySelector('.game-icon-options').innerHTML = gameIcons.map(item => `<button class="button" data-game-icon="${item.id}" aria-pressed="${item.id === plans[selectedPlan].icon}">${gameIcon(item.id)}<span>${item.name}</span></button>`).join('');
    const source = content.querySelector(`[data-plan-menu="${selectedPlan}"]`);
    source.focus();
    popup.showPopover({ source });
    positionPopup(popup, source);
    popup.querySelector('[aria-pressed="true"]').focus();
  }

  function announce(message) {
    const status = document.querySelector('#mockup-status');
    status.textContent = message;
    status.hidden = false;
    clearTimeout(statusTimer);
    statusTimer = setTimeout(() => { status.hidden = true; }, 3500);
  }

  function setZoom(value) {
    zoom = Math.max(.25, Math.min(2, value));
    graph.style.setProperty('--zoom', zoom);
    document.querySelector('#zoom-reset').textContent = `${Math.round(zoom * 100)}%`;
    document.querySelector('#zoom-out').disabled = zoom <= .25;
    document.querySelector('#zoom-in').disabled = zoom >= 2;
  }

  function fitGraph() {
    setZoom(Math.min(1, (canvas.clientWidth - 48) / 1100, (canvas.clientHeight - 120) / 500));
  }

  function renderPanel() {
    const title = { plans: 'Plans', trash: 'Trash', settings: 'Workspace settings' }[activity];
    document.querySelector('#panel-title').textContent = title;
    document.querySelector('.reopen-panel span').textContent = title;
    document.querySelector('.panel-count').textContent = activity === 'plans' ? '4' : '';
    document.querySelector('#new-plan').hidden = activity !== 'plans';
    document.querySelectorAll('[data-activity]').forEach(button => {
      if (button.hasAttribute('aria-pressed')) button.setAttribute('aria-pressed', String(button.dataset.activity === activity));
    });
    if (activity === 'plans') {
      content.innerHTML = plans.map((plan, index) => `<div class="plan-entry ${index === selectedPlan ? 'selected' : ''}"><button class="plan-select" data-plan="${index}" aria-pressed="${index === selectedPlan}" title="${plan.name}">${gameIcon(plan.icon)}<span><strong>${plan.name}</strong><small>${plan.detail} · ${plan.state}</small></span></button><button class="button compact icon-button text row-actions" data-plan-menu="${index}" aria-label="Actions for ${plan.name}" title="Plan actions">${icon('settings')}</button></div>`).join('') + '<div class="plan-unavailable"><strong>Legacy smelting</strong><p>Game definition unavailable</p><button class="button compact" data-demo="Retry is illustrative. No game definition was loaded.">Retry</button> <button class="button compact text" data-demo="Remove is illustrative. No files changed.">Remove</button></div>';
    } else if (activity === 'trash') {
      content.innerHTML = '<div class="trash-study"><strong>Old iron setup</strong><p>Moved to Trash</p><button class="button compact" data-demo="Restore is illustrative. No files changed.">Restore</button></div>';
    } else {
      content.innerHTML = `<section class="metadata-study" aria-labelledby="factory-settings"><h3 id="factory-settings">${icon('factory')}Factory</h3><div><span class="field-label">Name</span><strong>North works</strong><br><button class="button compact" data-demo="Rename factory would open here.">Rename factory</button></div><div><span class="field-label">Game definition</span>Factorio · 2.0<br><small>Base game</small></div></section><section class="metadata-study" aria-labelledby="current-plan-settings"><h3 id="current-plan-settings" tabindex="-1">${icon('plans')}Current plan</h3><div><span class="field-label">Name</span><strong>${plans[selectedPlan].name}</strong><br><button class="button compact" data-demo="Rename plan would open here.">Rename plan</button></div>${stateControl.value === 'mismatch' ? '<p class="settings-warning">Game definition changed. Review this plan.</p>' : ''}<p>Plan settings are illustrative in this layout study.</p></section>`;
    }
  }

  function selectPlan(index) {
    selectedPlan = index;
    document.querySelectorAll('.current-plan').forEach(label => {
      label.textContent = plans[index].name;
      label.title = plans[index].name;
    });
    stateControl.value = index === 2 ? 'empty' : 'normal';
    updateState();
    renderPanel();
  }

  function updateState() {
    const state = stateControl.value;
    document.querySelector('.mismatch-banner').hidden = state !== 'mismatch';
    document.querySelector('.issue-footer').hidden = state !== 'issues';
    document.querySelector('.empty-canvas').hidden = state !== 'empty';
    graph.hidden = state === 'empty';
    document.querySelector('#zoom-fit').disabled = state === 'empty';
    if (activity === 'settings') renderPanel();
    requestAnimationFrame(fitGraph);
  }

  function showActivity(next) {
    activity = next;
    workspace.classList.remove('panel-collapsed');
    renderPanel();
    requestAnimationFrame(fitGraph);
  }

  function closePopups() {
    workspace.querySelectorAll(':popover-open').forEach(popup => popup.hidePopover());
  }

  document.querySelector('#minimum-width').addEventListener('click', event => {
    const active = workspace.classList.toggle('minimum');
    event.currentTarget.setAttribute('aria-pressed', String(active));
  });

  document.querySelector('#file-menu').innerHTML = ['Open Factory', 'Close Factory', 'Save', 'Save All', 'Save Factory As', 'Update Game Definition', 'Retarget Factory', 'Import Plan', 'Import Plans From Factory', 'Application settings', 'Exit'].map(label => label === 'Application settings' ? '<hr><button data-application-settings>Application settings</button><hr>' : `<button data-demo="${label} is illustrative. No files changed.">${label}</button>`).join('');

  document.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (!button) return;
    if (button.hasAttribute('data-demo')) {
      closePopups();
      announce(button.dataset.demo);
    }
    if (button.hasAttribute('data-activity')) {
      closePopups();
      showActivity(button.dataset.activity);
      if (button.dataset.section) document.getElementById(button.dataset.section).focus();
    }
    if (button.hasAttribute('data-application-settings')) {
      closePopups();
      const source = document.querySelector('[popovertarget="file-menu"]');
      const popup = document.querySelector('#application-settings');
      popup.showPopover({ source });
      positionPopup(popup, source);
      popup.querySelector('[aria-pressed="true"]').focus();
    }
    if (button.hasAttribute('data-theme')) {
      document.querySelectorAll('[data-theme]').forEach(option => option.setAttribute('aria-pressed', String(option === button)));
      document.querySelector('#theme-preview-note').textContent = `${button.dataset.theme} selected. This mockup previews dark graphite only; preferences are not saved.`;
    }
    if (button.hasAttribute('data-collapse')) {
      workspace.classList.toggle('panel-collapsed');
      renderPanel();
      requestAnimationFrame(fitGraph);
      const target = workspace.classList.contains('panel-collapsed') ? document.querySelector('.reopen-panel') : document.querySelector('[data-collapse]');
      target.focus();
    }
    if (button.hasAttribute('data-plan')) selectPlan(Number(button.dataset.plan));
    if (button.hasAttribute('data-change-icon')) openIconPicker();
    if (button.hasAttribute('data-game-icon')) {
      plans[selectedPlan].icon = button.dataset.gameIcon;
      closePopups();
      renderPanel();
      content.querySelector(`[data-plan-menu="${selectedPlan}"]`).focus();
      announce(`Icon changed for ${plans[selectedPlan].name}. Nothing was saved.`);
    }
    if (button.hasAttribute('data-plan-menu')) {
      const index = Number(button.dataset.planMenu);
      selectPlan(index);
      const source = content.querySelector(`[data-plan-menu="${index}"]`);
      const popup = document.querySelector('#plan-actions');
      popup.showPopover({ source });
      positionPopup(popup, source);
    }
  });

  function positionPopup(popup, source) {
    const rect = source.getBoundingClientRect();
    popup.style.left = `${Math.max(8, Math.min(rect.left, window.innerWidth - popup.offsetWidth - 8))}px`;
    const below = rect.bottom + 6;
    popup.style.top = `${Math.max(8, below + popup.offsetHeight < window.innerHeight - 8 ? below : rect.top - popup.offsetHeight - 6)}px`;
  }

  document.querySelectorAll('[popovertarget]').forEach(trigger => {
    const popup = document.getElementById(trigger.getAttribute('popovertarget'));
    trigger.addEventListener('click', () => requestAnimationFrame(() => {
      if (popup.matches(':popover-open')) positionPopup(popup, trigger);
    }));
  });

  document.querySelectorAll('[popover]').forEach(popup => {
    popup.addEventListener('keydown', event => {
      const buttons = [...popup.querySelectorAll('button:not(:disabled), input')];
      if (popup.id === 'plan-icon-picker' && ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(event.key)) {
        event.preventDefault();
        const step = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -3, ArrowDown: 3 }[event.key];
        buttons[(buttons.indexOf(document.activeElement) + step + buttons.length) % buttons.length].focus();
        return;
      }
      if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key) || !buttons.length) return;
      event.preventDefault();
      const current = buttons.indexOf(document.activeElement);
      const index = event.key === 'Home' ? 0 : event.key === 'End' ? buttons.length - 1 : (current + (event.key === 'ArrowDown' ? 1 : -1) + buttons.length) % buttons.length;
      buttons[index].focus();
    });
  });

  document.querySelector('#zoom-in').addEventListener('click', () => setZoom(zoom + .1));
  document.querySelector('#zoom-out').addEventListener('click', () => setZoom(zoom - .1));
  document.querySelector('#zoom-reset').addEventListener('click', () => setZoom(1));
  document.querySelector('#zoom-fit').addEventListener('click', fitGraph);
  document.querySelector('#new-plan').addEventListener('click', () => { selectPlan(2); announce('Showing the draft plan example. Nothing was saved.'); });
  document.querySelector('#add-goal').addEventListener('click', () => { stateControl.value = 'normal'; updateState(); announce('Showing the example production chain. The recipe picker is outside this study.'); });
  stateControl.addEventListener('change', updateState);
  document.querySelectorAll('.view-option input').forEach(input => input.addEventListener('change', () => {
    input.closest('.switch').querySelector('.switch-value').textContent = input.checked ? 'On' : 'Off';
    canvas.classList.toggle('grid-off', !document.querySelector('#grid-switch').checked);
    document.querySelector('#canvas-readout').hidden = !document.querySelector('#coordinates-switch').checked;
  }));
  new ResizeObserver(() => { closePopups(); fitGraph(); }).observe(canvas);
  renderPanel();
  updateState();
})();
