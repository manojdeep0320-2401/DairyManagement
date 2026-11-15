(() => {
    const form = document.getElementById('rate-chart-form');
    const body = document.querySelector('#rate-rows tbody');
    const method = document.getElementById('PricingMethod');
    const add = document.getElementById('add-rate-row');
    if (!form || !body || !method || !add) return;

    const renumber = () => [...body.querySelectorAll('.rate-row')].forEach((row, index) => {
        row.querySelectorAll('input').forEach(input => {
            input.name = input.name.replace(/Details\[\d+\]/, `Details[${index}]`);
        });
    });

    const updateMode = () => {
        const selected = method.value;
        const isFixed = selected === '1';
        const isFat = selected === '2';
        const isMatrix = selected === '3';
        document.querySelectorAll('.fat-key').forEach(cell => cell.hidden = !isFat);
        document.querySelectorAll('.fat-from, .fat-to, .snf-from, .snf-to').forEach(cell => cell.hidden = !isMatrix);
        body.querySelectorAll('.rate-row').forEach(row => {
            row.querySelectorAll('.fat-key input').forEach(input => input.disabled = !isFat);
            row.querySelectorAll('.fat-from input, .fat-to input, .snf-from input, .snf-to input').forEach(input => input.disabled = !isMatrix);
        });
        if (isFixed) {
            [...body.querySelectorAll('.rate-row')].slice(1).forEach(row => row.remove());
            add.disabled = true;
        } else {
            add.disabled = false;
        }
        renumber();
    };

    add.addEventListener('click', () => {
        const row = body.querySelector('.rate-row').cloneNode(true);
        row.querySelectorAll('input').forEach(input => {
            if (input.type === 'checkbox') input.checked = false;
            else if (input.name.endsWith('.RatePerLitre')) input.value = '';
            else input.value = '';
        });
        body.appendChild(row);
        renumber();
        updateMode();
    });

    body.addEventListener('click', event => {
        const button = event.target.closest('.remove-rate-row');
        if (!button) return;
        const rows = body.querySelectorAll('.rate-row');
        if (rows.length > 1) button.closest('.rate-row').remove();
        renumber();
        updateMode();
    });

    method.addEventListener('change', updateMode);
    updateMode();
})();
