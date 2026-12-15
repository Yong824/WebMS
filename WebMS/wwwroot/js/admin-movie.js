const imageState = [];   // { id, file, previewURL, isMain }

let zoomList = [];
let zoomIdx = 0;
const showZoom = () => $('#zoomImg').attr('src', zoomList[zoomIdx]);

const posterQueue = [];
let posterQueueRunning = false;

function step(num) {
    if (!zoomList.length) return;
    zoomIdx = (zoomIdx + num + zoomList.length) % zoomList.length;
    showZoom();
}

// Reset whenever a fresh modal is injected
function resetImageState() {
    imageState.forEach(i => URL.revokeObjectURL(i.previewURL));
    imageState.length = 0;
}

function onDeleteSuccess(response) {
    $('.modal.show').modal('hide');
    showToast('Deleted successfully!', 'success');
}

function onDeleteFailure(xhr, status, error) {
    const message = xhr.responseJSON?.message || 'Failed to delete. Please try again.';
    showToast(message, 'error');
}

function renderPreviews() {
    if (!imageState.some(i => i.isMain && !i.pendingRemove)) {
        const first = imageState.find(i => !i.pendingRemove);
        if (first) first.isMain = true;
    }

    const $list = $('#imagePreviewList').empty();
    for (const item of imageState) {
        $('<div>')
            .addClass('image-preview-item')
            .toggleClass('is-main', item.isMain)
            .toggleClass('is-removed', item.pendingRemove)
            .attr('data-id', item.id)
            .append(
                $('<img>').attr({ src: item.previewURL, alt: '' }),
                $('<button>')
                    .attr({ type: 'button', 'aria-label': 'Remove' })
                    .addClass('btn-remove').text('×'),
                item.isMain ? $('<span>').addClass('badge-main').text('Main') : null
            )
            .appendTo($list);
    }
}

function seedExistingImages() {
    $('#imagePreviewList .image-preview-item').each(function () {
        const $t = $(this);

        imageState.push({
            id: $t.data('id'),
            file: null,
            previewURL: $t.find('img').attr('src'),
            isMain: $t.data('is-main') === true,
            isExist: true,
            pendingRemove: false,
        });
    });
    $('#imagePreviewList').empty();
}

function initTomSelects(root = document) {
    root.querySelectorAll('.form-select[multiple]').forEach(el => {

        if (el.tomselect) {
            el.tomselect.destroy();
        }

        new TomSelect(el, {
            plugins: ['remove_button'],
            maxItems: null,
            dropdownParent: null,
            create: false
        });
    });
}

// === Movie ===============================================================================
// ─── Open modal ────────────────────────────────────────────────────────
$(document).on('click', '[data-popup]', function (e) {
    e.preventDefault();

    const $btn = $(this);
    const base = $btn.attr('data-popup');
    const target = $btn.data('popup-target');
    const page = $('#target .pagination .active').text().trim() || 1;

    const params = {
        search: $('#search').val() || '',
        sort: $('#sort').val() || '',
        dir: $('#dir').val() || '',
        page: page
    };

    const url = base + (base.includes('?') ? '&' : '?') + $.param(params);

    $.get(url)
        .done(function (html) {
            resetImageState();

            const $modal = $(target);
            const $content = $modal.find('.modal-content');

            $content.html(html);
            initTomSelects($content[0]);
            $.validator.unobtrusive.parse($modal.find('form'));

            seedExistingImages();
            renderPreviews();

            $modal.modal('show');
        })
        .fail(function (xhr) {
            console.error('Failed to load modal:', xhr);
            const message = xhr.responseJSON?.message || 'Could not load the form.';

            showToast(message, 'error');
        });
});

// ─── Submit form with [data-ajax-form] ─────────────────────────────────
$(document).on('submit', 'form[data-ajax-form]', function (e) {
    e.preventDefault();
    const $form = $(this);
    const $modal = $form.closest('.modal');

    if (!$form.valid()) return;
    if ($form.data('submitting')) return;

    $form.data('submitting', true);
    $form.find('.form-loading').addClass('show');
    $form.find('button[type=submit]').prop('disabled', true);
    const fd = new FormData($form[0]);

    const kept = imageState.filter(i => !i.pendingRemove);
    const removed = imageState.filter(i => i.isExist && i.pendingRemove);
    const uploads = kept.filter(i => !i.isExist);

    removed.forEach(i => fd.append('RemoveImageIds', i.id));

    fd.append('MainImageIndex', kept.findIndex(i => i.isMain));
    uploads.forEach(i => fd.append('Images', i.file));

    if (kept.length > 20) { alert('Maximum 20 images.'); return; }

    $.ajax({
        url: $form.attr('action'),
        type: 'POST',
        data: fd,
        processData: false,   // let browser handle FormData
        contentType: false,   // browser sets multipart boundary
    })
        .done(function (res) {

            // Success JSON
            if (typeof res === 'object' && res.success) {
                if ($modal.length) $modal.modal('hide');
                if (res.message) showToast(res.message, 'success');

                // Handle redirect if provided (e.g. from Hall creation)
                if (res.redirectUrl) {
                    window.location.href = res.redirectUrl;
                    return;
                }

                if ($form.data('no-reload') !== true) {
                    $('#target').load('/AdminMovie/Index', {
                        search: res.search,
                        sort: res.sort,
                        dir: res.dir,
                        page: res.page
                    });
                }
                return;
            }
            else {
                if (res?.errors) {
                    const messages = Object.values(res.errors).flat();
                    showToast(messages.join(' | '), 'error');
                }
                else {
                    showToast('An error occurred while saving.', 'error');
                }
            }

            // Server returned a partial view with validation errors
            $modal.find('.modal-content').html(res);
            $.validator.unobtrusive.parse($modal.find('form'));
        })
        .fail(function (xhr) {
            console.error(xhr.status, xhr.responseText);
            const res = xhr.responseJSON;

            if (res?.errors) {
                const messages = Object.values(res.errors).flat();
                showToast(messages.join(' | '), 'error');
            }
            else {
                const message = res?.message || 'An error occurred while saving.';
                showToast(message, 'error');
            }
        })
        .always(function () {
            $form.removeData('submitting');
            $form.find('.form-loading').removeClass('show');
            $form.find('button[type=submit]').prop('disabled', false);
        });
});

// ─── Image Click Handlers ─────────────────────────────────────────────────────────
$(document).on('click', '#btnAddImages', () => $('#Images').click());

$(document).on('change', '#Images', function () {
    const files = [...this.files];
    this.value = '';
    for (const f of files) {
        if (!f.type.startsWith('image/')) continue;
        if (f.size > 3 * 1024 * 1024) { alert(`${f.name} exceeds 3 MB.`); continue; }
        posterQueue.push(f);
    }
    if (!posterQueueRunning) runPosterQueue();
});

async function runPosterQueue() {
    posterQueueRunning = true;
    while (posterQueue.length) {
        const file = posterQueue.shift();
        await new Promise((resolve) => {
            openPosterEditor(file, (posterFile) => {
                imageState.push({
                    id: crypto.randomUUID(),
                    file: posterFile,
                    previewURL: URL.createObjectURL(posterFile),
                    isMain: false,
                    isExist: false,
                    pendingRemove: false,
                });
                renderPreviews();
            });
            $('#posterEditorModal').one('hidden.bs.modal', () => resolve());
        });
    }
    posterQueueRunning = false;
}

// change an image to main by a click
$(document).on('click', '.image-preview-item', function () {
    const item = imageState.find(i => i.id === $(this).data('id'));
    if (!item || item.pendingRemove) return;
    imageState.forEach(i => { i.isMain = (i === item); });
    renderPreviews();
});

// Click X to remove image
$(document).on('click', '.image-preview-item .btn-remove', function (e) {
    e.stopPropagation();
    const id = $(this).closest('.image-preview-item').data('id');
    const idx = imageState.findIndex(i => i.id === id);
    if (idx === -1) return;

    const item = imageState[idx];

    if (item.isExist) {
        item.pendingRemove = !item.pendingRemove;
        if (item.pendingRemove && item.isMain) item.isMain = false;
    } else {
        URL.revokeObjectURL(item.previewURL);
        imageState.splice(idx, 1);
    }
    renderPreviews();

});

// ─── Image Zoom In Preview ─────────────────────────────────────────────────────────
$(document).on('click', '[data-zoom]', function () {
    zoomList = $(this).data('zoom').split('|');
    zoomIdx = +$(this).data('start') || 0;
    showZoom();
    $('#zoom').css({
        display: 'flex'
    });
});

$(document).on('click', '#zoom', function (e) {
    if (e.target === this) $(this).hide();
});

// buttons
$(document).on('click', '[data-lb]', function () {
    step(this.dataset.lb === 'prev' ? -1 : 1);
});

// keyboard
$(document).on('keydown', e => {
    if (!$('#zoom').is(':visible')) return;
    if (e.key === 'Escape') $('#zoom').hide();
    if (e.key === 'ArrowLeft') step(-1);
    if (e.key === 'ArrowRight') step(1);
});

// ─── Helper ─────────────────────────────────────────────────────────
function loadImage(file) {
    return new Promise((resolve, reject) => {
        const img = new Image();
        const url = URL.createObjectURL(file);
        img.onload = () => { URL.revokeObjectURL(url); resolve(img); };
        img.onerror = reject;
        img.src = url;
    });
}


// === Movie Type (mt) ===============================================================================
$(document).on('click', '[data-popup-mt]', function (e) {
    e.preventDefault();

    const $btn = $(this);
    const base = $btn.attr('data-popup-mt');
    const target = $btn.data('popup-target');
    const page = $('#target .pagination .active').text().trim() || 1;

    const params = {
        search: $('#search').val() || '',
        sort: $('#sort').val() || '',
        dir: $('#dir').val() || '',
        page: page
    };

    const url = base + (base.includes('?') ? '&' : '?') + $.param(params);

    $.get(url)
        .done(function (html) {
            const $modal = $(target);
            $modal.find('.modal-content').html(html);
            $.validator.unobtrusive.parse($modal.find('form'));
            $modal.modal('show');
        })
        .fail(function (xhr) {
            console.error('Failed to load modal:', xhr);
            const message = xhr.responseJSON?.message || 'Could not load the form.';

            showToast(message, 'error');
        });
});

$(document).on('submit', 'form[data-ajax-form-mt]', function (e) {
    e.preventDefault();
    const $form = $(this);
    const $modal = $form.closest('.modal');

    if (!$form.valid()) return;
    if ($form.data('submitting')) return;

    $form.data('submitting', true);
    $form.find('.form-loading').addClass('show');
    $form.find('button[type=submit]').prop('disabled', true);

    $.post($form.attr('action'), $form.serialize())
        .done(function (res) {
            // Case A: Success JSON
            if (typeof res === 'object' && res.success) {
                if ($modal.length) $modal.modal('hide');
                if (res.message) showToast(res.message, 'success');

                // Handle redirect if provided (e.g., from Hall creation)
                if (res.redirectUrl) {
                    window.location.href = res.redirectUrl;
                    return;
                }

                if ($form.data('no-reload') !== true) {
                    $('#target').load('/AdminMovie/MovieType', {
                        search: res.search,
                        sort: res.sort,
                        dir: res.dir,
                        page: res.page
                    });
                }

                return;
            }

            // Case B: Server returned a partial view with validation errors
            $modal.find('.modal-content').html(res);
            $.validator.unobtrusive.parse($modal.find('form'));
        })
        .fail(function (xhr) {
            if (xhr.status === 400 && xhr.responseJSON) {
                alert('Validation failed. Please check your inputs.');
                console.warn(xhr.responseJSON);
            } else {
                alert('An error occurred while saving.');
                console.error(xhr);
            }
        })
        .always(function () {
            $form.removeData('submitting');
            $form.find('.form-loading').removeClass('show');
            $form.find('button[type=submit]').prop('disabled', false);
        });
});

// ========================================================================
// === Poster Editor ======================================================
// ========================================================================

const POSTER_W = 600;
const POSTER_H = 900;
const POSTER_LOGO_URL = 'images/general/bello_logo.png';

let posterCanvas = null;
let posterImageObj = null;
let posterState = {
    file: null,
    callback: null,
    textObjects: {}
};

function createFreshPosterCanvas() {
    const wrap = document.getElementById('posterCanvasWrap');
    if (!wrap) {
        console.warn('[poster] #posterCanvasWrap missing in DOM');
        return null;
    }

    wrap.innerHTML = '<canvas id="posterCanvas"></canvas>';
    posterCanvas = new fabric.Canvas('posterCanvas', {
        width: POSTER_W,
        height: POSTER_H,
        backgroundColor: '#000',
        selection: true,
        preserveObjectStacking: true,
    });
    return posterCanvas;
}

function destroyPosterCanvas() {
    const wrap = document.getElementById('posterCanvasWrap');
    if (wrap) wrap.innerHTML = '';

    posterCanvas = null;
    posterImageObj = null;
    posterState.textObjects = {};
}

function fitImageCover() {
    if (!posterImageObj || !posterCanvas) return;

    // Guard: Fabric 5 sometimes reports width/height === 0 before paint
    const w = posterImageObj.width || posterImageObj._element?.naturalWidth || 0;
    const h = posterImageObj.height || posterImageObj._element?.naturalHeight || 0;
    if (!w || !h) {
        console.warn('[poster] image has zero size, aborting fit');
        return;
    }

    const s = Math.max(POSTER_W / w, POSTER_H / h);
    posterImageObj.set({
        scaleX: s, scaleY: s,
        left: POSTER_W / 2, top: POSTER_H / 2,
        originX: 'center', originY: 'center',
        selectable: true,
    });
    posterCanvas.add(posterImageObj);           // ensure it's on canvas
    posterCanvas.setActiveObject(posterImageObj);
    posterCanvas.renderAll();
    console.log('[poster] image fitted at scale', s);
}

function fitImageContain() {
    if (!posterImageObj || !posterCanvas) return;
    const w = posterImageObj.width || posterImageObj._element?.naturalWidth || 0;
    const h = posterImageObj.height || posterImageObj._element?.naturalHeight || 0;
    if (!w || !h) return;

    const s = Math.min(POSTER_W / w, POSTER_H / h);
    posterImageObj.set({
        scaleX: s, scaleY: s,
        left: POSTER_W / 2, top: POSTER_H / 2,
        originX: 'center', originY: 'center',
    });
    posterCanvas.renderAll();
}

function addOverlayLogo() {
    if (!posterCanvas) return;
    fabric.Image.fromURL(POSTER_LOGO_URL, (img) => {
        if (!posterCanvas) return;
        img.scaleToWidth(120);
        img.set({ left: POSTER_W - 130, top: 20, selectable: true, opacity: 0.95 });
        posterCanvas.add(img);
        posterCanvas.setActiveObject(img);
        posterCanvas.renderAll();
    }, { crossOrigin: 'anonymous' });
}

function addOrUpdateText(key, text, opts) {
    if (!posterCanvas) return;
    if (posterState.textObjects[key]) {
        posterCanvas.remove(posterState.textObjects[key]);
        delete posterState.textObjects[key];
    }
    const t = new fabric.Text(text, {
        left: POSTER_W / 2,
        top: opts.top ?? POSTER_H - 100,
        originX: 'center',
        fontSize: opts.fontSize ?? 24,
        fill: '#ffffff',
        fontWeight: opts.fontWeight ?? 'bold',
        fontFamily: 'Arial, Helvetica, sans-serif',
        shadow: new fabric.Shadow({ color: 'rgba(0,0,0,0.85)', blur: 6, offsetX: 2, offsetY: 2 }),
        selectable: true,
    });
    posterCanvas.add(t);
    posterState.textObjects[key] = t;
    posterCanvas.setActiveObject(t);
    posterCanvas.renderAll();
}

function applyOverlayText(key) {
    const map = {
        'text-director': { input: '#posterDirector', top: POSTER_H - 150, fontSize: 26, fontWeight: 'bold' },
        'text-production': { input: '#posterProduction', top: POSTER_H - 95, fontSize: 20, fontWeight: 'normal' },
        'text-release': { input: '#posterRelease', top: POSTER_H - 50, fontSize: 18, fontWeight: 'normal' },
    };
    const cfg = map[key];
    if (!cfg) return;

    let val = $(cfg.input).val();
    if (!val) {
        $(cfg.input).focus();
        return;
    }

    if (key === 'text-release') {
        const d = new Date(val);
        if (!isNaN(d))
            val = d.toLocaleDateString('en-US', { year: 'numeric', month: 'long', day: 'numeric' });
    }
    addOrUpdateText(key, val, cfg);
}

// ─── Open editor ──────────────────────────────────────────────────────
function openPosterEditor(file, onApply) {
    posterState = {
        file,
        callback: onApply,
        textObjects: {}
    };

    $('#posterEditorModal')
        .off('shown.bs.modal.poster')          // avoid duplicate handlers
        .one('shown.bs.modal.poster', function onShown() {
            createFreshPosterCanvas();
            if (!posterCanvas) {
                showToast('Poster editor failed to initialize.', 'error');
                $('#posterEditorModal').modal('hide');
                if (onApply) onApply(null);
                return;
            }

            // Pre-fill overlay inputs from the movie form
            $('#posterDirector').val($('input[name="Director"]').val() || '');
            $('#posterProduction').val('');
            $('#posterRelease').val($('input[name="ReleaseAt"]').val() || '');

            // Load image via NATIVE Image element (bypasses fabric.Image.fromURL quirks)
            const reader = new FileReader();
            reader.onload = (e) => {
                const imgEl = new Image();
                imgEl.onload = () => {
                    if (!posterCanvas) return;     // modal closed while loading
                    posterImageObj = new fabric.Image(imgEl, {
                        selectable: true,
                        crossOrigin: 'anonymous',
                    });
                    console.log('[poster] image loaded', imgEl.naturalWidth, 'x', imgEl.naturalHeight);
                    fitImageCover();
                };
                imgEl.onerror = () => {
                    console.error('[poster] native image failed to load');
                    showToast('Could not load the selected image.', 'error');
                };
                imgEl.src = e.target.result;
            };
            reader.onerror = () => {
                console.error('[poster] FileReader failed');
                showToast('Could not read the selected file.', 'error');
            };
            reader.readAsDataURL(file);
        });

    // Show modal AFTER handler is registered
    $('#posterEditorModal').modal('show');
}

// ─── Event bindings ───────────────────────────────────────────────────
$(document).on('click', '#btnFitCover', fitImageCover);
$(document).on('click', '#btnFitContain', fitImageContain);
$(document).on('click', '#btnResetImage', function () {
    if (!posterCanvas || !posterImageObj) return;
    posterCanvas.remove(posterImageObj);
    posterImageObj = null;
    const reader = new FileReader();
    reader.onload = (e) => {
        const imgEl = new Image();
        imgEl.onload = () => {
            if (!posterCanvas) return;
            posterImageObj = new fabric.Image(imgEl, { selectable: true });
            fitImageCover();
        };
        imgEl.src = e.target.result;
    };
    reader.readAsDataURL(posterState.file);
});

$(document).on('click', '[data-add-overlay]', function () {
    const type = $(this).data('add-overlay');
    if (type === 'logo') addOverlayLogo();
    else applyOverlayText(type);
});

$(document).on('input', '#posterDirector, #posterProduction, #posterRelease', function () {
    const map = { posterDirector: 'text-director', posterProduction: 'text-production', posterRelease: 'text-release' };
    const key = map[this.id];
    if (key && posterState.textObjects[key]) applyOverlayText(key);
});

$(document).on('click', '#btnApplyPoster', function () {
    if (!posterCanvas) return;

    posterCanvas.discardActiveObject();
    posterCanvas.renderAll();

    const rawCanvas = posterCanvas.toCanvasElement(1);   // 1 = multiplier (full res)

    if (typeof rawCanvas.toBlob !== 'function') {
        showToast('Poster export is not supported in this browser.', 'error');
        return;
    }

    rawCanvas.toBlob(function (blob) {
        if (!blob) {
            showToast('Failed to generate poster.', 'error');
            return;
        }

        const posterFile = new File(
            [blob],
            (posterState.file?.name || 'poster') + '.jpg',
            {
                type: 'image/jpeg',
                lastModified: Date.now()
            }
        );

        if (posterState.callback)
            posterState.callback(posterFile);

        $('#posterEditorModal').modal('hide');
    }, 'image/jpeg', 0.92);
});

$('#posterEditorModal').on('hidden.bs.modal', destroyPosterCanvas);