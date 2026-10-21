(() => {
  const body = document.body;
  const openButton = document.querySelector('[data-sidebar-open]');
  const closeButtons = document.querySelectorAll('[data-sidebar-close]');

  openButton?.addEventListener('click', () => body.classList.add('sidebar-open'));
  closeButtons.forEach(button => button.addEventListener('click', () => body.classList.remove('sidebar-open')));

  document.addEventListener('keydown', event => {
    if (event.key === 'Escape') body.classList.remove('sidebar-open');
  });

  const searchInput = document.querySelector('[data-table-search]');
  const tableRows = document.querySelectorAll('[data-search-row]');
  searchInput?.addEventListener('input', event => {
    const term = event.target.value.toLocaleLowerCase('tr-TR').trim();
    tableRows.forEach(row => {
      row.hidden = term.length > 0 && !row.textContent.toLocaleLowerCase('tr-TR').includes(term);
    });
  });

  const uploadInput = document.querySelector('[data-upload-input]');
  const uploadName = document.querySelector('[data-upload-name]');
  uploadInput?.addEventListener('change', () => {
    if (uploadInput.files?.length && uploadName) {
      uploadName.textContent = uploadInput.files[0].name;
    }
  });

  document.querySelectorAll('.application-upload-form').forEach(form => {
    const input = form.querySelector('input[type="file"]');
    const label = form.querySelector('.application-file-picker');
    input?.addEventListener('change', () => {
      if (input.files?.length && label) label.firstChild.textContent = input.files[0].name;
    });
  });

  document.addEventListener('keydown', event => {
    if ((event.ctrlKey || event.metaKey) && event.key.toLocaleLowerCase('tr-TR') === 'k') {
      event.preventDefault();
      document.querySelector('.topbar-search input')?.focus();
    }
  });

  document.querySelectorAll('.segmented-control button').forEach(button => {
    button.addEventListener('click', () => {
      button.parentElement.querySelectorAll('button').forEach(item => item.classList.remove('active'));
      button.classList.add('active');
    });
  });

  const toastElement = document.getElementById('prototypeToast');
  const toastMessage = toastElement?.querySelector('[data-toast-message]');
  document.querySelectorAll('[data-prototype-action]').forEach(button => {
    button.addEventListener('click', () => {
      if (!toastElement || !toastMessage || !window.bootstrap) return;
      toastMessage.textContent = button.dataset.prototypeAction;
      window.setTimeout(() => bootstrap.Toast.getOrCreateInstance(toastElement).show(), 180);
    });
  });
})();
