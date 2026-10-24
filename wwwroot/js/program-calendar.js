document.addEventListener('DOMContentLoaded', () => {
    const calendar = document.querySelector('[data-read-calendar]');
    if (!calendar) return;

    const weeks = [...calendar.querySelectorAll('[data-calendar-week]')];
    const modeButtons = [...calendar.querySelectorAll('[data-calendar-mode]')];
    const weekNavigation = calendar.querySelector('.read-calendar-week-nav');
    const weekLabel = calendar.querySelector('[data-calendar-week-label]');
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
        calendar.classList.toggle('read-calendar-weekly', weekly);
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
        if (weekly) url.searchParams.set('calendarMode', 'week'); else url.searchParams.delete('calendarMode');
        history.replaceState(null, '', url);
        calendar.querySelectorAll('a[href]').forEach(link => {
            const destination = new URL(link.href, location.href);
            if (destination.searchParams.get('view') !== 'calendar') return;
            if (weekly) destination.searchParams.set('calendarMode', 'week'); else destination.searchParams.delete('calendarMode');
            link.href = destination.toString();
        });
    }

    modeButtons.forEach(button => button.addEventListener('click', () => setMode(button.dataset.calendarMode)));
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
    setMode(new URLSearchParams(location.search).get('calendarMode') === 'week' ? 'week' : 'month');
    if (requestedDay && !calendar.closest('[data-workspace-section]')?.hidden && calendar.querySelector(`[data-calendar-date="${requestedDay}"]`)) openDay(requestedDay);
});
