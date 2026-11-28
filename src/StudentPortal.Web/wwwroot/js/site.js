// Student Portal - tiện ích AJAX dùng chung (Fetch API)
(function () {
    'use strict';

    const csrfToken = document.querySelector('meta[name="csrf-token"]')?.content ?? '';

    /** Gửi POST bằng fetch, kèm anti-forgery token trong header (chống CSRF). */
    async function post(url, data) {
        const body = new URLSearchParams(data ?? {});
        const res = await fetch(url, {
            method: 'POST',
            headers: {
                'RequestVerificationToken': csrfToken,
                'X-Requested-With': 'XMLHttpRequest'
            },
            body
        });
        let json = null;
        try { json = await res.json(); } catch { /* không phải JSON */ }
        if (!res.ok && !json) json = { success: false, message: `Lỗi máy chủ (${res.status}).` };
        return json ?? { success: res.ok };
    }

    /** Hiển thị thông báo nhỏ góc màn hình. Dùng textContent để không chèn HTML (chống XSS). */
    function toast(message, type = 'success') {
        const container = document.getElementById('toastContainer');
        if (!container) return;
        const el = document.createElement('div');
        el.className = `toast align-items-center text-bg-${type} border-0`;
        el.setAttribute('role', 'status');
        el.innerHTML = '<div class="d-flex"><div class="toast-body"></div><button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast" aria-label="Đóng"></button></div>';
        el.querySelector('.toast-body').textContent = message;
        container.appendChild(el);
        const t = new bootstrap.Toast(el, { delay: type === 'danger' ? 6000 : 3500 });
        el.addEventListener('hidden.bs.toast', () => el.remove());
        t.show();
    }

    /** Hộp thoại xác nhận Bootstrap, trả về Promise<boolean>. */
    function confirmDialog(message, okText = 'Đồng ý') {
        return new Promise(resolve => {
            const modalEl = document.getElementById('confirmModal');
            document.getElementById('confirmModalBody').textContent = message;
            const okBtn = document.getElementById('confirmModalOk');
            okBtn.textContent = okText;
            const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
            let confirmed = false;
            const onOk = () => { confirmed = true; modal.hide(); };
            okBtn.addEventListener('click', onOk, { once: true });
            modalEl.addEventListener('hidden.bs.modal', () => {
                okBtn.removeEventListener('click', onOk);
                resolve(confirmed);
            }, { once: true });
            modal.show();
        });
    }

    // Nút xóa: <button data-ajax-delete data-url="..." data-name="...">
    // Nút hành động: <button data-ajax-post data-url="..." data-confirm="..." data-reload="true">
    document.addEventListener('click', async e => {
        const btn = e.target.closest('[data-ajax-delete],[data-ajax-post]');
        if (!btn) return;
        e.preventDefault();

        const isDelete = btn.hasAttribute('data-ajax-delete');
        const question = isDelete ? `Bạn chắc chắn muốn xóa ${btn.dataset.name ?? 'mục này'}?` : btn.dataset.confirm;
        if (question && !(await confirmDialog(question, isDelete ? 'Xóa' : 'Đồng ý'))) return;

        btn.disabled = true;
        try {
            const result = await post(btn.dataset.url);
            toast(result.message ?? (result.success ? 'Thành công' : 'Thất bại'), result.success ? 'success' : 'danger');
            if (!result.success) return;
            if (btn.dataset.redirect) { window.location.href = btn.dataset.redirect; return; }
            if (btn.dataset.reload === 'true') { setTimeout(() => window.location.reload(), 900); return; }
            const row = btn.closest('tr, .card-removable');
            if (row) {
                row.classList.add('sp-fade-out');
                setTimeout(() => {
                    row.remove();
                    document.dispatchEvent(new CustomEvent('sp:deleted'));
                }, 300);
            }
        } catch (err) {
            toast('Không kết nối được máy chủ.', 'danger');
        } finally {
            btn.disabled = false;
        }
    });

    // Tự ẩn alert TempData sau 5 giây
    setTimeout(() => document.querySelectorAll('main > .alert-success').forEach(a => bootstrap.Alert.getOrCreateInstance(a).close()), 5000);

    window.SP = { post, toast, confirm: confirmDialog, csrfToken };
})();

// Form có data-auto-submit: tự gửi khi đổi dropdown. Nút data-print: in trang.
document.addEventListener('change', e => {
    const form = e.target.closest('form[data-auto-submit]');
    if (form && e.target.matches('select')) form.requestSubmit();
});
document.addEventListener('click', e => {
    if (e.target.closest('[data-print]')) window.print();
});
