(function () {
    const board = document.querySelector('[data-schedule-board]');
    if (!board) return;

    const pxPerMin = parseFloat(getComputedStyle(board).getPropertyValue('--px-per-min')) || 1.2;
    const SNAP = 15;
    const modalEl = document.getElementById('scheduleModal');
    const modalBody = modalEl.querySelector('.modal-content');
    const getModal = () => bootstrap.Modal.getOrCreateInstance(modalEl);

    const selectedDate = board.dataset.selectedDate || '';
    const cinemaId = board.dataset.cinemaId || '';

    // Authoritative "now" from server (avoids timezone drift)
    let loadedAt = Date.now();
    let boardNowBase = parseInt(board.dataset.nowMinute || '0', 10);
    const nowMinute = () => boardNowBase + (Date.now() - loadedAt) / 60000;

    const TOTAL_BOARD_MIN = 21 * 60;   // 06:00 → 03:00 (21 hours)

    let dragMovie = null;
    let dragBlock = null;
    let ghost = null;
    let wasDragging = false;

    const trash = document.querySelector('[data-schedule-trash]');
    const deleteBtn = modalBody.querySelector('[data-delete-schedule]');

    /* ------------ Auto-scroll when first visit ------------ */
    (function autoScrollToNow() {
        const scroller = document.querySelector('[data-schedule-scroll]');
        if (!scroller) return;

        // Only meaningful when the viewed day is today
        if (boardNowBase <= 0 || boardNowBase >= TOTAL_BOARD_MIN) return;

        const nowPos = boardNowBase * pxPerMin;
        const labelW = 170;
        const target = Math.max(0, nowPos - scroller.clientWidth / 3 + labelW);
        scroller.scrollLeft = target;
    })();

    /* ------------ dragstart ------------ */
    board.addEventListener('dragstart', e => {
        wasDragging = true;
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
        // delay lets the click still be ignored if it fires
        setTimeout(() => { wasDragging = false; }, 100);
    });

    /* ------------ dragover ------------ */
    board.addEventListener('dragover', e => {
        if (!dragMovie && !dragBlock) return;
        const track = e.target.closest('.timeline-track');
        if (!track) return;

        const minutes = minutesFromEvent(track, e);
        const dur = dragBlock ? dragBlock.duration : dragMovie.duration;

        if (isPast(minutes) || isExceedBoard(minutes, dur)) {
            removeGhost();
            e.preventDefault();
            e.dataTransfer.dropEffect = 'none';
            return;
        }

        e.preventDefault();
        e.dataTransfer.dropEffect = dragBlock ? 'move' : 'copy';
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
        const dur = dragBlock ? dragBlock.duration : dragMovie.duration;

        if (isPast(minutes) || isExceedBoard(minutes, dur)) {
            dragMovie = null;
            dragBlock = null;
            removeGhost();
            return;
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
                return;                             // no-op: dropped where it was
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

    /* ------------ delete button ------------ */
    if (deleteBtn) {
        deleteBtn.addEventListener('click', async () => {
            if (!confirm('Delete this schedule?')) return;
            const id = deleteBtn.dataset.scheduleId;
            if (!id) return;

            const fd = new FormData();
            fd.append('id', id);
            fd.append('__RequestVerificationToken', csrfToken());

            const res = await fetch('/AdminSchedule/Delete', {
                method: 'POST',
                body: fd,
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            const data = await res.json();
            if (data.success) {
                getModal().hide();
                await refreshTimeline();
            } else {
                alert(data.message || 'Failed to delete schedule.');
            }
        });
    }

    /* ------------ click empty slot ------------ */
    board.addEventListener('click', e => {
        if (wasDragging) return; 

        const block = e.target.closest('.schedule-block');
        if (block) {
            e.stopPropagation();
            openEditModal(block.dataset.scheduleId);
            return;
        }

        const track = e.target.closest('.timeline-track');
        if (!track) return;

        const minutes = minutesFromEvent(track, e);
        if (isPast(minutes)) return;

        openCreateModal(track.dataset.hallId, '', addMinutes(track.dataset.dayStart, minutes + 15));
    });

    /* ------------ helpers ------------ */
    function isPast(minutes) { return minutes < nowMinute(); }

    function isExceedBoard(minutes, duration) {
        return minutes + duration + 30 > TOTAL_BOARD_MIN;   // TOTAL_BOARD_MIN = 21*60 = 1260
    }

    function minutesFromEvent(track, e) {
        const rect = track.getBoundingClientRect();
        const raw = (e.clientX - rect.left) / pxPerMin;
        return Math.max(0, Math.round(raw / SNAP) * SNAP);
    }

    function toLocalInput(d) {
        const p = n => String(n).padStart(2, '0');      //e.g. 9 --> 09
        return `${ d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`; // 2026-12-14T09:29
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

    /* ------------ AJAX timeline refresh ------------ */
    async function refreshTimeline() {
        const scroller = document.querySelector('[data-schedule-scroll]');
        const scrollLeft = scroller ? scroller.scrollLeft : 0;

        const qs = new URLSearchParams({ date: selectedDate, isPartial: true });
        if (cinemaId) qs.set('cinemaId', cinemaId);

        const res = await fetch(`/AdminSchedule/Index?${qs}`);
        const html = await res.text();

        if (!scroller) return;
        scroller.innerHTML = html;

        // Re-anchor "now" to the server value that came with the fresh grid
        const grid = scroller.querySelector('[data-timeline-grid]');
        if (grid?.dataset.nowMinute) {
            boardNowBase = parseInt(grid.dataset.nowMinute, 10);
            loadedAt = Date.now();
        }

        scroller.scrollLeft = scrollLeft;
    }

    /* ------------ modal ------------ */
    async function openCreateModal(hallId, movieId, showtime) {
        modalBody.innerHTML = '<div class="p-5 text-center"><div class="spinner-border"></div></div>';
        getModal().show();
        const qs = new URLSearchParams({ hallId, movieId: movieId || '', showtime });
        const res = await fetch(`/AdminSchedule/GetCreateForm?${qs}`);
        modalBody.innerHTML = await res.text();
        bindModalForm();
    }

    async function openEditModal(scheduleId) {
        modalBody.innerHTML = '<div class="p-5 text-center"><div class="spinner-border"></div></div>';
        getModal().show();
        const res = await fetch(`/AdminSchedule/Edit?id=${encodeURIComponent(scheduleId)}`);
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
            if (!showtimeIn.value || !dur)
            {
                endTimeOut.value = '';
                return;
            }

            const d = new Date(showtimeIn.value);
            d.setMinutes(d.getMinutes() + dur);
            endTimeOut.value = d.toLocaleString();
        }

        movieSel.addEventListener('change', recalcEnd);
        showtimeIn.addEventListener('change', recalcEnd);
        tierSel.addEventListener('change', () => {
            if (!multIn.value)
                multIn.placeholder = tierDefaults[tierSel.value] ?? 'auto';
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
                if (data.success) {
                    getModal().hide();
                    await refreshTimeline();
                }
                else {
                    showToast(
                        data.message || 'Failed to edit schedule. Please try again.',
                        'error'
                    );
                }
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
            method: 'POST',
            body: fd,
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        const data = await res.json();
        if (data.success)
            await refreshTimeline();
        else
            alert(data.message || 'Failed to move schedule.');
    }

    async function deleteBlock(block) {
        const fd = new FormData();
        fd.append('id', block.id);
        fd.append('__RequestVerificationToken', csrfToken());

        const res = await fetch('/AdminSchedule/Delete', {
            method: 'POST',
            body: fd,
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });
        const data = await res.json();
        if (data.success)
            await refreshTimeline();
        else
            alert(data.message || 'Failed to delete schedule.');
    }


})();

function onEditFailure(xhr, status, error) {
    const message = xhr.responseJSON?.message || 'Failed to edit schedule. Please try again.';
    showToast(message, 'error');
}

$(document).on('change', '.cinema-select', function () {
    const $form = $(this).closest('form');

    $.get($form.attr('action'), $form.serialize())
        .done(function (html) {
            $('#timelineTarget').html(html);
        })
        .fail(function (xhr) {
            console.error('Timeline refresh failed', xhr);
            showToast('Could not refresh timeline.', 'error');
        });
});