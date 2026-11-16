/* Scoped control behavior. No gallery IDs or application settings live here. */
window.initializeSettingsPatterns = function (root) {
  root.querySelectorAll('.switch').forEach(label => {
    const input = label.querySelector('input');
    const value = label.querySelector('.switch-value');
    const update = () => { value.textContent = input.checked ? 'On' : 'Off'; };
    input.addEventListener('change', update);
    update();
  });

  root.querySelectorAll('.segments[role=radiogroup]').forEach(group => {
    const options = [...group.querySelectorAll('[role=radio]')];
    function select(option) {
      options.forEach(item => {
        item.setAttribute('aria-checked', String(item === option));
        item.tabIndex = item === option ? 0 : -1;
      });
      group.dispatchEvent(new CustomEvent('setting-choice', { bubbles: true, detail: option.dataset.value }));
    }
    options.forEach(option => {
      option.addEventListener('click', () => select(option));
      option.addEventListener('keydown', event => {
        const keys = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End'];
        if (!keys.includes(event.key)) return;
        event.preventDefault();
        const index = options.indexOf(option);
        const next = event.key === 'Home' ? 0 : event.key === 'End' ? options.length - 1
          : (index + (['ArrowLeft', 'ArrowUp'].includes(event.key) ? -1 : 1) + options.length) % options.length;
        options[next].focus();
        select(options[next]);
      });
    });
  });

  root.querySelectorAll('[data-slider]').forEach(control => {
    const range = control.querySelector('input[type=range]');
    const number = control.querySelector('input[type=number]');
    const marks = [...control.querySelectorAll('[data-snap]')];
    const minimum = Number(range.min), maximum = Number(range.max);
    function update(value, notify) {
      value = Math.min(maximum, Math.max(minimum, value));
      range.value = value;
      if (number) number.value = value;
      control.style.setProperty('--progress', (value - minimum) / (maximum - minimum));
      marks.forEach(mark => mark.setAttribute('aria-pressed', String(Number(mark.dataset.snap) === value)));
      if (notify) control.dispatchEvent(new CustomEvent('setting-slider', { bubbles: true, detail: value }));
    }
    range.addEventListener('input', () => {
      const value = Number(range.value);
      const snap = Number(control.dataset.snapStep || 1);
      update(minimum + Math.round((value - minimum) / snap) * snap, true);
    });
    if (number) {
      number.addEventListener('input', () => {
        if (number.value !== '' && number.validity.valid) update(Number(number.value), true);
      });
      number.addEventListener('change', () => {
        update(number.value === '' ? Number(range.value) : Number(number.value), true);
      });
    }
    marks.forEach(mark => mark.addEventListener('click', () => update(Number(mark.dataset.snap), true)));
    update(Number(range.value), false);
  });
};
