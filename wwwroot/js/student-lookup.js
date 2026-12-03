document.addEventListener('DOMContentLoaded', () => {
    const searchDialog = document.getElementById('global-search-dialog');
    const detailDialog = document.getElementById('student-detail-dialog');
    if (!searchDialog || !detailDialog) return;

    const input = document.getElementById('global-search-input');
    const status = searchDialog.querySelector('[data-global-search-status]');
    const pages = searchDialog.querySelector('[data-global-search-pages]');
    const featuresSection = searchDialog.querySelector('[data-global-search-features]');
    const pageList = pages.querySelector('ul');
    const featureList = featuresSection.querySelector('ul');
    const navigation = [...document.querySelectorAll('#program-sidebar nav a[href]')]
        .filter(link => link.href.startsWith(`${location.origin}/`))
        .map(link => ({
            text: link.textContent.trim().replace(/\s+/g, ' '),
            href: link.href,
            features: (link.dataset.searchFeatures || '').split('|').filter(Boolean).map(entry => {
                const [text, aliases = ''] = entry.split('~');
                return { text: text.trim(), aliases: aliases.split(',').map(value => value.trim()).filter(Boolean) };
            })
        }));
    const features = navigation.flatMap(page => page.features.map(feature => ({ ...feature, page })));
    const detailContent = detailDialog.querySelector('[data-student-detail-content]');
    let pendingDetail;
    let previousFocus;

    function normalize(value) {
        return value.toLocaleLowerCase('tr-TR').normalize('NFD')
            .replace(/[\u0300-\u036f]/g, '').replace(/ı/g, 'i');
    }

    function matches(value, terms) {
        const target = normalize(value);
        return terms.every(term => target.includes(term));
    }

    function appendResult(list, text, description, href) {
        const item = document.createElement('li');
        const link = document.createElement('a');
        link.className = 'global-search-result';
        link.href = href;
        const title = document.createElement('span');
        title.className = 'global-search-result-main';
        title.textContent = text;
        const detail = document.createElement('small');
        detail.textContent = description;
        const arrow = document.createElement('i');
        arrow.className = 'bi bi-arrow-up-right';
        arrow.setAttribute('aria-hidden', 'true');
        link.append(title, detail, arrow);
        item.append(link);
        list.append(item);
    }

    function openSearch() {
        if (!searchDialog.open) previousFocus = document.activeElement;
        if (detailDialog.open) detailDialog.close();
        if (!searchDialog.open) searchDialog.showModal();
        renderSearch();
        input.focus();
        input.select();
    }

    function renderSearch() {
        const term = input.value.trim();
        const terms = normalize(term).split(/\s+/).filter(Boolean);
        pageList.replaceChildren();
        featureList.replaceChildren();
        const matchingPages = terms.length ? navigation.filter(page => matches(page.text, terms)) : navigation;
        const matchingFeatures = terms.length ? features.filter(feature =>
            matches([feature.text, ...feature.aliases].join(' '), terms)) : [];
        for (const page of matchingPages) {
            appendResult(pageList, page.text, 'Sayfayı aç', page.href);
        }
        for (const feature of matchingFeatures) {
            appendResult(featureList, feature.text, `${feature.page.text} içinde`, feature.page.href);
        }
        pages.hidden = matchingPages.length === 0;
        featuresSection.hidden = matchingFeatures.length === 0;
        status.textContent = !terms.length
            ? `${navigation.length} erişilebilir sayfa. Bir özellik aramak için yazın.`
            : matchingPages.length || matchingFeatures.length
                ? `${matchingPages.length} sayfa, ${matchingFeatures.length} özellik bulundu.`
                : 'Aramanızla eşleşen erişilebilir sayfa veya özellik bulunamadı.';
    }

    async function openDetail(id, date, studentId) {
        const guidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
        if (!guidPattern.test(id || studentId || '')) return;
        if (!searchDialog.contains(document.activeElement)) previousFocus = document.activeElement;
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
        const searchButton = event.target.closest('[data-global-search-open]');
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
    input.addEventListener('input', renderSearch);
    searchDialog.addEventListener('keydown', event => {
        if (event.key !== 'ArrowDown' && event.key !== 'ArrowUp') return;
        const links = [...searchDialog.querySelectorAll('.global-search-result')];
        if (!links.length) return;
        const index = links.indexOf(document.activeElement);
        if (event.key === 'ArrowDown') {
            event.preventDefault();
            links[index < 0 || index === links.length - 1 ? 0 : index + 1].focus();
        } else if (index >= 0) {
            event.preventDefault();
            if (index === 0) input.focus();
            else links[index - 1].focus();
        }
    });
    searchDialog.querySelector('[data-global-search-close]').addEventListener('click', () => searchDialog.close());
    detailDialog.querySelector('[data-student-detail-close]').addEventListener('click', () => detailDialog.close());
    searchDialog.addEventListener('close', () => { if (!detailDialog.open) previousFocus?.focus?.(); });
    detailDialog.addEventListener('close', () => { pendingDetail?.abort(); previousFocus?.focus?.(); });
    document.addEventListener('keydown', event => {
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
            event.preventDefault();
            openSearch();
        }
    });
});
