const root = document.documentElement;
const windowEl = document.getElementById('window');
const rows = [...document.querySelectorAll('#recent-list .row')];
const count = document.getElementById('count');
const empty = document.getElementById('empty');

document.getElementById('variant').addEventListener('change', event => {
  windowEl.dataset.variant = event.target.value;
});

document.getElementById('theme').addEventListener('change', event => {
  root.dataset.theme = event.target.value;
});

document.getElementById('filter').addEventListener('input', event => {
  const query = event.target.value.trim().toLowerCase();
  let shown = 0;
  for (const row of rows) {
    const match = row.dataset.name.toLowerCase().includes(query);
    row.hidden = !match;
    if (match) shown++;
  }
  count.textContent = shown;
  empty.hidden = shown !== 0;
});

for (const button of document.querySelectorAll('.row-actions button[aria-label="Forget"]')) {
  button.addEventListener('click', () => {
    const row = button.closest('.row');
    row.remove();
    rows.splice(rows.indexOf(row), 1);
    count.textContent = rows.filter(item => !item.hidden).length;
  });
}
