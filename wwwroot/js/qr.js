(() => {
    const output = document.getElementById('qr');
    if (!output) return;
    const status = document.getElementById('status');
    const token = document.getElementById('token');
    let expires = 0, nextAttempt = 0, busy = false, controller, timer;
    const clear = () => { output.replaceChildren(); token.textContent = ''; expires = 0; };
    async function refresh() {
        if (busy || document.hidden || Date.now() < nextAttempt) return;
        busy = true;
        controller = new AbortController();
        const timeout = setTimeout(() => controller.abort(), 10000);
        output.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(output.dataset.tokenUrl, {cache:'no-store', signal:controller.signal});
            if (!response.ok) throw new Error(response.status === 401 || response.status === 403
                ? 'Oturum veya erişim yetkisi geçersiz. Yeniden giriş yapınız.' : 'QR zaman aralığı kapalı.');
            const data = await response.json();
            if (typeof data.svg !== 'string' || typeof data.token !== 'string' || !Number.isFinite(data.expires) || data.expires <= Date.now()/1000)
                throw new Error('QR kodunun süresi doldu. Yeni kod bekleniyor.');
            output.innerHTML = data.svg;
            token.textContent = data.token;
            expires = data.expires;
            status.textContent = 'Yeni kod hazır.';
        } catch (error) {
            clear();
            status.textContent = error instanceof TypeError || error.name === 'AbortError'
                ? 'Sunucuya bağlanılamadı. Beş saniye sonra tekrar denenecek.' : error.message;
            nextAttempt = Date.now() + 5000;
        } finally {
            clearTimeout(timeout);
            busy = false;
            output.removeAttribute('aria-busy');
        }
    }
    function tick() {
        const remaining = Math.max(0, expires - Math.floor(Date.now()/1000));
        if (!remaining) { clear(); refresh(); }
        else status.textContent = remaining + ' saniye sonra yenilenecek';
    }
    function start() { clearInterval(timer); timer = setInterval(tick, 1000); refresh(); }
    window.addEventListener('pagehide', () => { clearInterval(timer); controller?.abort(); clear(); });
    window.addEventListener('pageshow', event => { if (event.persisted) start(); });
    start();
})();
