document.addEventListener('DOMContentLoaded', () => {
    const form = document.querySelector('[data-unit-assignment]');
    if (!form) return;

    const studentSearch = form.querySelector('[data-assignment-student-search]');
    const selectVisible = form.querySelector('[data-assignment-select-visible]');
    const clearSelection = form.querySelector('[data-assignment-clear]');
    const visibleCount = form.querySelector('[data-assignment-visible-count]');
    const studentList = form.querySelector('[data-assignment-student-list]');
    const studentEmpty = form.querySelector('[data-assignment-student-empty]');
    const unitSearch = form.querySelector('[data-assignment-unit-search]');
    const unitOptions = form.querySelector('[data-assignment-unit-options]');
    const unitEmpty = form.querySelector('[data-assignment-unit-empty]');
    const unitDetails = form.querySelector('[data-assignment-unit-details]');
    const responsible = form.querySelector('[data-assignment-responsible]');
    const unitCount = form.querySelector('[data-assignment-unit-count]');
    const capacityRow = form.querySelector('[data-assignment-capacity-row]');
    const remaining = form.querySelector('[data-assignment-remaining]');
    const selection = form.querySelector('[data-assignment-selection]');
    const reasonRow = form.querySelector('[data-assignment-reason-row]');
    const reason = form.querySelector('[data-assignment-reason]');
    const feedback = form.querySelector('[data-assignment-feedback]');
    const submit = form.querySelector('[data-assignment-submit]');
    const selectionLimit = 200;

    function normalize(value) {
        return value.toLocaleLowerCase('tr-TR').normalize('NFD')
            .replace(/[\u0300-\u036f]/g, '').replace(/ı/g, 'i');
    }

    function searchTerms(value) {
        return normalize(value).trim().split(/\s+/).filter(Boolean);
    }

    const students = [...form.querySelectorAll('[data-assignment-student-row]')].map(row => ({
        row,
        checkbox: row.querySelector('input[name="SelectedIds"]'),
        currentUnit: row.dataset.currentUnit || '',
        searchText: normalize(row.dataset.searchText)
    }));
    const units = [...form.querySelectorAll('[data-assignment-unit-option]')].map(option => ({
        option,
        radio: option.querySelector('input[name="UnitId"]'),
        searchText: normalize(option.textContent)
    }));

    function filterStudents() {
        const status = form.querySelector('input[name="studentStatus"]:checked').value;
        const terms = searchTerms(studentSearch.value);
        let count = 0;
        for (const student of students) {
            const matchesStatus = status === 'all' || (status === 'assigned' ? !!student.currentUnit : !student.currentUnit);
            const visible = matchesStatus && terms.every(term => student.searchText.includes(term));
            student.row.hidden = !visible;
            if (visible) count++;
        }
        studentEmpty.hidden = count > 0;
        studentList.hidden = count === 0;
        visibleCount.textContent = `${count} öğrenci`;
        updateAssignment();
    }

    function filterUnits() {
        const terms = searchTerms(unitSearch.value);
        let hasMatches = false;
        for (const unit of units) {
            const visible = terms.every(term => unit.searchText.includes(term));
            unit.option.hidden = !visible;
            hasMatches ||= visible;
        }
        unitOptions.hidden = !hasMatches;
        unitEmpty.hidden = hasMatches;
        unitEmpty.textContent = units.length
            ? 'Aramanıza uyan birim bulunamadı.'
            : 'Atamaya açık çalışma birimi bulunamadı.';
    }

    function updateAssignment() {
        const selected = students.filter(student => student.checkbox.checked);
        const visible = students.filter(student => !student.row.hidden);
        const visibleSelectedCount = visible.filter(student => student.checkbox.checked).length;
        const hiddenSelectedCount = selected.length - visibleSelectedCount;
        selectVisible.disabled = visible.length === 0;
        selectVisible.checked = visible.length > 0 && visibleSelectedCount === visible.length;
        selectVisible.indeterminate = visibleSelectedCount > 0 && visibleSelectedCount < visible.length;
        clearSelection.hidden = selected.length === 0;
        selection.textContent = `${selected.length} öğrenci seçildi` +
            (hiddenSelectedCount ? ` · ${hiddenSelectedCount} öğrenci filtre dışında` : '');

        const selectedUnit = units.find(unit => unit.radio.checked)?.radio;
        unitDetails.hidden = !selectedUnit;
        if (selectedUnit) {
            responsible.textContent = selectedUnit.dataset.unitResponsible || 'Atanmamış';
            unitCount.textContent = selectedUnit.dataset.unitCount;
            capacityRow.hidden = !selectedUnit.dataset.unitCapacity;
            remaining.textContent = selectedUnit.dataset.unitRemaining || '0';
        }

        const changes = selectedUnit ? selected.filter(student => student.currentUnit !== selectedUnit.value) : [];
        const needsReason = changes.some(student => student.currentUnit !== '');
        reasonRow.hidden = !needsReason;
        reason.disabled = !needsReason;
        reason.required = needsReason;
        reason.setCustomValidity(needsReason && reason.value && !reason.value.trim() ? 'Değişiklik gerekçesini yazın.' : '');

        const overLimit = selected.length > selectionLimit;
        let message = '';
        if (overLimit) {
            message = `Bir seferde en fazla ${selectionLimit} öğrenci atanabilir.`;
        } else if (selectedUnit && selected.length > changes.length) {
            const unchangedCount = selected.length - changes.length;
            message = `${unchangedCount} öğrenci zaten bu birimde.`;
        }
        feedback.hidden = !message;
        feedback.textContent = message;

        submit.disabled = !changes.length || overLimit;
        submit.textContent = changes.length
            ? `Seçilen ${changes.length} öğrenciyi ${selectedUnit.dataset.unitName} birimine ata`
            : 'Öğrencileri birime ata';
    }

    studentSearch.addEventListener('input', filterStudents);
    unitSearch.addEventListener('input', filterUnits);
    for (const search of [studentSearch, unitSearch]) {
        search.addEventListener('keydown', event => {
            if (event.key === 'Enter') event.preventDefault();
        });
    }
    form.addEventListener('change', event => {
        if (event.target === selectVisible) {
            for (const student of students) {
                if (!student.row.hidden) student.checkbox.checked = selectVisible.checked;
            }
            updateAssignment();
        } else if (event.target.name === 'studentStatus') {
            filterStudents();
        } else {
            updateAssignment();
        }
    });
    clearSelection.addEventListener('click', () => {
        for (const student of students) student.checkbox.checked = false;
        updateAssignment();
        studentSearch.focus();
    });
    reason.addEventListener('input', updateAssignment);
    filterStudents();
    filterUnits();
});
