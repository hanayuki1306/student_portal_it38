// Trang chủ: tải số liệu tổng quan bằng Fetch API
(async function () {
    const box = document.getElementById('publicStats');
    if (!box) return;
    try {
        const res = await fetch(box.dataset.url, { headers: { 'Accept': 'application/json' } });
        if (!res.ok) throw new Error(res.status);
        const data = await res.json();
        box.querySelectorAll('[data-stat]').forEach(el => {
            const v = data[el.dataset.stat];
            el.textContent = typeof v === 'number' ? v.toLocaleString('vi-VN') : '–';
        });
        const servedAt = document.getElementById('statsServedAt');
        if (servedAt) servedAt.textContent = `Số liệu tạo lúc ${data.servedAt} (được lưu Response Cache 60 giây).`;
    } catch {
        box.querySelectorAll('[data-stat]').forEach(el => el.textContent = '–');
    }
})();
