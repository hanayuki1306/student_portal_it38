// Trang thống kê: lấy JSON bằng Fetch và vẽ biểu đồ bằng Chart.js
(async function () {
    'use strict';
    const box = document.getElementById('charts');
    if (!box || typeof Chart === 'undefined') return;

    const palette = ['#1f4e8c', '#f0a202', '#2a9d8f', '#e76f51', '#6c757d', '#8e5ea2'];
    Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    Chart.defaults.maintainAspectRatio = false;

    let data;
    try {
        const res = await fetch(box.dataset.url, { headers: { 'Accept': 'application/json' } });
        if (!res.ok) throw new Error(res.status);
        data = await res.json();
    } catch {
        SP.toast('Không tải được số liệu biểu đồ.', 'danger');
        return;
    }

    const labels = items => items.map(x => x.label);
    const counts = items => items.map(x => x.count);

    function bar(id, items, horizontal = false) {
        new Chart(document.getElementById(id), {
            type: 'bar',
            data: { labels: labels(items), datasets: [{ label: 'Sinh viên', data: counts(items), backgroundColor: palette[0], borderRadius: 6 }] },
            options: { indexAxis: horizontal ? 'y' : 'x', plugins: { legend: { display: false } }, scales: { x: { beginAtZero: true }, y: { beginAtZero: true } } }
        });
    }

    function doughnut(id, items) {
        new Chart(document.getElementById(id), {
            type: 'doughnut',
            data: { labels: labels(items), datasets: [{ data: counts(items), backgroundColor: palette }] },
            options: { plugins: { legend: { position: 'bottom' } }, cutout: '55%' }
        });
    }

    bar('chartFaculty', data.byFaculty, true);
    bar('chartCohort', data.byCohort);
    doughnut('chartStatus', data.byStatus);
    doughnut('chartGender', data.byGender);
    doughnut('chartGpa', data.byGpaBand);
})();
