(() => {
    document.querySelectorAll('.workday-plan').forEach(form => {
        const boxes = [...form.querySelectorAll('input[name="days"]')];
        if (!boxes.length) return;
        const validate = () => {
            const count = boxes.filter(box => box.checked).length;
            const valid = count >= 1 && count <= 3;
            boxes[0].setCustomValidity(valid ? '' : 'Haftada en az 1, en fazla 3 iş günü seçmelisiniz.');
            return valid;
        };
        boxes.forEach(box => box.addEventListener('change', validate));
        form.addEventListener('submit', event => {
            if (!validate()) { event.preventDefault(); form.reportValidity(); }
        });
        validate();
    });
})();
