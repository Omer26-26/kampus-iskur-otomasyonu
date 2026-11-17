(() => {
    const minutes = value => {
        const match = /^(\d{2}):(\d{2})$/.exec(value || '');
        return match ? Number(match[1]) * 60 + Number(match[2]) : NaN;
    };
    const dateLabel = value => new Date(`${value}T12:00:00`).toLocaleDateString('tr-TR', {day:'numeric', month:'long', year:'numeric', weekday:'long'});
    const selectedRows = form => [...form.querySelectorAll('.plan-editor-day[data-selected="true"]')];
    const weeklyCount = (form, week) => selectedRows(form).filter(day => day.dataset.week === week).length
        + Number(form.querySelector(`.plan-editor-day[data-week="${week}"]`)?.dataset.adjacentCount || 0);

    function showError(form, message) {
        const target = form.querySelector('[data-plan-validation]');
        target.textContent = message;
        target.hidden = false;
        target.focus?.();
        return false;
    }
    function update(form, day) {
        const chosen = day.dataset.selected === 'true';
        const status = day.querySelector('[data-day-status]');
        const work = day.querySelector('[data-day-work]');
        const icon = day.querySelector('.plan-editor-status > span');
        const partial = day.dataset.morningClass === 'true' || day.dataset.afternoonClass === 'true';
        const button = day.querySelector('[data-open-plan-day]');
        if (day.querySelector('.exam-day')?.checked && !chosen) {
            status.textContent = 'Sınav günü · Plan dışı'; icon.textContent = '🚫';
            button.setAttribute('aria-label', `${dateLabel(day.dataset.date)}: Sınav günü, çalışma seçilemez`);
        }
        else if (chosen) {
            day.dataset.state = partial ? 'partial' : 'selected';
            status.textContent = partial ? 'Kısmi çakışma · Açıklama gerekli' : 'Uygun · Seçili';
            icon.textContent = partial ? '⚠️' : '✅';
            if (work) work.textContent = `${day.dataset.slot} · ${day.dataset.start}–${day.dataset.end}`;
            button.setAttribute('aria-label', `${dateLabel(day.dataset.date)}: ${day.dataset.slot} çalışma, ${day.dataset.start}–${day.dataset.end}`);
        } else if (!['closed','holiday','class-full','neutral'].includes(day.dataset.state)) {
            day.dataset.state = partial ? 'partial' : 'available';
            status.textContent = partial ? 'Kısmi çakışma · Açıklama gerekli' : 'Uygun';
            icon.textContent = partial ? '⚠️' : '✅';
            if (work) work.textContent = '';
            button.setAttribute('aria-label', `${dateLabel(day.dataset.date)}: ${status.textContent}`);
        }
        const days = selectedRows(form);
        const full = Number(form.dataset.fullDayHours || 7.5);
        const hours = days.reduce((sum, row) => sum + (row.dataset.slot === 'Tam' ? full : full / 2), 0);
        form.querySelector('[data-plan-hours]').textContent = hours.toLocaleString('tr-TR');
        form.querySelector('[data-plan-days]').textContent = String(days.length);
        form.querySelector('[data-plan-validation]').hidden = true;
    }
    function defaults(morning, afternoon) {
        if (morning && afternoon) return ['09:00', '17:00'];
        return morning ? ['08:00', '11:45'] : ['13:00', '16:45'];
    }
    function init(form) {
        const dialog = form.querySelector('.plan-day-dialog');
        if (!dialog) return;
        let current = null;
        const morning = dialog.querySelector('[data-block="morning"]');
        const afternoon = dialog.querySelector('[data-block="afternoon"]');
        const start = dialog.querySelector('[data-day-start]');
        const end = dialog.querySelector('[data-day-end]');
        const error = dialog.querySelector('[data-dialog-error]');
        const dialogError = message => { error.textContent = message; error.hidden = false; };
        const syncTimes = () => {
            const [from, to] = defaults(morning.checked, afternoon.checked);
            start.value = morning.checked || afternoon.checked ? from : '';
            end.value = morning.checked || afternoon.checked ? to : '';
            error.hidden = true;
        };
        form.querySelectorAll('[data-open-plan-day]').forEach(button => button.addEventListener('click', () => {
            current = button.closest('.plan-editor-day');
            dialog.querySelector('[data-dialog-date]').textContent = dateLabel(current.dataset.date);
            const morningClass = current.dataset.morningClass === 'true';
            const afternoonClass = current.dataset.afternoonClass === 'true';
            morning.disabled = morningClass;
            afternoon.disabled = afternoonClass;
            morning.checked = !morningClass && (current.dataset.slot === 'Tam' || current.dataset.slot === 'Öğleden önce');
            afternoon.checked = !afternoonClass && (current.dataset.slot === 'Tam' || current.dataset.slot === 'Öğleden sonra');
            dialog.querySelector('[data-block-note="morning"]').textContent = morningClass ? 'Dersiniz var · Seçilemez' : 'Çalışmaya uygun';
            dialog.querySelector('[data-block-note="afternoon"]').textContent = afternoonClass ? 'Dersiniz var · Seçilemez' : 'Çalışmaya uygun';
            dialog.querySelector('[data-dialog-intro]').textContent = morningClass || afternoonClass
                ? 'Dersiniz olan dilim kilitlidir. Boş yarım gün için açıklama girmeniz gerekir.'
                : 'Çalışmak istediğiniz boş dilimleri seçin.';
            start.value = current.dataset.start || '';
            end.value = current.dataset.end || '';
            if (!start.value && (morning.checked || afternoon.checked)) syncTimes();
            error.hidden = true;
            dialog.showModal();
        }));
        morning.addEventListener('change', syncTimes);
        afternoon.addEventListener('change', syncTimes);
        dialog.querySelector('[data-close-plan-day]').addEventListener('click', () => dialog.close());
        dialog.querySelector('[data-clear-plan-day]').addEventListener('click', () => {
            if (!current) return;
            current.dataset.selected = 'false'; current.dataset.slot = ''; current.dataset.start = ''; current.dataset.end = '';
            update(form, current); dialog.close();
        });
        dialog.querySelector('[data-save-plan-day]').addEventListener('click', () => {
            if (!current || !morning.checked && !afternoon.checked) return dialogError('En az bir boş dilim seçin veya “Seçimi kaldır”ı kullanın.');
            if (current.dataset.selected !== 'true' && weeklyCount(form, current.dataset.week) >= 3)
                return dialogError('Bu haftada en fazla üç çalışma tarihi seçilebilir.');
            const slot = morning.checked && afternoon.checked ? 'Tam' : morning.checked ? 'Öğleden önce' : 'Öğleden sonra';
            const credit = Number(form.dataset.fullDayHours || 7.5) / (slot === 'Tam' ? 1 : 2);
            const from = minutes(start.value), to = minutes(end.value);
            if (!Number.isFinite(from) || !Number.isFinite(to) || from < 480 || to > 1200 || to <= from || to - from < credit * 60
                || slot === 'Öğleden önce' && to > 720 || slot === 'Öğleden sonra' && from < 720)
                return dialogError(`08.00–20.00 içinde ${credit.toLocaleString('tr-TR')} saati karşılayan, seçilen dilime uygun saatler girin.`);
            current.dataset.selected = 'true'; current.dataset.slot = slot; current.dataset.start = start.value; current.dataset.end = end.value;
            current.querySelector('.exam-day')?.checked && (current.querySelector('.exam-day').checked = false);
            update(form, current); dialog.close();
        });
        form.querySelectorAll('.exam-day').forEach(exam => exam.addEventListener('change', () => {
            const day = exam.closest('.plan-editor-day');
            if (exam.checked) {
                day.dataset.selected = 'false'; day.dataset.slot = ''; day.dataset.start = ''; day.dataset.end = '';
            }
            day.dataset.state = exam.checked ? 'exam' : day.dataset.morningClass === 'true' || day.dataset.afternoonClass === 'true' ? 'partial' : 'available';
            day.querySelector('[data-open-plan-day]').disabled = exam.checked;
            update(form, day);
        }));
        form.querySelectorAll('[data-remove-plan-day]').forEach(button => button.addEventListener('click', () => {
            const day = button.closest('.plan-editor-day');
            day.dataset.selected = 'false'; day.dataset.slot = ''; day.dataset.start = ''; day.dataset.end = '';
            button.hidden = true;
            update(form, day);
        }));
        form.querySelectorAll('.plan-editor-day').forEach(day => update(form, day));
    }
    function prepare(form) {
        form.querySelectorAll('.generated').forEach(input => input.remove());
        const days = selectedRows(form);
        if (!days.length) return showError(form, 'En az bir çalışma günü seçin.');
        const weeks = new Map();
        for (const day of days) {
            weeks.set(day.dataset.week, (weeks.get(day.dataset.week) || Number(day.dataset.adjacentCount || 0)) + 1);
            if (weeks.get(day.dataset.week) > 3) return showError(form, `${dateLabel(day.dataset.date)} haftasında üç gün sınırı aşıldı.`);
            const morningClass = day.dataset.morningClass === 'true', afternoonClass = day.dataset.afternoonClass === 'true';
            if (morningClass && afternoonClass || morningClass && day.dataset.slot !== 'Öğleden sonra' || afternoonClass && day.dataset.slot !== 'Öğleden önce')
                return showError(form, `${dateLabel(day.dataset.date)} ders saatleriyle çakışıyor.`);
            const from = minutes(day.dataset.start), to = minutes(day.dataset.end);
            const credit = Number(form.dataset.fullDayHours || 7.5) / (day.dataset.slot === 'Tam' ? 1 : 2);
            if (!Number.isFinite(from) || !Number.isFinite(to) || from < 480 || to > 1200 || to <= from || to - from < credit * 60
                || day.dataset.slot === 'Öğleden önce' && to > 720 || day.dataset.slot === 'Öğleden sonra' && from < 720)
                return showError(form, `${dateLabel(day.dataset.date)} için çalışma saatlerini kontrol edin.`);
            if (day.querySelector('.exam-day')?.checked) return showError(form, `${dateLabel(day.dataset.date)} sınav günü olarak işaretli.`);
        }
        if (days.some(day => day.dataset.morningClass === 'true' || day.dataset.afternoonClass === 'true')
            && !form.querySelector('[name="explanation"]').value.trim()) return showError(form, 'Ders bulunan kısmi günler için açıklama girin.');
        for (const day of days) {
            const values = {dates:day.dataset.date, slots:day.dataset.slot, classes:String(day.dataset.morningClass === 'true' || day.dataset.afternoonClass === 'true'), startTimes:day.dataset.start, endTimes:day.dataset.end};
            for (const [name, value] of Object.entries(values)) {
                const input = document.createElement('input'); input.type = 'hidden'; input.name = name; input.value = value; input.className = 'generated'; form.append(input);
            }
        }
        form.querySelector('[data-plan-validation]').hidden = true;
        return true;
    }
    window.ProgramPlanEditor = {prepare};
    document.addEventListener('DOMContentLoaded', () => document.querySelectorAll('.program-plan.plan-editor').forEach(init));
})();
