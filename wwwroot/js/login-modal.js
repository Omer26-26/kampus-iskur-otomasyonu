function switchLoginRole(role) {
            var btnStudent = document.getElementById('roleBtnStudent');
            var btnAdmin = document.getElementById('roleBtnAdmin');
            var paneStudent = document.getElementById('paneStudentLogin');
            var paneAdmin = document.getElementById('paneAdminLogin');
            var leftPanel = document.getElementById('ogrpostaLeftPanel');
            var systemTitle = document.getElementById('leftSystemTitle');
            var systemDesc = document.getElementById('leftSystemDesc');

            if (!btnStudent || !btnAdmin || !paneStudent || !paneAdmin) return;

            if (role === 'student') {
                btnStudent.classList.add('active');
                btnAdmin.classList.remove('active');
                paneStudent.classList.add('active');
                paneAdmin.classList.remove('active');

                if (leftPanel) {
                    leftPanel.classList.remove('su-theme-staff');
                    leftPanel.classList.add('su-theme-student');
                }
                if (systemTitle) systemTitle.textContent = "İŞKUR Otomasyonu";
                if (systemDesc) systemDesc.textContent = "Güvenli ve kolay erişilebilir üniversite İŞKUR başvuru ve yönetim sistemine hoş geldiniz.";
            } else {
                btnAdmin.classList.add('active');
                btnStudent.classList.remove('active');
                paneAdmin.classList.add('active');
                paneStudent.classList.remove('active');

                if (leftPanel) {
                    leftPanel.classList.remove('su-theme-student');
                    leftPanel.classList.add('su-theme-staff');
                }
                if (systemTitle) systemTitle.textContent = "Personel İŞKUR Otomasyonu";
                if (systemDesc) systemDesc.textContent = "Güvenli ve kolay erişilebilir üniversite İŞKUR başvuru ve yönetim sistemine hoş geldiniz.";
            }
        }

        function togglePassVisibility(inputId, btn) {
            var input = document.getElementById(inputId);
            if (!input) return;
            var icon = btn.querySelector('i');
            var showing = input.type === 'password';
            btn.setAttribute('aria-pressed', String(showing));
            btn.setAttribute('aria-label', showing ? 'Parolayı gizle' : 'Parolayı göster');
            if (input.type === 'password') {
                input.type = 'text';
                if (icon) {
                    icon.classList.remove('fa-eye');
                    icon.classList.add('fa-eye-slash');
                }
            } else {
                input.type = 'password';
                if (icon) {
                    icon.classList.remove('fa-eye-slash');
                    icon.classList.add('fa-eye');
                }
            }
        }

        function initializeStaffQuickLogin() {
            var container = document.getElementById('staffQuickLogin');
            if (!container) return;
            var list = container.querySelector('[data-staff-quick-list]');
            var usernameInput = document.getElementById('adminLoginUsername');
            var passwordInput = document.getElementById('adminLoginPass');
            if (!list || !usernameInput || !passwordInput) return;

            var storageKey = 'iskur.staffQuickLogin.v1';
            var entries = [];
            try {
                var saved = JSON.parse(window.localStorage.getItem(storageKey) || '[]');
                if (Array.isArray(saved)) entries = saved;
            } catch (_) { /* Private browsing can disable local storage. */ }
            entries = entries.filter(function(entry) {
                return entry && typeof entry.username === 'string' &&
                    /^(?:[a-z0-9]+(?:[._+-][a-z0-9]+)*@selcuk\.edu\.tr|[0-9]{9})$/.test(entry.username) &&
                    typeof entry.label === 'string' && entry.label.length <= 200;
            }).slice(0, 8);

            var newUsername = container.dataset.newStaffUsername || '';
            var newLabel = container.dataset.newStaffLabel || '';
            if (/^(?:[a-z0-9]+(?:[._+-][a-z0-9]+)*@selcuk\.edu\.tr|[0-9]{9})$/.test(newUsername)) {
                entries = [{ username: newUsername, label: newLabel || newUsername }]
                    .concat(entries.filter(function(entry) { return entry.username !== newUsername; }))
                    .slice(0, 8);
                try { window.localStorage.setItem(storageKey, JSON.stringify(entries)); } catch (_) { /* Keep the current-page shortcut. */ }
            }

            function render() {
                list.replaceChildren();
                container.hidden = entries.length === 0;
                entries.forEach(function(entry) {
                    var button = document.createElement('button');
                    button.type = 'button';
                    button.className = 'su-demo-account';
                    button.setAttribute('aria-label', entry.label + ' hesabının kullanıcı adını doldur');
                    var label = document.createElement('strong');
                    label.textContent = entry.label;
                    var username = document.createElement('span');
                    username.textContent = entry.username;
                    var icon = document.createElement('i');
                    icon.className = 'fa-solid fa-arrow-right';
                    icon.setAttribute('aria-hidden', 'true');
                    button.append(label, username, icon);
                    button.addEventListener('click', function() {
                        switchLoginRole('admin');
                        usernameInput.value = entry.username;
                        passwordInput.value = '';
                        passwordInput.focus();
                    });
                    list.append(button);
                });
            }
            container.querySelector('[data-staff-quick-clear]')?.addEventListener('click', function() {
                entries = [];
                try { window.localStorage.removeItem(storageKey); } catch (_) { /* Nothing else to clear. */ }
                render();
            });
            render();
        }

        document.addEventListener('DOMContentLoaded', function() {
            initializeStaffQuickLogin();
            document.querySelectorAll('[data-quick-student-no]').forEach(function(button) {
                button.addEventListener('click', function() {
                    switchLoginRole('student');
                    var studentNo = document.getElementById('studentLoginEmail');
                    var password = document.getElementById('studentLoginPass');
                    if (studentNo) studentNo.value = button.dataset.quickStudentNo || '';
                    if (password) password.focus();
                });
            });
            var loginModal = document.getElementById('suLoginModal');
            if (loginModal && loginModal.dataset.openStaff === 'true') {
                switchLoginRole('admin');
                bootstrap.Modal.getOrCreateInstance(loginModal).show();
            }
            else if (loginModal && loginModal.dataset.openStudent === 'true') {
                switchLoginRole('student');
                bootstrap.Modal.getOrCreateInstance(loginModal).show();
            }
        });
