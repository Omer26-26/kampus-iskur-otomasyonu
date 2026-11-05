// site.js - İŞKUR Gençlik Programı Interactivity

document.addEventListener('DOMContentLoaded', function () {
    // 1. Category Switcher Logic
    const categoryCards = document.querySelectorAll('.category-select-card');
    const categoryInput = document.getElementById('applicationTypeInput');
    const yurtDocsSection = document.getElementById('docsYurttaKalan');
    const nonYurtDocsSection = document.getElementById('docsYurttaKalmayan');
    function showDocumentCategory(type) {
        const stayingInDorm = type !== 'YURTTA_KALMAYAN';
        if (yurtDocsSection) {
            yurtDocsSection.classList.toggle('d-none', !stayingInDorm);
            yurtDocsSection.querySelectorAll('input[type="file"]').forEach(input => input.disabled = !stayingInDorm);
        }
        if (nonYurtDocsSection) {
            nonYurtDocsSection.classList.toggle('d-none', stayingInDorm);
            nonYurtDocsSection.querySelectorAll('input[type="file"]').forEach(input => input.disabled = stayingInDorm);
        }
    }
    if (categoryInput) {
        showDocumentCategory(categoryInput.value);
        categoryCards.forEach(card => card.classList.toggle('selected', card.getAttribute('data-category') === categoryInput.value));
    }

    categoryCards.forEach(card => {
        card.addEventListener('click', function () {
            categoryCards.forEach(c => c.classList.remove('selected'));
            this.classList.add('selected');
            const type = this.getAttribute('data-category');
            if (categoryInput) {
                categoryInput.value = type;
            }

            showDocumentCategory(type);
        });
    });

    // 2. File Upload Dropzone Handling
    const dropzones = document.querySelectorAll('.file-dropzone');
    dropzones.forEach(zone => {
        const input = zone.querySelector('input[type="file"]');
        const feedbackContainer = zone.querySelector('.file-feedback');

        if (!input) return;

        zone.addEventListener('click', (e) => {
            if (e.target !== input) {
                input.click();
            }
        });

        zone.addEventListener('dragover', (e) => {
            e.preventDefault();
            zone.classList.add('dragover');
        });

        zone.addEventListener('dragleave', () => {
            zone.classList.remove('dragover');
        });

        zone.addEventListener('drop', (e) => {
            e.preventDefault();
            zone.classList.remove('dragover');
            if (e.dataTransfer.files.length > 0) {
                input.files = e.dataTransfer.files;
                updateFileFeedback(input, feedbackContainer);
            }
        });

        input.addEventListener('change', () => {
            updateFileFeedback(input, feedbackContainer);
        });
    });

    function updateFileFeedback(input, container) {
        if (!container) return;
        if (!input.files || input.files.length === 0) {
            container.innerHTML = '';
            return;
        }

        if (input.files.length === 1) {
            const f = input.files[0];
            const sizeKb = Math.round(f.size / 1024);
            container.innerHTML = `
                <div class="file-selected-badge mt-2">
                    <i class="bi bi-file-earmark-check-fill text-success"></i>
                    <span class="fw-semibold">${escapeHtml(f.name)}</span>
                    <span class="text-muted small">(${sizeKb} KB)</span>
                </div>
            `;
        } else {
            let listHtml = `<div class="mt-2 text-start small">`;
            for (let i = 0; i < input.files.length; i++) {
                const f = input.files[i];
                const sizeKb = Math.round(f.size / 1024);
                listHtml += `
                    <div class="file-selected-badge me-1 mb-1">
                        <i class="bi bi-file-earmark-check-fill text-success"></i>
                        <span>${escapeHtml(f.name)}</span> (${sizeKb} KB)
                    </div>`;
            }
            listHtml += `</div>`;
            container.innerHTML = listHtml;
        }
    }

    // 3. Multi-Step Wizard Flow
    const stepContents = document.querySelectorAll('.wizard-step-content');
    const stepIndicators = document.querySelectorAll('.wizard-step-item');
    let currentStep = 1;

    window.goToStep = function (stepNumber) {
        // Validate if going forward
        if (stepNumber > currentStep) {
            if (!validateStep(currentStep)) {
                return;
            }
        }

        currentStep = stepNumber;

        stepContents.forEach((sc, idx) => {
            if (idx + 1 === currentStep) {
                sc.classList.remove('d-none');
            } else {
                sc.classList.add('d-none');
            }
        });

        stepIndicators.forEach((ind, idx) => {
            ind.classList.remove('active', 'completed');
            if (idx + 1 === currentStep) {
                ind.classList.add('active');
            } else if (idx + 1 < currentStep) {
                ind.classList.add('completed');
            }
        });

        window.scrollTo({ top: 150, behavior: 'smooth' });
    };

    function validateStep(step) {
        if (step === 1) {
            const tc = document.getElementById('TcNo')?.value?.trim();
            const ad = document.getElementById('FirstName')?.value?.trim();
            const soyad = document.getElementById('LastName')?.value?.trim();
            const phone = document.getElementById('Phone')?.value?.trim();
            const email = document.getElementById('Email')?.value?.trim();
            const studentNo = document.getElementById('StudentNo')?.value?.trim();
            const faculty = document.getElementById('Faculty')?.value?.trim();
            const department = document.getElementById('Department')?.value?.trim();
            const iban = document.getElementById('Iban')?.value?.trim();

            if (!tc || tc.length !== 11 || !/^[1-9][0-9]{10}$/.test(tc)) {
                alert('Lütfen geçerli bir 11 haneli T.C. Kimlik Numarası giriniz.');
                return false;
            }
            if (!ad || !soyad) {
                alert('Lütfen Ad ve Soyad alanlarını doldurunuz.');
                return false;
            }
            if (!phone || !email) {
                alert('Lütfen iletişim bilgilerinizi (Telefon ve E-posta) eksiksiz giriniz.');
                return false;
            }
            if (!studentNo || !faculty || !department) {
                alert('Lütfen öğrenci bilgilerinizi (Öğrenci No, Fakülte ve Bölüm) giriniz.');
                return false;
            }
            if (!iban || iban.length < 15) {
                alert('Lütfen geçerli bir IBAN numarası giriniz.');
                return false;
            }
        }
        return true;
    }

    // 4. Copy to Clipboard Utility
    window.copyToClipboard = function (text, btnElement) {
        navigator.clipboard.writeText(text).then(() => {
            const originalHtml = btnElement.innerHTML;
            btnElement.innerHTML = '<i class="bi bi-check-lg"></i> Kopyalandı!';
            btnElement.classList.add('btn-success');
            btnElement.classList.remove('btn-outline-primary', 'btn-primary');
            setTimeout(() => {
                btnElement.innerHTML = originalHtml;
                btnElement.classList.remove('btn-success');
                btnElement.classList.add('btn-outline-primary');
            }, 2000);
        });
    };

    function escapeHtml(text) {
        if (!text) return '';
        return text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
    }
});

// Make scrollable data tables available to keyboard users.
document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('.table-responsive').forEach(region => {
        region.tabIndex = 0;
        region.setAttribute('role', 'region');
        region.setAttribute('aria-label', 'Tablo veya takvim; geniş içeriği yatay kaydırabilirsiniz');
    });
    document.querySelectorAll('.category-select-card').forEach(card => {
        card.tabIndex = 0;
        card.setAttribute('role', 'button');
        card.addEventListener('keydown', event => {
            if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); card.click(); }
        });
    });
});

// The mobile workspace uses one short navigation bar and a full, accessible menu.
document.addEventListener('DOMContentLoaded', () => {
    const drawer = document.getElementById('program-sidebar');
    const opener = document.querySelector('[data-mobile-menu-open]');
    const backdrop = document.querySelector('.program-mobile-backdrop');
    if (!drawer || !opener || !backdrop) return;
    const mobile = window.matchMedia('(max-width: 767px)');
    const closeButton = drawer.querySelector('[data-mobile-menu-close]');
    function setOpen(open, returnFocus = false) {
        const active = mobile.matches && open;
        drawer.classList.toggle('is-open', active);
        backdrop.hidden = !active;
        opener.setAttribute('aria-expanded', String(active));
        drawer.setAttribute('aria-hidden', String(mobile.matches && !active));
        drawer.inert = mobile.matches && !active;
        document.body.classList.toggle('program-menu-open', active);
        if (active) closeButton?.focus();
        else if (returnFocus && mobile.matches) opener.focus();
    }
    opener.addEventListener('click', () => setOpen(true));
    drawer.querySelectorAll('[data-mobile-menu-close]').forEach(button => button.addEventListener('click', () => setOpen(false, true)));
    backdrop.addEventListener('click', () => setOpen(false, true));
    drawer.querySelectorAll('a').forEach(link => link.addEventListener('click', () => setOpen(false)));
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && drawer.classList.contains('is-open')) setOpen(false, true);
        if (event.key !== 'Tab' || !drawer.classList.contains('is-open')) return;
        const focusable = [...drawer.querySelectorAll('a,button')].filter(element => !element.disabled);
        if (!focusable.length) return;
        if (event.shiftKey && document.activeElement === focusable[0]) {
            event.preventDefault(); focusable.at(-1).focus();
        } else if (!event.shiftKey && document.activeElement === focusable.at(-1)) {
            event.preventDefault(); focusable[0].focus();
        }
    });
    mobile.addEventListener('change', () => setOpen(false));
    setOpen(false);
});
