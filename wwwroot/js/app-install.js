(() => {
    'use strict';

    const panel = document.getElementById('appInstall');
    if (!panel) return;

    const action = panel.querySelector('[data-app-install-action]');
    const dismiss = panel.querySelector('[data-app-install-dismiss]');
    const help = panel.querySelector('[data-app-install-help]');
    const instructions = panel.querySelector('[data-app-install-instructions]');
    const isStandalone = () => window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
    const isMobile = () => window.matchMedia('(max-width: 800px)').matches &&
        (window.matchMedia('(pointer: coarse)').matches || /Android|iPhone|iPad|iPod/i.test(navigator.userAgent));
    const isAppleMobile = /iPhone|iPad|iPod/i.test(navigator.userAgent) ||
        (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    let installPrompt = null;
    let dismissed = false;
    let installed = false;

    try { dismissed = window.sessionStorage.getItem('app-install-dismissed') === '1'; } catch (_) { /* Storage may be unavailable. */ }

    function refresh() {
        panel.hidden = dismissed || installed || isStandalone() || !isMobile();
    }

    window.addEventListener('beforeinstallprompt', (event) => {
        event.preventDefault();
        installPrompt = event;
        refresh();
    });

    window.addEventListener('appinstalled', () => {
        installPrompt = null;
        installed = true;
        panel.hidden = true;
    });

    action.addEventListener('click', async () => {
        if (installPrompt) {
            const prompt = installPrompt;
            installPrompt = null;
            try {
                await prompt.prompt();
                const choice = await prompt.userChoice;
                if (choice.outcome === 'accepted') installed = true;
            } catch (_) {
                // A browser can decline the prompt. Keep manual instructions available.
            }
            refresh();
            return;
        }

        instructions.textContent = isAppleMobile()
            ? 'Tarayıcının Paylaş simgesine dokun, ardından “Ana Ekrana Ekle” seçeneğini seç. Seçenek görünmüyorsa Safari ile aç.'
            : 'Tarayıcı menüsünü (⋮) aç ve “Ana ekrana ekle” veya “Uygulamayı yükle” seçeneğini seç.';
        help.hidden = !help.hidden;
        action.setAttribute('aria-expanded', String(!help.hidden));
    });

    dismiss.addEventListener('click', () => {
        dismissed = true;
        panel.hidden = true;
        try { window.sessionStorage.setItem('app-install-dismissed', '1'); } catch (_) { /* Storage may be unavailable. */ }
    });

    window.addEventListener('resize', refresh);
    refresh();
})();
