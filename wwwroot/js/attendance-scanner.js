document.addEventListener('DOMContentLoaded', () => {
    const form = document.querySelector('[data-dynamic-qr]');
    if (!form) return;
    const start = form.querySelector('[data-qr-start]');
    const stopButton = form.querySelector('[data-qr-stop]');
    const camera = form.querySelector('[data-qr-camera]');
    const video = form.querySelector('[data-qr-video]');
    const payload = form.querySelector('[data-qr-payload]');
    const status = form.querySelector('[data-qr-camera-status]');
    const testPoster = form.querySelector('[data-qr-test-poster]');
    const canvas = document.createElement('canvas');
    const context = canvas.getContext('2d', {willReadFrequently:true});
    let stream, frame, generation = 0, lastRead = 0;
    function stop() {
        generation++;
        cancelAnimationFrame(frame);
        stream?.getTracks().forEach(track => track.stop());
        stream = null;
        video.srcObject = null;
        camera.hidden = true;
        stopButton.hidden = true;
        start.disabled = Boolean(form.dataset.busy);
    }
    start.addEventListener('click', async () => {
        if (testPoster) testPoster.hidden = false;
        if (form.dataset.busy || stream) return;
        form.querySelector('.program-feedback')?.remove();
        payload.value = '';
        if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
            status.textContent = 'Kamera için HTTPS bağlantısı ve kamera destekli bir tarayıcı gerekir. Telefonunuzda sitenin güvenli adresini açınız.';
            return;
        }
        if (!context || typeof window.jsQR !== 'function') {
            status.textContent = 'QR okuyucu yüklenemedi. Sayfayı yenileyip tekrar deneyiniz.';
            return;
        }
        const current = ++generation;
        start.disabled = true;
        stopButton.hidden = false;
        status.textContent = 'Kamera açılıyor. Kamera erişimine izin veriniz.';
        try {
            const media = await navigator.mediaDevices.getUserMedia({video:{facingMode:{ideal:'environment'}},audio:false});
            if (current !== generation) { media.getTracks().forEach(track => track.stop()); return; }
            stream = media;
            video.srcObject = media;
            camera.hidden = false;
            await video.play();
            if (current !== generation) return;
            status.textContent = 'Yetkilinin ekranındaki güncel dinamik QR kodunu kameraya gösteriniz.';
            function read(now) {
                if (current !== generation) return;
                if (video.readyState >= 2 && now - lastRead >= 150) {
                    lastRead = now;
                    canvas.width = Math.min(640, video.videoWidth);
                    canvas.height = Math.round(canvas.width * video.videoHeight / video.videoWidth);
                    if (canvas.width && canvas.height) {
                        context.drawImage(video,0,0,canvas.width,canvas.height);
                        const pixels = context.getImageData(0,0,canvas.width,canvas.height);
                        const code = window.jsQR(pixels.data,canvas.width,canvas.height,{inversionAttempts:'dontInvert'});
                        if (code) {
                            let scanned = code.data;
                            try {
                                const url = new URL(scanned);
                                scanned = url.origin === location.origin && url.pathname.toLowerCase() === '/program'
                                    ? url.searchParams.get('token') || '' : '';
                            } catch { /* Elle gösterilen imzalı kod da okunabilir. */ }
                            if (!/^[0-9a-fA-F]{32}\.\d+\.[0-9a-fA-F]{64}$/.test(scanned)) status.textContent = 'Geçerli dinamik İŞKUR kodu bulunamadı. Yetkilinin ekranındaki kodu okutunuz.';
                            else {
                                stop();
                                payload.value = scanned;
                                status.textContent = 'QR okundu. Konum ve yoklama saati kontrol ediliyor.';
                                form.requestSubmit();
                                return;
                            }
                        }
                    }
                }
                frame = requestAnimationFrame(read);
            }
            frame = requestAnimationFrame(read);
        } catch (error) {
            if (current !== generation) return;
            stop();
            status.textContent = error.name === 'NotAllowedError'
                ? 'Kamera izni verilmedi. Tarayıcı ayarlarından kamera erişimine izin veriniz.'
                : 'Kamera açılamadı. Kamerayı kullanan diğer uygulamaları kapatıp tekrar deneyiniz.';
        }
    });
    stopButton.addEventListener('click', () => { stop(); payload.value = ''; status.textContent = 'Kamera kapatıldı.'; });
    window.addEventListener('pagehide', stop);
    document.addEventListener('visibilitychange', () => { if (document.hidden) stop(); });
});
