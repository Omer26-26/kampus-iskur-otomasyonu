(() => {
    const table = document.querySelector('#puantaj'), menu = document.querySelector('#cellMenu');
    if (!table || !menu) return;
    let active = null, saving = false;
    const close = () => { menu.hidden = true; active = null; };
    table.addEventListener('click', event => {
        const cell = event.target.closest('.puantaj-cell');
        if (!cell || cell.disabled || saving) return;
        active = cell;
        document.querySelector('#leaveReceived').checked = false;
        menu.hidden = false;
        menu.querySelector('[data-value="E"]').disabled = cell.dataset.training !== 'true';
        menu.querySelector('[data-value="1"]').disabled = cell.dataset.training === 'true';
        const rect = cell.getBoundingClientRect();
        menu.style.left = `${Math.max(8, Math.min(rect.left, innerWidth - menu.offsetWidth - 8))}px`;
        menu.style.top = `${Math.max(8, Math.min(rect.bottom + 4, innerHeight - menu.offsetHeight - 8))}px`;
    });
    document.addEventListener('click', e => { if (!e.target.closest('.puantaj-cell') && !menu.contains(e.target) && !saving) close(); });
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && !saving) close(); });
    window.addEventListener('resize', close);
    menu.addEventListener('click', async event => {
        const option = event.target.closest('[data-value]');
        if (!option || option.disabled || !active || saving) return;
        const cell = active, row = cell.closest('tr'), message = document.querySelector('#saveMessage');
        if (option.dataset.value === 'İ' && !document.querySelector('#leaveReceived').checked) { message.textContent = 'İmzalı izin dilekçesinin teslim alındığını onaylayınız.'; message.className = 'alert alert-warning'; return; }
        saving = true; menu.querySelectorAll('button').forEach(b => b.disabled = true);
        cell.classList.add('saving');
        const body = new URLSearchParams({memberId: row.dataset.member, date: cell.dataset.date, week: cell.dataset.date, status: option.dataset.value, leaveReceived: document.querySelector('#leaveReceived').checked,
            __RequestVerificationToken: document.querySelector('#attendanceToken input').value});
        try {
            const response = await fetch(table.dataset.url, {method: 'POST', headers: {'Accept':'application/json', 'Content-Type':'application/x-www-form-urlencoded'}, body});
            if (response.redirected || !(response.headers.get('content-type') || '').includes('application/json')) throw new Error('Oturumunuzu kontrol edip sayfayı yenileyiniz.');
            const result = await response.json();
            if (!response.ok) throw new Error(result.error || 'Yoklama kaydedilemedi.');
            cell.dataset.status = result.status; cell.textContent = result.status;
            cell.className = `puantaj-cell ${{'1':'present','G':'absent','İ':'leave','E':'training','P':'planned','T':'planned'}[result.status] || 'empty'}`;
            row.querySelector('.remaining').textContent = result.remaining;
            row.querySelector('.row-total').textContent = [...row.querySelectorAll('.puantaj-cell')].filter(c => ['1','E'].includes(c.dataset.status)).length;
            const day = cell.dataset.day;
            table.querySelector(`.daily-total[data-day="${day}"]`).textContent = [...table.querySelectorAll(`.puantaj-cell[data-day="${day}"]`)].filter(c => c.dataset.status === '1').length;
            document.querySelector('#grandTotal').textContent = [...table.querySelectorAll('.daily-total')].reduce((sum,c) => sum + Number(c.textContent), 0);
            const head = table.querySelectorAll('thead th')[Number(day) + 2];
            if (option.dataset.value === '') { const completion = head.querySelector('span:last-child'); if (completion && ['✓','Açık'].includes(completion.textContent)) { completion.textContent = 'Açık'; completion.className = 'text-danger'; } }
            message.textContent = 'Yoklama kaydedildi. Değişiklik geçmişi ve uyarılar sayfa yenilendiğinde güncellenir.'; message.className = 'alert alert-success';
        } catch (error) { message.textContent = error.message; message.className = 'alert alert-danger'; }
        finally { saving = false; cell.classList.remove('saving'); close(); menu.querySelectorAll('button').forEach(b => b.disabled = false); }
    });
})();


