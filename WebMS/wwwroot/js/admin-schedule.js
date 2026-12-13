(function () {
    const board = document.querySelector('[data-schedule-board]');
    if (!board) return;

    const pxPerMin = parseFloat(getComputedStyle(board).getPropertyValue('--px-per-min')) || 1.2;
    const SNAP = 15;
    const modalEl = document.getElementById('scheduleModal');
    const modalBody = modalEl.querySelector('.modal-content');
    const getModal = () => bootstrap.Modal.getOrCreateInstance(modalEl);

    // Authoritative "now" from server (avoids timezone drift)
    const loadedAt = Date.now();
    const boardNowBase = parseInt(board.dataset.nowMinute || '0', 10);
    const nowMinute = () => boardNowBase + (Date.now() - loadedAt) / 60000;

    let dragMovie = null;
    let dragBlock = null;
    let ghost = null;

    const trash = document.querySelector('[data-schedule-trash]');

    /* ------------ dragstart ------------ */
    board.addEventListener('dragstart', e => {
        const card = e.target.closest('[data-movie-id]');
        if (card) {
            dragMovie = {
                id: card.dataset.movieId,
                name: card.dataset.movieName || '',
                duration: parseInt(card.dataset.duration || '0', 10)
            };
            e.dataTransfer.effectAllowed = 'copy';
            e.dataTransfer.setData('application/x-schedule-movie', dragMovie.id);
            e.dataTransfer.setData('text/plain', dragMovie.id);
            return;
        }

        const block = e.target.closest('.schedule-block');
        if (block) {
            dragBlock = {
                id: block.dataset.scheduleId,
                hallId: block.dataset.hallId,
                showtime: block.dataset.showtime,
                duration: parseInt(block.dataset.duration || '0', 10)
            };
            block.classList.add('dragging');
            e.dataTransfer.effectAllowed = 'move';
            e.dataTransfer.setData('application/x-schedule-block', dragBlock.id);
            e.dataTransfer.setData('text/plain', dragBlock.id);
            trash?.classList.add('active');
        }
    });

    /* ------------ dragend (cleanup) ------------ */
    board.addEventListener('dragend', () => {
        dragMovie = null;
        dragBlock = null;
        removeGhost();
        board.querySelectorAll('.schedule-block.dragging')
            .forEach(el => el.classList.remove('dragging'));
        trash?.classList.remove('active', 'over');
    });

    /* ------------ dragover ------------ */
    board.addEventListener('dragover', e => {
        if (!dragMovie && !dragBlock) return;
        const track = e.target.closest('.timeline-track');
        if (!track) return;

        const minutes = minutesFromEvent(track, e);
        if (isPast(minutes)) {
            removeGhost();
            e.preventDefault();
            e.dataTransfer.dropEffect = 'none';
            return;
        }

        e.preventDefault();
        e.dataTransfer.dropEffect = dragBlock ? 'move' : 'copy';

        const dur = dragBlock ? dragBlock.duration : dragMovie.duration;
        showGhost(track, minutes, dur + 30);
    });

    board.addEventListener('dragleave', e => {
        const track = e.target.closest('.timeline-track');
        if (!track) return;
        if (e.relatedTarget && track.contains(e.relatedTarget)) return;
        removeGhost();
    });

    /* ------------ drop on a timeline ------------ */
    board.addEventListener('drop', e => {
        const track = e.target.closest('.timeline-track');
        if (!track) return;
        if (!dragMovie && !dragBlock) return;

        e.preventDefault();
        const minutes = minutesFromEvent(track, e);
        if (isPast(minutes)) {
            dragMovie = null; dragBlock = null; removeGhost(); return;
        }

        // --- Moving an existing block ---
        if (dragBlock) {
            const newHallId = track.dataset.hallId;
            const newShow = addMinutes(track.dataset.dayStart, minutes + 15);
            const block = dragBlock;
            dragBlock = null;
            removeGhost();

            if (newHallId === block.hallId &&
                Math.abs(new Date(newShow).getTime() - new Date(block.showtime).getTime()) < 60_000) {
                return;                                     // no-op: dropped where it was
            }
            moveBlock(block, newHallId, newShow);
            return;
        }

        // --- Creating from a movie card ---
        const movie = dragMovie;
        const showtime = addMinutes(track.dataset.dayStart, minutes + 15);
        dragMovie = null;
        removeGhost();
        openCreateModal(track.dataset.hallId, movie.id, showtime);
    });

    /* ------------ trash zone ------------ */
    if (trash) {
        trash.addEventListener('dragover', e => {
            if (!dragBlock) return;
            e.preventDefault();
            e.dataTransfer.dropEffect = 'move';
            trash.classList.add('over');
        });
        trash.addEventListener('dragleave', e => {
            if (e.relatedTarget && trash.contains(e.relatedTarget)) return;
            trash.classList.remove('over');
        });
        trash.addEventListener('drop', async e => {
            if (!dragBlock) return;
            e.preventDefault();
            trash.classList.remove('over');
            const block = dragBlock;
            dragBlock = null;
            if (confirm('Delete this schedule?')) {
                await deleteBlock(block);
            }
        });
    }

    /* ------------ click empty slot ------------ */
    board.addEventListener('click', e => {
        if (e.target.closest('.schedule-block')) return;
        const track = e.target.closest('.timeline-track');
        if (!track) return;
        const minutes = minutesFromEvent(track, e);
        if (isPast(minutes)) return;
        openCreateModal(track.dataset.hallId, '', addMinutes(track.dataset.dayStart, minutes + 15));
    });

    /* ------------ helpers ------------ */
    function isPast(minutes) { return minutes < nowMinute(); }

    function minutesFromEvent(track, e) {
        const rect = track.getBoundingClientRect();
        const raw = (e.clientX - rect.left) / pxPerMin;
        return Math.max(0, Math.round(raw / SNAP) * SNAP);
    }

    function toLocalInput(d) {
        const p = n => String(n).padStart(2, '0');
        return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
    }
    function addMinutes(iso, mins) {
        const d = new Date(iso);
        d.setMinutes(d.getMinutes() + mins);
        return toLocalInput(d);
    }
    function showGhost(track, minutes, totalMin) {
        removeGhost();
        ghost = document.createElement('div');
        ghost.className = 'schedule-ghost';
        ghost.style.left = (minutes * pxPerMin) + 'px';
        ghost.style.width = (totalMin * pxPerMin) + 'px';
        track.appendChild(ghost);
    }
    function removeGhost() { if (ghost) { ghost.remove(); ghost = null; } }

    /* ------------ modal ------------ */
    async function openCreateModal(hallId, movieId, showtime) {
        modalBody.innerHTML = '<div class="p-5 text-center"><div class="spinner-border"></div></div>';
        getModal().show();
        const qs = new URLSearchParams({ hallId, movieId: movieId || '', showtime });
        const res = await fetch(`/AdminSchedule/GetCreateForm?${qs}`);
        modalBody.innerHTML = await res.text();
        bindModalForm();
    }

    function bindModalForm() {
        const form = modalBody.querySelector('form[data-ajax-form]');
        if (!form) return;
        const movieSel = form.querySelector('#MovieId');
        const showtimeIn = form.querySelector('#Showtime');
        const endTimeOut = form.querySelector('#scheduleEndTime');
        const tierSel = form.querySelector('#ShowtimeTier');
        const multIn = form.querySelector('#TimeMultiplier');

        const tierDefaults = { '0': '0.80', '1': '1.00', '2': '1.20' };

        function roundUpToNext15(d) {
            d = new Date(d);
            d.setSeconds(0, 0);
            const m = d.getMinutes();
            d.setMinutes(m + (m % 15 === 0 ? 0 : 15 - (m % 15)));
            return d;
        }
        showtimeIn.min = toLocalInput(roundUpToNext15(new Date()));

        function currentDuration() {
            const opt = movieSel.selectedOptions[0];
            return opt ? parseInt(opt.dataset.duration || '0', 10) : 0;
        }
        function recalcEnd() {
            const dur = currentDuration();
            if (!showtimeIn.value || !dur) { endTimeOut.value = ''; return; }
            const d = new Date(showtimeIn.value);
            d.setMinutes(d.getMinutes() + dur);
            endTimeOut.value = d.toLocaleString();
        }

        movieSel.addEventListener('change', recalcEnd);
        showtimeIn.addEventListener('change', recalcEnd);
        tierSel.addEventListener('change', () => {
            if (!multIn.value) multIn.placeholder = tierDefaults[tierSel.value] ?? 'auto';
        });
        multIn.placeholder = tierDefaults[tierSel.value] ?? 'auto';
        recalcEnd();

        form.addEventListener('submit', async ev => {
            ev.preventDefault();
            const res = await fetch(form.action, {
                method: 'POST',
                body: new FormData(form),
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            const ct = res.headers.get('content-type') || '';
            if (ct.includes('application/json')) {
                const data = await res.json();
                if (data.success) { getModal().hide(); window.location.reload(); }
                return;
            }
            modalBody.innerHTML = await res.text();
            bindModalForm();
        });
    }

    /* ------------ API ------------ */
    function csrfToken() {
        const el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    }

    async function moveBlock(block, newHallId, newShowtime) {
        const fd = new FormData();
        fd.append('id', block.id);
        fd.append('hallId', newHallId);
        fd.append('showtime', newShowtime);
        fd.append('__RequestVerificationToken', csrfToken());

        const res = await fetch('/AdminSchedule/Move', {
            method: 'POST', body: fd,
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        const data = await res.json();
        if (data.success) window.location.reload();
        else alert(data.message || 'Failed to move schedule.');
    }

    async function deleteBlock(block) {
        const fd = new FormData();
        fd.append('id', block.id);
        fd.append('__RequestVerificationToken', csrfToken());

        const res = await fetch('/AdminSchedule/Delete', {
            method: 'POST', body: fd,
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        const data = await res.json();
        if (data.success) window.location.reload();
        else alert(data.message || 'Failed to delete schedule.');
    }
})();