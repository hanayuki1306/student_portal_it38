// Danh sách sinh viên: lọc, tìm kiếm, sắp xếp, phân trang bằng Fetch API + Partial View
(function () {
    'use strict';
    const form = document.getElementById('studentFilter');
    const target = document.getElementById('studentTable');
    if (!form || !target) return;

    const pageInput = document.getElementById('Page');
    const sortInput = document.getElementById('Sort');
    const exportLink = document.getElementById('exportLink');
    let controller = null;   // huỷ request cũ khi người dùng gõ tiếp
    let debounceTimer = null;

    function queryString() {
        const params = new URLSearchParams(new FormData(form));
        // Bỏ các tham số rỗng cho URL gọn
        for (const [k, v] of [...params]) if (!v) params.delete(k);
        return params.toString();
    }

    async function load() {
        const qs = queryString();
        controller?.abort();
        controller = new AbortController();
        target.classList.add('sp-loading');
        try {
            const res = await fetch(`${form.dataset.listUrl}?${qs}`, {
                headers: { 'X-Requested-With': 'XMLHttpRequest' },
                signal: controller.signal
            });
            if (res.status === 401 || res.redirected) { window.location.reload(); return; }
            if (!res.ok) throw new Error(res.status);
            target.innerHTML = await res.text();   // HTML do server render (Razor đã encode dữ liệu)
            history.replaceState(null, '', `${window.location.pathname}${qs ? '?' + qs : ''}`);
            if (exportLink) exportLink.href = `${form.dataset.exportUrl}?${qs}`;
        } catch (err) {
            if (err.name !== 'AbortError') SP.toast('Không tải được danh sách sinh viên.', 'danger');
        } finally {
            target.classList.remove('sp-loading');
        }
    }

    function reloadFromFirstPage() { pageInput.value = 1; load(); }

    // Dropdown Lớp phụ thuộc Khoa + Khóa
    async function refreshClasses() {
        const classSelect = document.getElementById('ClassId');
        const params = new URLSearchParams();
        const fac = document.getElementById('FacultyId').value;
        const coh = document.getElementById('CohortId').value;
        if (fac) params.set('facultyId', fac);
        if (coh) params.set('cohortId', coh);
        const res = await fetch(`${form.dataset.classesUrl}?${params}`);
        const classes = res.ok ? await res.json() : [];
        const current = classSelect.value;
        classSelect.replaceChildren(new Option('Tất cả', ''));
        classes.forEach(c => classSelect.add(new Option(c.code, c.id, false, String(c.id) === current)));
    }

    form.addEventListener('submit', e => { e.preventDefault(); reloadFromFirstPage(); });

    form.addEventListener('change', async e => {
        if (e.target.id === 'Keyword') return;
        if (e.target.matches('[data-cascade]')) await refreshClasses();
        reloadFromFirstPage();
    });

    document.getElementById('Keyword').addEventListener('input', () => {
        clearTimeout(debounceTimer);
        debounceTimer = setTimeout(reloadFromFirstPage, 350);   // chờ người dùng gõ xong
    });

    document.getElementById('resetFilter').addEventListener('click', async () => {
        form.querySelectorAll('input:not([type=hidden]), select').forEach(el => {
            if (el.id === 'PageSize') el.value = '15'; else el.value = '';
        });
        sortInput.value = 'code';
        await refreshClasses();
        reloadFromFirstPage();
    });

    // Phân trang và sắp xếp (link nằm trong partial nên dùng event delegation)
    target.addEventListener('click', e => {
        const pageLink = e.target.closest('[data-page]');
        if (pageLink) {
            e.preventDefault();
            if (pageLink.closest('.disabled')) return;
            pageInput.value = pageLink.dataset.page;
            load();
            target.scrollIntoView({ behavior: 'smooth', block: 'start' });
            return;
        }
        const sortLink = e.target.closest('[data-sort]');
        if (sortLink) {
            e.preventDefault();
            sortInput.value = sortLink.dataset.sort;
            reloadFromFirstPage();
        }
    });

    // Sau khi xóa 1 dòng bằng AJAX thì tải lại trang hiện tại để cập nhật tổng số
    document.addEventListener('sp:deleted', () => load());

    if (exportLink) exportLink.href = `${form.dataset.exportUrl}?${queryString()}`;
})();
