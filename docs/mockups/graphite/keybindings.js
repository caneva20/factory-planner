(() => {
  const actions = [
    { id: 'OpenSettings', name: 'Open or close settings', category: 'Application', scope: 'app', def: 'Control+OemComma' },
    { id: 'CreateNew', name: 'New factory or plan', category: 'File', scope: 'app', def: 'Control+N' },
    { id: 'OpenFactory', name: 'Open factory', category: 'File', scope: 'app', def: 'Control+O' },
    { id: 'Save', name: 'Save plan', category: 'File', scope: 'app', def: 'Control+S' },
    { id: 'SaveAll', name: 'Save all plans', category: 'File', scope: 'app', def: 'Control+Shift+S' },
    { id: 'RotateNodes', name: 'Rotate selected nodes', category: 'Editor', scope: 'editor', def: 'R' },
    { id: 'DeleteNodes', name: 'Delete selected nodes', category: 'Editor', scope: 'editor', def: 'Delete' },
    { id: 'GroupNodes', name: 'Group selected nodes', category: 'Editor', scope: 'editor', def: 'Control+G' },
    { id: 'FitToContent', name: 'Fit view to content', category: 'Editor', scope: 'editor', def: 'Control+D0' }
  ];

  // Same naming the application would use; the stored form keeps the enum names.
  const keyLabels = {
    OemComma: ',', OemPeriod: '.', OemMinus: '-', OemPlus: '=', Oem1: ';', Oem2: '/', Oem3: '`', Oem4: '[', Oem5: '\\', Oem6: ']', Oem7: "'",
    Delete: 'Del', Back: 'Backspace', Return: 'Enter', Space: 'Space', Prior: 'Page Up', Next: 'Page Down',
    Up: '↑', Down: '↓', Left: '←', Right: '→', Tab: 'Tab', Home: 'Home', End: 'End', Insert: 'Ins'
  };
  const modLabels = { Control: 'Ctrl', Alt: 'Alt', Shift: 'Shift', Meta: 'Meta' };
  const modOrder = ['Control', 'Alt', 'Shift', 'Meta'];

  const keyName = (key, code) => {
    const byCode = { Comma: 'OemComma', Period: 'OemPeriod', Minus: 'OemMinus', Equal: 'OemPlus', Semicolon: 'Oem1', Slash: 'Oem2', Backquote: 'Oem3', BracketLeft: 'Oem4', Backslash: 'Oem5', BracketRight: 'Oem6', Quote: 'Oem7' };
    if (byCode[code]) return byCode[code];
    if (/^Digit\d$/.test(code)) return 'D' + code[5];
    if (/^Numpad\d$/.test(code)) return 'NumPad' + code[6];
    if (key === ' ') return 'Space';
    if (key === 'Backspace') return 'Back';
    if (key === 'Enter') return 'Return';
    if (key === 'PageUp') return 'Prior';
    if (key === 'PageDown') return 'Next';
    if (key.startsWith('Arrow')) return key.slice(5);
    return key.length === 1 ? key.toUpperCase() : key;
  };

  const parts = gesture => {
    if (!gesture) return null;
    const tokens = gesture.split('+');
    const key = tokens.pop();
    const label = /^D\d$/.test(key) ? key[1] : /^NumPad\d$/.test(key) ? 'Num ' + key[6] : keyLabels[key] ?? key;
    return [...tokens.map(m => modLabels[m]), label];
  };

  const keycaps = gesture => {
    const list = parts(gesture);
    if (!list) return '<span class="unbound">Unbound</span>';
    return '<span class="keys">' + list.map(p => `<kbd class="key">${p}</kbd>`).join('<span class="plus">+</span>') + '</span>';
  };

  const text = gesture => parts(gesture)?.join(' + ') ?? 'Unbound';

  const info = id => actions.find(a => a.id === id);

  function mount(host) {
    const variant = host.dataset.variant;
    const state = { bindings: Object.fromEntries(actions.map(a => [a.id, a.def])), capturing: null, notice: '', error: '', filter: '' };

    const holder = (gesture, except) => actions.find(a => a.id !== except && state.bindings[a.id] === gesture);

    const row = a => {
      const g = state.bindings[a.id];
      const rec = state.capturing === a.id;
      const custom = g !== a.def;
      const shown = rec ? '<span class="recording">Press a shortcut…</span>' : keycaps(g);
      const name = a.name;
      if (variant === 'a') return `<div class="kb-row ${rec ? 'is-recording' : ''}"><span class="name">${name}</span><span>${shown}</span><span class="actions">
        <button class="button compact secondary" data-act="change" data-id="${a.id}" aria-label="${rec ? 'Cancel changing' : 'Change'} shortcut for ${name}">${rec ? 'Cancel' : 'Change'}</button>
        <button class="button compact secondary" data-act="clear" data-id="${a.id}" aria-label="Clear shortcut for ${name}" ${g ? '' : 'disabled'}>Clear</button>
        <button class="button compact secondary" data-act="reset" data-id="${a.id}" aria-label="Reset shortcut for ${name}" ${custom ? '' : 'disabled'}>Reset</button></span></div>`;
      if (variant === 'b') return `<div class="kb-row ${rec ? 'is-recording' : ''}"><span class="name">${name}</span>
        <button class="shortcut-btn" data-act="change" data-id="${a.id}" aria-label="Change shortcut for ${name}. Currently ${text(g)}">${shown}</button><span class="actions">
        <button class="icon-btn" data-act="clear" data-id="${a.id}" aria-label="Clear shortcut for ${name}" title="Clear" ${g ? '' : 'disabled'}>×</button>
        <button class="icon-btn" data-act="reset" data-id="${a.id}" aria-label="Reset shortcut for ${name}" title="Reset to ${text(a.def)}" ${custom ? '' : 'disabled'}>↺</button></span></div>`;
      return `<div class="kb-row ${rec ? 'is-recording' : ''}"><span class="name">${name}${custom ? '<span class="badge">Custom</span>' : ''}</span><span>${shown}</span><span class="actions">
        <button class="button compact secondary" data-act="change" data-id="${a.id}" aria-label="${rec ? 'Cancel changing' : 'Change'} shortcut for ${name}">${rec ? 'Cancel' : 'Change'}</button>
        <button class="icon-btn" data-act="clear" data-id="${a.id}" aria-label="Clear shortcut for ${name}" title="Clear" ${g ? '' : 'disabled'}>×</button>
        <button class="icon-btn" data-act="reset" data-id="${a.id}" aria-label="Reset shortcut for ${name}" title="Reset" ${custom ? '' : 'disabled'}>↺</button></span></div>`;
    };

    const render = () => {
      const visible = actions.filter(a => !state.filter || (a.name + ' ' + text(state.bindings[a.id])).toLowerCase().includes(state.filter));
      const groups = [...new Set(visible.map(a => a.category))];
      let body = `<p class="kb-notice" role="status" ${state.notice ? '' : 'hidden'}>${state.notice}</p><p class="kb-error" role="alert" ${state.error ? '' : 'hidden'}>${state.error}</p>`;
      if (variant === 'c') {
        body += `<div class="kb-toolbar"><input type="search" placeholder="Filter shortcuts" aria-label="Filter shortcuts" value="${state.filter}" data-filter><button class="button compact secondary" data-act="resetall">Reset all</button></div>
          <div class="kb-list"><div class="kb-head"><span>Action</span><span>Shortcut</span><span></span></div>${visible.map(row).join('') || '<p class="unbound" style="padding:12px 10px">No shortcuts match.</p>'}</div>`;
      } else {
        body += `<p class="kb-hint">Choose Change, then press the new shortcut. Esc cancels.</p>` + groups.map(g => `<h3 class="group-heading">${g}</h3>${visible.filter(a => a.category === g).map(row).join('')}`).join('');
      }
      host.innerHTML = `<header class="window-heading"><strong>Settings</strong><span>Factory Planner</span></header>
        <div class="window-content"><nav class="settings-nav" aria-label="Settings categories"><button type="button">General</button><button type="button">Canvas</button><button type="button">Definitions</button><button type="button" aria-current="page">Keybindings</button><button type="button">Advanced</button></nav>
        <div class="settings-content"><section><h2>Keybindings</h2>${body}</section></div></div>
        <footer class="window-footer"><span>Preferences save automatically</span></footer>`;
      const filter = host.querySelector('[data-filter]');
      if (filter && state.focusFilter) { filter.focus(); filter.setSelectionRange(filter.value.length, filter.value.length); }
    };

    host.addEventListener('input', e => {
      if (e.target.matches('[data-filter]')) { state.filter = e.target.value.toLowerCase(); state.focusFilter = true; render(); }
    });

    host.addEventListener('click', e => {
      const button = e.target.closest('[data-act]');
      if (!button) return;
      state.focusFilter = false;
      const id = button.dataset.id;
      const act = button.dataset.act;
      state.error = '';
      if (act === 'change') {
        const starting = state.capturing !== id;
        state.capturing = starting ? id : null;
        if (starting) state.notice = '';
      } else if (act === 'clear') {
        state.capturing = null; state.bindings[id] = null; state.notice = '';
      } else if (act === 'reset') {
        state.capturing = null;
        const a = info(id);
        const other = holder(a.def, id);
        if (other) { state.bindings[other.id] = null; state.notice = `${text(a.def)} was in use by “${other.name}”, which is now unbound.`; } else state.notice = '';
        state.bindings[id] = a.def;
      } else if (act === 'resetall') {
        actions.forEach(a => { state.bindings[a.id] = a.def; });
        state.capturing = null; state.notice = '';
      }
      render();
      host.querySelector(`[data-act="${act}"][data-id="${id}"]`)?.focus();
    });

    host.addEventListener('keydown', e => {
      if (!state.capturing) return;
      if (['Control', 'Shift', 'Alt', 'Meta'].includes(e.key)) return;
      e.preventDefault();
      e.stopPropagation();
      const a = info(state.capturing);
      if (e.key === 'Escape' && !e.ctrlKey && !e.altKey && !e.shiftKey && !e.metaKey) { state.capturing = null; state.error = ''; render(); return; }
      const mods = modOrder.filter(m => e[{ Control: 'ctrlKey', Alt: 'altKey', Shift: 'shiftKey', Meta: 'metaKey' }[m]]);
      const gesture = [...mods, keyName(e.key, e.code)].join('+');
      if (e.key === 'Escape') state.error = 'Escape is reserved for closing and cancelling.';
      else if (a.scope === 'app' && !mods.some(m => m !== 'Shift')) state.error = 'Application shortcuts need Ctrl, Alt or Meta, so typing in a text box does not trigger them.';
      else {
        const other = holder(gesture, a.id);
        if (other) { state.bindings[other.id] = null; state.notice = `${text(gesture)} was in use by “${other.name}”, which is now unbound.`; } else state.notice = '';
        state.bindings[a.id] = gesture;
        state.capturing = null; state.error = '';
      }
      const id = a.id;
      render();
      host.querySelector(`[data-act="change"][data-id="${id}"]`)?.focus();
    }, true);

    render();
  }

  document.querySelectorAll('.kb-demo').forEach(mount);
})();
