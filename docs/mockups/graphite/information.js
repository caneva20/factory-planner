const $ = selector => document.querySelector(selector);
const dialog = $('#info-dialog');
const status = $('#preview-status');

const scenarios = {
  error: {
    kind: 'error', title: 'Unable to Export Plan',
    heading: "'Iron plates' could not be exported.",
    facts: [['Reason', 'The destination folder is read-only.'], ['Location', '/home/player/exports/iron-plates.json', 'mono']],
    note: ''
  },
  'error-long': {
    kind: 'error', title: 'Unable to Open Factory',
    heading: 'The factory manifest is not valid.',
    facts: [
      ['Reason', "Property 'definition.revision' is required but was not found at line 14, position 3 while reading the factory manifest."],
      ['Location', '/home/player/factories/a-very-long-folder-name-for-the-northern-works-factory-copy-final-v2/factory.json', 'mono']
    ],
    note: ''
  },
  autosave: {
    kind: 'warn', title: 'Autosave Failed',
    heading: 'Autosave could not write your plans.',
    facts: [['Reason', 'There is not enough space on the device.']],
    note: 'Autosave has stopped for this session.', caution: true
  },
  exported: {
    kind: 'info', title: 'Plan Exported',
    heading: "'Iron plates' was exported.",
    facts: [['Location', '/home/player/exports/iron-plates.json', 'mono']], note: ''
  },
  updated: {
    kind: 'info', title: 'Game Definition Updated',
    heading: 'The factory now uses revision 14.',
    facts: [['Revision', '12 → 14']], note: ''
  },
  current: {
    kind: 'info', title: 'Game Definition Up to Date',
    heading: 'This factory has the latest definition.',
    facts: [['Revision', '14'], ['Source', 'official-definitions']], note: ''
  },
  help: {
    kind: 'info', title: 'Factory Planner Help',
    heading: 'Working on the canvas',
    reference: true,
    facts: [
      ['Move nodes', 'Drag a node.'],
      ['Select', 'Drag empty space. Ctrl+click toggles a node. Ctrl+drag adds to the selection.'],
      ['Pan and zoom', 'Right-drag or middle-drag to pan. Mouse wheel to zoom.'],
      ['Connect', 'Drag from a port to a compatible port. Release on empty space to add a connected node.'],
      ['Change a route', 'Hover a connection, click its path to add a point, then drag points. Right-click a point or press Delete to remove it.']
    ],
    note: ''
  },
  about: {
    kind: 'brand', title: 'About Factory Planner',
    heading: 'Factory Planner',
    facts: [['Version', '1.4.0']], note: ''
  }
};

function show() {
  const s = scenarios[$('#scenario').value];
  document.documentElement.dataset.theme = $('#theme').value;
  $('#info-title').textContent = s.title;
  $('#info-heading').textContent = s.heading;
  const icon = $('#info-icon');
  icon.setAttribute('class', `icon kind ${s.kind}`);
  icon.querySelector('use').setAttribute('href', { error: '#i-error', info: '#i-info', warn: '#i-alert', brand: '#i-factory' }[s.kind]);
  const facts = $('#info-facts');
  facts.className = `facts${s.reference ? ' reference' : ''}`;
  facts.replaceChildren(...s.facts.map(([label, value, style]) => {
    const row = document.createElement('div');
    row.className = 'row';
    const dt = document.createElement('dt');
    dt.textContent = label;
    const dd = document.createElement('dd');
    dd.textContent = value;
    if (style) dd.className = style;
    row.append(dt, dd);
    return row;
  }));
  const note = $('#info-note');
  note.textContent = s.note;
  note.classList.toggle('caution', Boolean(s.caution));
  dialog.showModal();
  $('#close-button').focus();
}

function finish() {
  status.textContent = 'Closed. Nothing changed.';
  dialog.close();
}

$('#open-dialog').addEventListener('click', show);
$('#close-button').addEventListener('click', finish);
$('#close-dialog').addEventListener('click', finish);
dialog.addEventListener('close', () => $('#open-dialog').focus());
$('#scenario').addEventListener('change', () => { if (dialog.open) dialog.close(); show(); });
show();
