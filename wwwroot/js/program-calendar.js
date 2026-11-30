document.addEventListener('DOMContentLoaded', () => {
    const calendar = document.querySelector('[data-read-calendar]');
    if (!calendar) return;

    const academicForm = calendar.querySelector('[data-academic-form]');
    if (academicForm) {
        const details = academicForm.closest('details');
        const idField = academicForm.querySelector('[data-academic-id]');
        const submit = academicForm.querySelector('[data-academic-submit]');
        const cancel = academicForm.querySelector('[data-academic-cancel]');
        const participationSelect = academicForm.querySelector('select[name="participationId"]');
        academicForm.elements.namedItem('date')?.addEventListener('change', event => {
            if (!participationSelect) return;
            const date = event.target.value;
            const covers = option => date >= option.dataset.start && (!option.dataset.end || date <= option.dataset.end);
            if (!covers(participationSelect.selectedOptions[0])) {
                const matching = [...participationSelect.options].find(covers);
                if (matching) participationSelect.value = matching.value;
            }
        });
        calendar.querySelectorAll('[data-academic-edit]').forEach(button => button.addEventListener('click', () => {
            idField.value = button.dataset.id;
            for (const [field, value] of Object.entries({participationId: button.dataset.participation, kind: button.dataset.kind, title: button.dataset.title, date: button.dataset.date, startTime: button.dataset.start, endTime: button.dataset.end})) {
                const input = academicForm.elements.namedItem(field);
                if (input) input.value = value;
            }
            submit.textContent = 'Değişiklikleri kaydet';
            cancel.hidden = false;
            details.open = true;
            details.scrollIntoView({behavior: 'smooth', block: 'start'});
            academicForm.elements.namedItem('title')?.focus({preventScroll: true});
        }));
        cancel.addEventListener('click', () => {
            academicForm.reset();
            idField.value = '';
            submit.textContent = 'Takvime ekle';
            cancel.hidden = true;
        });
    }

    const scrollArea = calendar.querySelector('.read-calendar-scroll');
    const scrollControls = calendar.querySelector('.read-calendar-scroll-controls');
    function updateScrollControls() {
        if (!scrollArea || !scrollControls) return;
        const overflow = scrollArea.scrollWidth > scrollArea.clientWidth + 2;
        scrollControls.hidden = calendar.classList.contains('read-calendar-agenda-mode') || !window.matchMedia('(max-width: 767px)').matches || !overflow;
        scrollControls.querySelector('[data-calendar-scroll="-1"]').disabled = scrollArea.scrollLeft <= 2;
        scrollControls.querySelector('[data-calendar-scroll="1"]').disabled = scrollArea.scrollLeft >= scrollArea.scrollWidth - scrollArea.clientWidth - 2;
    }
    scrollControls?.querySelectorAll('[data-calendar-scroll]').forEach(button => button.addEventListener('click', () => {
        scrollArea.scrollBy({left: Number(button.dataset.calendarScroll) * Math.max(180, scrollArea.clientWidth * 0.7), behavior: 'smooth'});
    }));
    scrollArea?.addEventListener('scroll', updateScrollControls, {passive: true});
    window.addEventListener('resize', updateScrollControls);

    const weeks = [...calendar.querySelectorAll('[data-calendar-week]')];
    const modeButtons = [...calendar.querySelectorAll('[data-calendar-mode]')];
    const weekNavigation = calendar.querySelector('.read-calendar-week-nav');
    const weekLabel = calendar.querySelector('[data-calendar-week-label]');
    const agenda = calendar.querySelector('.read-calendar-agenda');
    const agendaFilters = [...calendar.querySelectorAll('[data-calendar-agenda-filter]')];
    const agendaDays = [...calendar.querySelectorAll('[data-calendar-agenda-day]')];
    const agendaEmpty = calendar.querySelector('[data-calendar-agenda-empty]');
    const dialog = calendar.querySelector('[data-calendar-dialog]');
    const dialogTitle = calendar.querySelector('[data-calendar-dialog-title]');
    const dialogBody = calendar.querySelector('[data-calendar-dialog-body]');
    const dialogDay = calendar.querySelector('[data-calendar-dialog-day]');
    const dialogWeekday = calendar.querySelector('[data-calendar-dialog-weekday]');
    const dialogSummary = calendar.querySelector('[data-calendar-dialog-summary]');
    const calendarDays = [...calendar.querySelectorAll('[data-calendar-date]')].map(button => button.dataset.calendarDate);
    const requestedDay = calendar.dataset.initialDay;
    const today = new Date();
    const localToday = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`;
    const selectedDay = requestedDay || (calendar.querySelector(`[data-calendar-date="${localToday}"]`) ? localToday : calendar.querySelector('[data-calendar-date]')?.dataset.calendarDate);
    let weekIndex = Math.max(0, weeks.findIndex(week => {
        const start = week.dataset.weekStart;
        const end = new Date(`${start}T12:00:00`);
        end.setDate(end.getDate() + 6);
        return selectedDay >= start && selectedDay <= `${end.getFullYear()}-${String(end.getMonth() + 1).padStart(2, '0')}-${String(end.getDate()).padStart(2, '0')}`;
    }));

    function setMode(mode) {
        const weekly = mode === 'week';
        const listing = mode === 'agenda';
        calendar.classList.toggle('read-calendar-weekly', weekly);
        calendar.classList.toggle('read-calendar-agenda-mode', listing);
        agenda.hidden = !listing;
        if (scrollArea) scrollArea.scrollLeft = 0;
        weeks.forEach((week, index) => { week.hidden = weekly && index !== weekIndex; });
        weekNavigation.hidden = !weekly;
        modeButtons.forEach(button => button.setAttribute('aria-pressed', String(button.dataset.calendarMode === mode)));
        const start = new Date(`${weeks[weekIndex].dataset.weekStart}T12:00:00`);
        const end = new Date(start);
        end.setDate(end.getDate() + 6);
        weekLabel.textContent = `${start.toLocaleDateString('tr-TR', { day: 'numeric', month: 'short' })} – ${end.toLocaleDateString('tr-TR', { day: 'numeric', month: 'short', year: 'numeric' })}`;
        calendar.querySelector('[data-calendar-week-step="-1"]').disabled = weekIndex === 0;
        calendar.querySelector('[data-calendar-week-step="1"]').disabled = weekIndex === weeks.length - 1;
        const url = new URL(location.href);
        if (mode === 'month') url.searchParams.delete('calendarMode'); else url.searchParams.set('calendarMode', mode);
        history.replaceState(null, '', url);
        calendar.querySelectorAll('a[href]').forEach(link => {
            const destination = new URL(link.href, location.href);
            if (destination.searchParams.get('view') !== 'calendar') return;
            if (mode === 'month') destination.searchParams.delete('calendarMode'); else destination.searchParams.set('calendarMode', mode);
            link.href = destination.toString();
        });
        requestAnimationFrame(updateScrollControls);
    }

    modeButtons.forEach(button => button.addEventListener('click', () => setMode(button.dataset.calendarMode)));
    function filterAgenda(kind) {
        let visibleDays = 0;
        agendaFilters.forEach(button => button.setAttribute('aria-pressed', String(button.dataset.calendarAgendaFilter === kind)));
        agendaDays.forEach(day => {
            let matches = 0;
            day.querySelectorAll('[data-agenda-kind]').forEach(item => {
                const visible = kind === 'all' || (kind === 'academic' ? ['class', 'exam'].includes(item.dataset.agendaKind) : item.dataset.agendaKind === kind);
                item.hidden = !visible;
                if (visible) matches++;
            });
            day.hidden = matches === 0;
            if (matches) visibleDays++;
        });
        agendaEmpty.hidden = visibleDays !== 0;
    }
    agendaFilters.forEach(button => button.addEventListener('click', () => filterAgenda(button.dataset.calendarAgendaFilter)));
    calendar.querySelectorAll('[data-calendar-week-step]').forEach(button => button.addEventListener('click', () => {
        weekIndex = Math.max(0, Math.min(weeks.length - 1, weekIndex + Number(button.dataset.calendarWeekStep)));
        setMode('week');
    }));

    function openDay(date) {
        const template = [...calendar.querySelectorAll('[data-calendar-detail]')].find(item => item.dataset.calendarDetail === date);
        if (!template) return;
        const selected = new Date(`${date}T12:00:00`);
        const index = calendarDays.indexOf(date);
        dialog.dataset.activeDate = date;
        dialogDay.textContent = String(selected.getDate());
        dialogWeekday.textContent = selected.toLocaleDateString('tr-TR', { weekday: 'short' });
        dialogTitle.textContent = selected.toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });
        const count = Number(template.dataset.calendarEventCount || 0);
        dialogSummary.textContent = count === 0 ? 'Bu gün için etkinlik yok' : `${count} etkinlik · Salt okunur görünüm`;
        calendar.querySelector('[data-calendar-dialog-step="-1"]').disabled = index <= 0;
        calendar.querySelector('[data-calendar-dialog-step="1"]').disabled = index >= calendarDays.length - 1;
        dialogBody.replaceChildren(...[...template.childNodes].map(node => node.cloneNode(true)));
        dialogBody.scrollTop = 0;
        if (!dialog.open) dialog.showModal();
        const firstTimedEvent = dialogBody.querySelector('.read-calendar-timed-event');
        if (firstTimedEvent) requestAnimationFrame(() => {
            dialogBody.scrollTop = Math.max(0, firstTimedEvent.getBoundingClientRect().top - dialogBody.getBoundingClientRect().top + dialogBody.scrollTop - 130);
        });
    }
    calendar.querySelectorAll('[data-calendar-date]').forEach(button => button.addEventListener('click', () => openDay(button.dataset.calendarDate)));
    agendaDays.forEach(button => button.addEventListener('click', () => openDay(button.dataset.calendarAgendaDay)));
    calendar.querySelectorAll('[data-calendar-dialog-step]').forEach(button => button.addEventListener('click', () => {
        const index = calendarDays.indexOf(dialog.dataset.activeDate) + Number(button.dataset.calendarDialogStep);
        if (index >= 0 && index < calendarDays.length) openDay(calendarDays[index]);
    }));
    calendar.querySelector('[data-calendar-close]').addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', event => { if (event.target === dialog) dialog.close(); });
    dialog.addEventListener('keydown', event => {
        if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') return;
        const index = calendarDays.indexOf(dialog.dataset.activeDate) + (event.key === 'ArrowLeft' ? -1 : 1);
        if (index < 0 || index >= calendarDays.length) return;
        event.preventDefault();
        openDay(calendarDays[index]);
    });
    const initialMode = new URLSearchParams(location.search).get('calendarMode');
    setMode(['week', 'agenda'].includes(initialMode) ? initialMode : 'month');
    filterAgenda('all');
    if (requestedDay && !calendar.closest('[data-workspace-section]')?.hidden && calendar.querySelector(`[data-calendar-date="${requestedDay}"]`)) openDay(requestedDay);
});
