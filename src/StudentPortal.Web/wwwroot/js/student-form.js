// Form sinh viên: chọn Khoa/Khóa để lọc danh sách Lớp (cascading dropdown bằng Fetch)
(function () {
    'use strict';
    const form = document.getElementById('studentForm');
    if (!form) return;
    const faculty = document.getElementById('FacultyId');
    const cohort = document.getElementById('CohortId');
    const classSelect = document.getElementById('ClassId');

    async function refresh() {
        const params = new URLSearchParams();
        if (faculty.value) params.set('facultyId', faculty.value);
        if (cohort.value) params.set('cohortId', cohort.value);
        const res = await fetch(`${form.dataset.classesUrl}?${params}`);
        if (!res.ok) return;
        const classes = await res.json();
        const current = classSelect.value;
        classSelect.replaceChildren(new Option('— Chọn lớp —', '0'));
        classes.forEach(c => classSelect.add(new Option(`${c.code} - ${c.name}`, c.id, false, String(c.id) === current)));
    }

    faculty.addEventListener('change', refresh);
    cohort.addEventListener('change', refresh);
})();
