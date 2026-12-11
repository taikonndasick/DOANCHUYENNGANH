(() => {
    document.querySelectorAll('body.ktx-ui table.table').forEach(table => {
        if (table.closest('.table-responsive')) return;
        const wrapper = document.createElement('div');
        wrapper.className = 'table-responsive';
        wrapper.tabIndex = 0;
        wrapper.setAttribute('role', 'region');
        wrapper.setAttribute('aria-label', 'Bảng dữ liệu có thể cuộn ngang');
        table.before(wrapper);
        wrapper.append(table);
    });
    const history = document.querySelector('.assistant-history');
    if (history && history.querySelector('.assistant-turn')) history.scrollTop = history.scrollHeight;
    const askForm = document.querySelector('.assistant-composer form');
    if (askForm) askForm.addEventListener('submit', () => {
        if (!askForm.checkValidity()) return;
        const submit = askForm.querySelector('[type="submit"]');
        if (submit) { submit.disabled = true; submit.textContent = 'Đang trả lời…'; }
        askForm.setAttribute('aria-busy', 'true');
    });
    window.addEventListener('pageshow', () => {
        const submit = document.querySelector('.assistant-composer [type="submit"]');
        if (submit) { submit.disabled = false; submit.textContent = 'Gửi câu hỏi'; }
        askForm?.removeAttribute('aria-busy');
    });
})();
