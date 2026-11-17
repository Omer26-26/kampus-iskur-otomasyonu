document.addEventListener('DOMContentLoaded', () => {
    const root = document.querySelector('.su-program');
    if (!root) return;
    const query = new URLSearchParams(location.search);
    const titleSuffix = document.title?.split(' - ').slice(1).join(' - ');
    const cards = [...root.querySelectorAll('.program-student')];
    function selectPanel(card, name, focus = false) {
        const tabs = [...card.querySelectorAll('[data-panel-target]')];
        const selected = tabs.find(tab => tab.dataset.panelTarget === name) || tabs[0];
        if (!selected) return;
        tabs.forEach((tab, index) => {
            const active = tab === selected;
            tab.id = `tab-${cards.indexOf(card)}-${index}`;
            tab.setAttribute('aria-selected', String(active));
            tab.tabIndex = active ? 0 : -1;
            const panel = card.querySelector(`[data-program-panel="${tab.dataset.panelTarget}"]`);
            if (panel) {
                panel.id = `panel-${cards.indexOf(card)}-${index}`;
                panel.setAttribute('role', 'tabpanel');
                panel.setAttribute('aria-labelledby', tab.id);
                tab.setAttribute('aria-controls', panel.id);
                panel.hidden = !active;
            }
        });
        if (focus) selected.focus();
    }
    const viewNames = {
        overview: root.dataset.userRole === 'STUDENT' ? 'Katılımım ve işlemlerim' : 'Öğrenci kayıtları',
        profile: 'Profilim', registration: 'Öğrenci kaydı', assignment: 'Danışman ataması', reports: 'Dönem raporları', management: 'Program yönetimi',
        plan: 'Çalışma planı', calendar: 'Takvimim', leave: 'İzin işlemleri', attendance: 'Devam takibi', tasks: 'Görevler'
    };
    const definitions = root.dataset.workspaceScreens ? JSON.parse(root.dataset.workspaceScreens) : null;
    if (definitions) Object.entries(definitions).forEach(([key, screen]) => viewNames[key] = screen.Title);
    const links = [...document.querySelectorAll('[data-workspace-view]')];
    function markNavigation(name) {
        links.forEach(link => {
            const active = link.dataset.workspaceView === name;
            link.classList.toggle('active', active);
            if (active) link.setAttribute('aria-current', 'page'); else link.removeAttribute('aria-current');
        });
        const mobileBar = document.querySelector('.program-mobile-nav');
        const more = mobileBar?.querySelector('[data-mobile-menu-open]');
        more?.classList.toggle('active', !mobileBar.querySelector(`[data-workspace-view="${name}"]`));
    }
    function activateNavigation(name, scroll = false) {
        if (!Object.hasOwn(viewNames, name) || (definitions && !Object.hasOwn(definitions, name))) name = 'overview';
        cards.forEach(card => selectPanel(card, name));
        markNavigation(name);
        root.querySelectorAll('[data-workspace-section]').forEach(section => section.hidden = !section.dataset.workspaceSection.split(' ').includes(name));
        const viewField = root.querySelector('input[name="view"]');
        if (viewField) viewField.value = name;
        root.querySelectorAll('[data-filter-views]').forEach(field => {
            const visible = field.dataset.filterViews.split(' ').includes(name);
            field.hidden = !visible;
            field.querySelectorAll('input,select').forEach(input => input.disabled = !visible);
        });
        const heading = root.querySelector('[data-workspace-heading]');
        if (heading) heading.textContent = viewNames[name];
        if (titleSuffix) document.title = viewNames[name] + ' - ' + titleSuffix;
        const description = root.querySelector('[data-workspace-description]');
        if (description && definitions?.[name]) description.textContent = definitions[name].Description;
        const title = root.querySelector('[data-workspace-title]');
        if (title) title.textContent = viewNames[name];
        const emptyTitle = root.querySelector('[data-workspace-empty-title]');
        if (emptyTitle) emptyTitle.textContent = `${viewNames[name]} için katılım kaydı bulunamadı`;
        if (name === 'attendance') {
            const checkin = root.querySelector('#program-checkin');
            if (checkin) checkin.open = true;
        }
        if (scroll) {
            const target = root.querySelector('[data-workspace-heading]');
            target?.scrollIntoView({block:'start',behavior:'instant'});
            target?.focus({preventScroll:true});
        }
    }
    function navigate(name, scroll = true) {
        const url = new URL(location.href);
        url.searchParams.set('view', name);
        if (name !== 'calendar') {
            url.searchParams.delete('calendarMode');
            url.searchParams.delete('day');
        }
        url.hash = '';
        history.pushState(null, '', url);
        activateNavigation(name, scroll);
    }
    cards.forEach(card => {
        const tabs = [...card.querySelectorAll('[data-panel-target]')];
        tabs.forEach((tab, index) => {
            tab.addEventListener('click', () => navigate(tab.dataset.panelTarget, false));
            tab.addEventListener('keydown', event => {
                let next;
                if (event.key === 'ArrowRight') next = (index + 1) % tabs.length;
                if (event.key === 'ArrowLeft') next = (index + tabs.length - 1) % tabs.length;
                if (event.key === 'Home') next = 0;
                if (event.key === 'End') next = tabs.length - 1;
                if (next !== undefined) {
                    event.preventDefault();
                    navigate(tabs[next].dataset.panelTarget, false);
                    tabs[next].focus();
                }
            });
        });
    });
    links.forEach(link => link.addEventListener('click', event => {
        // Preserve normal new-tab/window and modified-click behavior.
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        navigate(link.dataset.workspaceView);
    }));
    function openAnchor(scroll = false) {
        const target = location.hash ? document.getElementById(location.hash.slice(1)) : null;
        if (target?.tagName === 'DETAILS') target.open = true;
        if (scroll) target?.scrollIntoView({block:'start',behavior:'instant'});
    }
    function restoreNavigation(scroll = false) {
        const aliases = {'program-reports':'reports','program-management':'management'};
        const hashView = aliases[location.hash.slice(1)] || location.hash.slice(1);
        const name = Object.hasOwn(viewNames, hashView) ? hashView : new URLSearchParams(location.search).get('view');
        activateNavigation(name || 'overview', scroll === true && name && name !== 'overview');
        openAnchor();
    }
    restoreNavigation(true);
    window.addEventListener('popstate', restoreNavigation);
    window.addEventListener('hashchange', restoreNavigation);
    document.querySelectorAll('.program-sidebar a[href*="#"]:not([data-workspace-view])').forEach(link => link.addEventListener('click', event => {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        const destination = new URL(link.href);
        if (destination.pathname.toLowerCase() !== location.pathname.toLowerCase() || !document.getElementById(link.hash.slice(1))) return;
        event.preventDefault();
        history.pushState(null, '', `${location.pathname}${location.search}${link.hash}`);
        openAnchor(true);
    }));
    root.querySelectorAll('form[method=get] select').forEach(select => {
        if (query.has(select.name)) select.value = query.get(select.name);
    });
    root.querySelectorAll('.program-shortcuts a').forEach(link => link.addEventListener('click', () => {
        const target = link.hash ? document.getElementById(link.hash.slice(1)) : null;
        if (target?.tagName === 'DETAILS') target.open = true;
    }));
    root.querySelectorAll('.exam-day').forEach(exam => exam.addEventListener('change', () => {
        const pick = exam.closest('.col').querySelector('.pick-day');
        pick.disabled = exam.checked;
        if (exam.checked) pick.checked = false;
    }));
    root.querySelectorAll('.program-plan').forEach(form => {
        form.querySelectorAll('.day-slot').forEach(select => select.addEventListener('change', () => {
            const day = select.closest('.col');
            const defaults = select.value === 'Tam' ? ['09:00', '17:00'] : ['09:00', '12:45'];
            day.querySelector('.day-start').value = defaults[0];
            day.querySelector('.day-end').value = defaults[1];
        }));
        function updateSummary() {
            const boxes=[...form.querySelectorAll('.pick-day:checked')];
            const fullDay=Number(form.dataset.fullDayHours || 7.5);
            const hours=boxes.reduce((sum,box)=>sum+(box.closest('.col').querySelector('.day-slot').value==='Tam'?fullDay:fullDay/2),0);
            const total=form.querySelector('[data-plan-hours]');const count=form.querySelector('[data-plan-days]');
            if(total)total.textContent=hours.toLocaleString('tr-TR');if(count)count.textContent=String(boxes.length);
        }
        form.addEventListener('change',updateSummary);updateSummary();
    });
    const token=query.get('token');
    if(token && document.getElementById('scan-token')) {
        document.getElementById('scan-token').value=token;
        const manual = root.querySelector('[data-qr-manual]');
        if (manual) manual.open = true;
        const cleanUrl = new URL(location.href);
        cleanUrl.searchParams.delete('token');
        history.replaceState(history.state, '', cleanUrl);
    }
    root.querySelectorAll('form[method=post]').forEach(form => form.addEventListener('submit', async event => {
        event.preventDefault();
        const submitter = event.submitter;
        // The plan's own submit handler creates aligned dates/slots/classes fields.
        await Promise.resolve();
        if (form.dataset.busy) return;
        if (form.classList.contains('program-plan')) {
            form.querySelectorAll('.generated').forEach(input => input.remove());
            const selectedDays = [...form.querySelectorAll('.pick-day:checked')];
            for (const box of selectedDays) {
                const day = box.closest('.col');
                const start = day.querySelector('.day-start').value;
                const end = day.querySelector('.day-end').value;
                const slot = day.querySelector('.day-slot').value;
                const hours = slot === 'Tam' ? Number(form.dataset.fullDayHours || 7.5) : Number(form.dataset.fullDayHours || 7.5) / 2;
                if (!start || !end || start < '08:00' || end > '20:00' || end <= start || (Number(end.slice(0,2))*60+Number(end.slice(3)) - Number(start.slice(0,2))*60-Number(start.slice(3))) < hours*60) {
                    day.querySelector('.day-start').focus();
                    window.alert(`${box.dataset.date} için 08.00–20.00 arasında, ${hours.toLocaleString('tr-TR')} saati karşılayan başlangıç ve bitiş saatleri girin.`);
                    return;
                }
            }
            form.querySelectorAll('.pick-day:checked').forEach(box => {
                const day = box.closest('.col');
                const start = day.querySelector('.day-start').value;
                const selectedSlot = day.querySelector('.day-slot').value;
                const slot = selectedSlot === 'Tam' ? 'Tam' : start < '12:00' ? 'Öğleden önce' : 'Öğleden sonra';
                const values = {dates:box.dataset.date, slots:slot, classes:day.querySelector('.day-class').checked ? 'true' : 'false', startTimes:start, endTimes:day.querySelector('.day-end').value};
                Object.entries(values).forEach(([name, value]) => {
                    const input=document.createElement('input');input.type='hidden';input.name=name;input.value=value;input.className='generated';form.append(input);
                });
            });
        }
        const data = new FormData(form);
        if (submitter?.name) data.append(submitter.name, submitter.value);
        form.dataset.busy = 'true';
        form.querySelector('.program-feedback')?.remove();
        const buttons = [...form.querySelectorAll('button')];
        const disabledStates = buttons.map(button => button.disabled);
        buttons.forEach(button => button.disabled = true);
        form.setAttribute('aria-busy', 'true');
        try {
            if (form.dataset.locationRequired === 'true') {
                const status = form.querySelector('[data-location-status]');
                status.textContent = 'Güncel konumunuz alınıyor. Telefonunuzdaki konum isteğine izin veriniz.';
                if (!window.isSecureContext || !navigator.geolocation)
                    throw new Error('Konum için güvenli HTTPS bağlantısı ve konumu destekleyen bir tarayıcı gerekir.');
                const position = await new Promise((resolve, reject) => navigator.geolocation.getCurrentPosition(resolve, error => {
                    const messages = {1:'Konum izni verilmedi. Tarayıcı ve telefon ayarlarından konumu açıp tekrar deneyiniz.', 2:'Konum alınamadı. Telefonunuzun konumunu açıp tekrar deneyiniz.', 3:'Konum alınması zaman aşımına uğradı. Tekrar deneyiniz.'};
                    reject(new Error(messages[error.code] || 'Konum alınamadı.'));
                }, {enableHighAccuracy:true, maximumAge:0, timeout:15000}));
                data.set('latitude', String(position.coords.latitude));
                data.set('longitude', String(position.coords.longitude));
                data.set('accuracy', String(position.coords.accuracy));
                data.set('capturedAt', String(Math.round(position.timestamp)));
                status.textContent = 'Konum alındı; okulunuza tanımlı yerleşke ve giriş/çıkış QR geçerliliği kontrol ediliyor.';
            }
            const response = await fetch(form.action, { method: 'POST', body: data, headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (response.status === 401) throw new Error('Oturumunuz sona erdi. Bilgileri kaybetmeden başka bir sekmede yeniden giriş yapıp tekrar deneyin.');
            if (!response.ok) {
                const body = await response.text();
                throw new Error(body && !body.trim().startsWith('<') ? body : 'İşlem tamamlanamadı. Bilgilerinizi kontrol ederek tekrar deneyin.');
            }
            // A followed login redirect is an expired session, never a successful save.
            const destination = new URL(response.url);
            if (/\/(iskur|login)(\/|$)/i.test(destination.pathname)) {
                throw new Error('Oturumunuz sona erdi. Bilgileri kaybetmeden başka bir sekmede yeniden giriş yapıp tekrar deneyin.');
            }
            form.dispatchEvent(new Event('saved'));
            if (destination.pathname.toLowerCase().includes('/qr') || !destination.pathname.toLowerCase().startsWith('/program')) location.assign(destination.href);
            else location.reload();
        } catch (error) {
            const locationStatus = form.querySelector('[data-location-status]');
            if (locationStatus) locationStatus.textContent = 'Devam kaydı oluşturulamadı.';
            const feedback = document.createElement('p');
            feedback.className = 'program-feedback';
            feedback.setAttribute('role', 'alert');
            feedback.tabIndex = -1;
            feedback.textContent = error.message || 'Bağlantı kurulamadı. Lütfen tekrar deneyin.';
            form.append(feedback);
            feedback.focus();
        } finally {
            delete form.dataset.busy;
            form.removeAttribute('aria-busy');
            buttons.forEach((button, index) => button.disabled = disabledStates[index]);
        }
    }));
});

// Retain entered values on request failures and warn before leaving edited forms.
document.addEventListener('DOMContentLoaded', () => {
    const dirtyForms = new Set();
    document.querySelectorAll('.su-program form[method="post"]').forEach(form => {
        form.addEventListener('input', () => dirtyForms.add(form));
        form.addEventListener('change', () => dirtyForms.add(form));
        form.addEventListener('saved', () => dirtyForms.delete(form));
    });
    window.addEventListener('beforeunload', event => {
        if (!dirtyForms.size) return;
        event.preventDefault();
        event.returnValue = '';
    });
});





