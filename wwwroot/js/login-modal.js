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

        document.addEventListener('DOMContentLoaded', function() {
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
