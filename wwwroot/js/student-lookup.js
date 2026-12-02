document.addEventListener('DOMContentLoaded', () => {
    const searchDialog = document.getElementById('student-search-dialog');
    const detailDialog = document.getElementById('student-detail-dialog');
    if (!searchDialog || !detailDialog) return;

    const input = document.getElementById('student-search-input');
    const status = searchDialog.querySelector('[data-student-search-status]');
    const results = searchDialog.querySelector('[data-student-search-results]');
    const pages = searchDialog.querySelector('[data-student-search-pages]');
    const pageList = pages.querySelector('ul');
    const navigation = [...document.querySelectorAll('#program-sidebar nav a[href]')]
        .map(link => ({ text: link.textContent.trim().replace(/\s+/g, ' '), href: link.href }));
    const detailContent = detailDialog.querySelector('[data-student-detail-content]');
    let searchTimer;
    let pendingSearch;
    let pendingDetail;
    let previousFocus;

    function openSearch() {
        if (!searchDialog.open) previousFocus = document.activeElement;
        if (detailDialog.open) detailDialog.close();
        if (!searchDialog.open) searchDialog.showModal();
        input.focus();
        input.select();
        if (input.value.trim().length >= 2) search();
    }

    async function search() {
        pendingSearch?.abort();
        const term = input.value.trim();
        results.replaceChildren();
        pageList.replaceChildren();
        pages.hidden = true;
        if (term.length < 2) {
            status.textContent = 'Aramak için en az 2 karakter yazın.';
            return;
        }
        const matchingPages = navigation.filter(page => page.text.toLocaleLowerCase('tr-TR')
            .includes(term.toLocaleLowerCase('tr-TR'))).slice(0, 6);
        for (const page of matchingPages) {
            const item = document.createElement('li');
            const link = document.createElement('a');
            link.href = page.href;
            link.textContent = page.text;
            const arrow = document.createElement('span');
            arrow.textContent = '→';
            arrow.setAttribute('aria-hidden', 'true');
            link.append(arrow);
            item.append(link);
            pageList.append(item);
        }
        pages.hidden = matchingPages.length === 0;
        status.textContent = 'Aranıyor…';
        const request = new AbortController();
        pendingSearch = request;
        try {
            const url = new URL('/ProgramStudentLookup/Search', location.origin);
            url.searchParams.set('q', term);
            const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store', signal: request.signal });
            if (!response.ok) throw new Error(response.status === 401 ? 'Oturum sona erdi. Yeniden giriş yapın.' : 'Arama yapılamadı.');
            const rows = await response.json();
            if (request !== pendingSearch) return;
            status.textContent = rows.length || matchingPages.length
                ? `${rows.length} öğrenci, ${matchingPages.length} sayfa bulundu.`
                : 'Yetki alanınızda eşleşen öğrenci veya sayfa yok.';
            for (const row of rows) {
                const item = document.createElement('li');
                const button = document.createElement('button');
                button.type = 'button';
                if (row.id) button.dataset.studentDetailId = row.id;
                else button.dataset.studentDetailStudentId = row.studentId;
                const name = document.createElement('strong');
                name.textContent = row.name;
                const description = document.createElement('small');
                description.textContent = `${row.studentNo} · ${row.department} · ${row.unit}`;
                button.append(name, description);
                item.append(button);
                results.append(item);
            }
        } catch (error) {
            if (error.name !== 'AbortError') status.textContent = error.message;
        }
    }

    async function openDetail(id, date, studentId) {
        const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
        if (!guidPattern.test(id || studentId || '')) return;
        if (!searchDialog.contains(document.activeElement)) previousFocus = document.activeElement;
        pendingSearch?.abort();
        if (searchDialog.open) searchDialog.close();
        pendingDetail?.abort();
        const request = new AbortController();
        pendingDetail = request;
        detailContent.textContent = 'Öğrenci bilgileri yükleniyor…';
        if (!detailDialog.open) detailDialog.showModal();
        try {
            const url = new URL('/ProgramStudentLookup/Detail', location.origin);
            if (id) url.searchParams.set('id', id);
            if (studentId) url.searchParams.set('studentId', studentId);
            if (date) url.searchParams.set('date', date);
            const response = await fetch(url, { credentials: 'same-origin', cache: 'no-store', signal: request.signal });
            if (!response.ok) throw new Error(response.status === 404 ? 'Bu kayıt için görüntüleme yetkiniz yok.' : 'Öğrenci bilgisi açılamadı.');
            const html = await response.text();
            if (request !== pendingDetail) return;
            detailContent.innerHTML = html;
            if (id) {
                const recordUrl = new URL('/Program', location.origin);
                recordUrl.searchParams.set('view', 'plan');
                recordUrl.searchParams.set('student', studentId || detailContent.querySelector('[data-student-id]')?.dataset.studentId || '');
                recordUrl.searchParams.set('recordPanel', 'true');
                const recordResponse = await fetch(recordUrl, { credentials: 'same-origin', cache: 'no-store', signal: request.signal });
                if (recordResponse.ok && request === pendingDetail) {
                    const recordContainer = document.createElement('div');
                    recordContainer.className = 'student-record-modal-content';
                    const intro = document.createElement('p');
                    intro.className = 'student-record-modal-note';
                    intro.textContent = 'Kayıt ayrıntıları aşağıda görüntülenir. Düzenleme için çalışma alanını açın.';
                    recordContainer.append(intro);
                    const markup = document.createElement('div');
                    markup.innerHTML = await recordResponse.text();
                    if (request !== pendingDetail) return;
                    markup.querySelectorAll('form').forEach(form => form.remove());
                    markup.querySelectorAll('[data-student-detail-id]').forEach(button => button.removeAttribute('data-student-detail-id'));
                    recordContainer.append(...markup.childNodes);
                    detailContent.append(recordContainer);
                }
            }
        } catch (error) {
            if (error.name !== 'AbortError') detailContent.textContent = error.message;
        }
    }

    document.addEventListener('click', event => {
        const recordTab = event.target.closest('#student-detail-dialog [data-panel-target]');
        if (recordTab) {
            const card = recordTab.closest('.program-student');
            if (card) {
                card.querySelectorAll('[data-panel-target]').forEach(tab => tab.setAttribute('aria-selected', String(tab === recordTab)));
                card.querySelectorAll('[data-program-panel]').forEach(panel => { panel.hidden = panel.dataset.programPanel !== recordTab.dataset.panelTarget; });
            }
            return;
        }
        const searchButton = event.target.closest('[data-student-search-open]');
        if (searchButton) { event.preventDefault(); openSearch(); return; }
        const detailButton = event.target.closest('[data-student-detail-id],[data-student-detail-student-id]');
        if (detailButton) { event.preventDefault(); openDetail(detailButton.dataset.studentDetailId, detailButton.dataset.studentDetailDate, detailButton.dataset.studentDetailStudentId); return; }
        const recordButton = event.target.closest('[data-student-record-open]');
        if (recordButton) {
            const list = recordButton.closest('[data-student-record-list]');
            if (!list) return;
            const wasExpanded = recordButton.getAttribute('aria-expanded') === 'true';
            list.querySelectorAll('[data-student-record-open]').forEach(button => button.setAttribute('aria-expanded', 'false'));
            list.querySelectorAll('[data-student-record]').forEach(record => { record.hidden = true; });
            if (!wasExpanded) {
                recordButton.setAttribute('aria-expanded', 'true');
                const record = document.getElementById(recordButton.getAttribute('aria-controls'));
                if (record) record.hidden = false;
            }
        }
    });
    input.addEventListener('input', () => { clearTimeout(searchTimer); searchTimer = setTimeout(search, 220); });
    input.addEventListener('keydown', event => {
        if (event.key !== 'ArrowDown') return;
        const first = results.querySelector('button') || pageList.querySelector('a');
        if (first) { event.preventDefault(); first.focus(); }
    });
    searchDialog.querySelector('[data-student-search-close]').addEventListener('click', () => searchDialog.close());
    detailDialog.querySelector('[data-student-detail-close]').addEventListener('click', () => detailDialog.close());
    searchDialog.addEventListener('close', () => { clearTimeout(searchTimer); pendingSearch?.abort(); if (!detailDialog.open) previousFocus?.focus?.(); });
    detailDialog.addEventListener('close', () => { pendingDetail?.abort(); previousFocus?.focus?.(); });
    document.addEventListener('keydown', event => {
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
            event.preventDefault();
            openSearch();
        }
    });
});
