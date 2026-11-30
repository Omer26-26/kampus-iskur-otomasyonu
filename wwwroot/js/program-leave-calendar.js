document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('[data-leave-calendar]').forEach(calendar => {
        const weeks = [...calendar.querySelectorAll('[data-leave-week]')];
        if (!weeks.length) return;
        const modeButtons = [...calendar.querySelectorAll('[data-leave-mode]')];
        const weekNavigation = calendar.querySelector('[data-leave-week-nav]');
        const weekLabel = calendar.querySelector('[data-leave-week-label]');
        const dialog = calendar.querySelector('[data-leave-dialog]');
        const dialogTitle = calendar.querySelector('[data-leave-dialog-title]');
        const dialogBody = calendar.querySelector('[data-leave-dialog-body]');
        const dialogStatus = calendar.querySelector('[data-leave-dialog-status]');
        const form = calendar.querySelector('[data-leave-form]');
        const selectedDate = calendar.querySelector('[data-leave-selected-date]');
        const dateButtons = [...calendar.querySelectorAll('[data-leave-day]')];
        const preferredDate = dateButtons.find(button => button.dataset.leaveDay === calendar.dataset.today)?.dataset.leaveDay
            || dateButtons.find(button => button.dataset.leaveEligible === 'true')?.dataset.leaveDay
            || dateButtons[0]?.dataset.leaveDay;
        let weekIndex = Math.max(0, weeks.findIndex(week => {
            const start = week.dataset.weekStart;
            const end = new Date(`${start}T12:00:00`);
            end.setDate(end.getDate() + 6);
            const last = `${end.getFullYear()}-${String(end.getMonth() + 1).padStart(2, '0')}-${String(end.getDate()).padStart(2, '0')}`;
            return preferredDate >= start && preferredDate <= last;
        }));
        let activeMode = 'month';
        let lastTrigger = null;

        function setMode(mode, updateUrl = true) {
            activeMode = mode === 'week' ? 'week' : 'month';
            const weekly = activeMode === 'week';
            calendar.classList.toggle('leave-calendar-weekly', weekly);
            weeks.forEach((week, index) => { week.hidden = weekly && index !== weekIndex; });
            weekNavigation.hidden = !weekly;
            modeButtons.forEach(button => button.setAttribute('aria-pressed', String(button.dataset.leaveMode === activeMode)));
            const start = new Date(`${weeks[weekIndex].dataset.weekStart}T12:00:00`);
            const end = new Date(start);
            end.setDate(end.getDate() + 6);
            weekLabel.textContent = `${start.toLocaleDateString('tr-TR', { day: 'numeric', month: 'short' })} – ${end.toLocaleDateString('tr-TR', { day: 'numeric', month: 'short', year: 'numeric' })}`;
            calendar.querySelector('[data-leave-week-step="-1"]').disabled = weekIndex === 0;
            calendar.querySelector('[data-leave-week-step="1"]').disabled = weekIndex === weeks.length - 1;
            if (!updateUrl) return;
            const url = new URL(location.href);
            if (weekly) url.searchParams.set('leaveMode', 'week');
            else url.searchParams.delete('leaveMode');
            history.replaceState(null, '', url);
            calendar.querySelectorAll('.leave-calendar-month-nav a, .leave-calendar-outside').forEach(link => {
                const destination = new URL(link.href, location.href);
                if (weekly) destination.searchParams.set('leaveMode', 'week');
                else destination.searchParams.delete('leaveMode');
                link.href = destination.toString();
            });
        }

        modeButtons.forEach(button => button.addEventListener('click', () => setMode(button.dataset.leaveMode)));
        calendar.querySelectorAll('[data-leave-week-step]').forEach(button => button.addEventListener('click', () => {
            weekIndex = Math.max(0, Math.min(weeks.length - 1, weekIndex + Number(button.dataset.leaveWeekStep)));
            setMode('week');
        }));

        function openDay(button) {
            const date = button.dataset.leaveDay;
            const detail = [...calendar.querySelectorAll('[data-leave-detail]')]
                .find(item => item.dataset.leaveDetail === date);
            if (!detail) return;
            lastTrigger = button;
            selectedDate.value = date;
            dialogTitle.textContent = new Date(`${date}T12:00:00`).toLocaleDateString('tr-TR', {
                day: 'numeric', month: 'long', year: 'numeric', weekday: 'long'
            });
            dialogBody.replaceChildren(...[...detail.childNodes].map(node => node.cloneNode(true)));
            const eligible = button.dataset.leaveEligible === 'true';
            form.hidden = !eligible;
            dialogStatus.textContent = eligible
                ? 'Bu onaylı çalışma günü izin için uygun. Gerekçenizi yazabilirsiniz.'
                : detail.dataset.leaveReason || 'Bu tarih için izin alınabilecek onaylı çalışma günü yok.';
            dialogStatus.classList.toggle('leave-calendar-dialog-ok', eligible);
            if (!dialog.open) dialog.showModal();
            calendar.querySelector('[data-leave-close]').focus();
        }

        dateButtons.forEach(button => button.addEventListener('click', () => openDay(button)));
        calendar.querySelector('[data-leave-close]').addEventListener('click', () => dialog.close());
        dialog.addEventListener('click', event => { if (event.target === dialog) dialog.close(); });
        dialog.addEventListener('close', () => lastTrigger?.focus());
        form.addEventListener('submit', event => {
            const reason = form.elements.namedItem('reason');
            if (!selectedDate.value || !reason || reason.value.trim().length < 10) {
                event.preventDefault();
                dialogStatus.textContent = 'Gerekçeyi en az 10 karakterle açıklayın.';
                dialogStatus.classList.remove('leave-calendar-dialog-ok');
                reason?.focus();
            }
        });

        setMode(new URLSearchParams(location.search).get('leaveMode') === 'week' ? 'week' : 'month', false);
    });
});
