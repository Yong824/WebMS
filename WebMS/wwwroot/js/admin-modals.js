const imageState = [];   // { id, file, previewURL, isMain }

let zoomList = [];
let zoomIdx = 0;
const showZoom = () => $('#zoomImg').attr('src', zoomList[zoomIdx]);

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
    showToast('Cinema deleted successfully!', 'success');
}

function onDeleteFailure(xhr, status, error) {
    showToast('Failed to delete cinema. Please try again.', 'error');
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

// ─── Open modal ────────────────────────────────────────────────────────
$(document).on('click', '[data-popup]', function (e) {
    e.preventDefault();
    const $btn = $(this);
    const url = $btn.data('popup');
    const target = $btn.data('popup-target');

    $.get(url)
        .done(function (html) {
            resetImageState();

            const $modal = $(target);
            $modal.find('.modal-content').html(html);
            $.validator.unobtrusive.parse($modal.find('form'));

            seedExistingImages();
            renderPreviews();

            $modal.modal('show');
        })
        .fail(function (xhr) {
            console.error('Failed to load modal:', xhr);
            alert('Could not load the form.');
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
    $form.addClass('is-loading');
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
        .done(function (response) {

            // Success JSON
            if (typeof response === 'object' && response.success) {
                if ($modal.length) $modal.modal('hide');
                if (response.message) showToast(response.message, 'success');

                // Handle redirect if provided (e.g. from Hall creation)
                if (response.redirectUrl) {
                    window.location.href = response.redirectUrl;
                    return;
                }

                if ($form.data('no-reload') !== true) {
                    $.get(location.pathname + location.search, function (html) {
                        $('#target').html(html);
                    });
                }
                return;
            }
            else {
                if (response?.errors) {
                    const messages = Object.values(response.errors).flat();
                    showToast(messages.join(' | '), 'error');
                }
                else {
                    showToast('An error occurred while saving.','error');
                }
            }

            // Server returned a partial view with validation errors
            $modal.find('.modal-content').html(response);
            $.validator.unobtrusive.parse($modal.find('form'));
            // renderPreviews(); TODO: maybe can remove this line
        })
        .fail(function (xhr) {
            alert('An error occurred while saving.');
            console.error(xhr.status, xhr.responseText);
        })
        .always(function () {
            $form.removeClass('is-loading');
            $form.removeData('submitting');
            $form.find('button[type=submit]').prop('disabled', false);
        });
});

// ─── Submit Delete form ───
$(document).on('submit', 'form[data-ajax-form-dlt]', function (e) {
    e.preventDefault();

    const $form = $(this);
    const $modal = $form.closest('.modal');

    $.ajax({
        url: $form.attr('action'),
        type: 'POST',
        data: $form.serialize()
    })
        .done(function (response) {
            if (!response.success) {
                showToast(response.message, 'error');
                return;
            }

            $modal.modal('hide');
            showToast(response.message, 'success');

            // Refresh only the cinema table
            $.get(location.pathname + location.search, function (html) {
                $('#target').html(html);
            });
        })
        .fail(function (xhr) {
            showToast(
                xhr.responseJSON?.message || 'Failed to delete cinema.',
                'error'
            );
        })
});

// ─── Image Click Handlers ─────────────────────────────────────────────────────────
$(document).on('click', '#btnAddImages', () => $('#Images').click());

$(document).on('change', '#Images', async function () {
    const files = [...this.files];
    this.value = '';                      // allow re-picking same file
    for (const f of files) {
        if (!f.type.startsWith('image/')) continue;
        if (f.size > 3 * 1024 * 1024) {
            alert(`${f.name} exceeds 3 MB.`);
            continue;
        }

        imageState.push({
            id: crypto.randomUUID(),
            file: f,
            previewURL: URL.createObjectURL(f),
            isMain: false,
            isExist: false,
            pendingRemove: false,
        });
    }

    renderPreviews();
});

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




// ─── TODO: To be delete later ─────────────────────────────────────────────────────────
// ─── 1. Open modal on any element with [data-modal-url] ───
$(document).on('click', '[data-modal-url]', function (e) {
    e.preventDefault();
    const $btn = $(this);
    const url = $btn.data('modal-url');
    const target = $btn.data('modal-target');

    $.get(url)
        .done(function (html) {
            const $modal = $(target);
            $modal.find('.modal-content').html(html);
            $.validator.unobtrusive.parse($modal.find('form'));
            $modal.modal('show');
        })
        .fail(function (xhr) {
            console.error('Failed to load modal:', xhr);
            alert('Could not load the form.');
        }
    );
});

// ─── 2. Submit any form with [data-ajax-form] inside a modal ───
// $(document).on('submit', 'form[data-ajax-form]', function (e) {
//     e.preventDefault();
//     const $form = $(this);
//     const $modal = $form.closest('.modal');

//     $.post($form.attr('action'), $form.serialize())
//         .done(function (response) {
//             Case A: success JSON → close and reload
//             if (typeof response === 'object' && response.success) {
//                 const $modal = $form.closest('.modal');
//                 if ($modal.length > 0) {
//                     $modal.modal('hide');
//                 }

//                 if (response.redirectUrl) {
//                     window.location.href = response.redirectUrl;
//                     return;
//                 }

//                 if ($form.data('no-reload') !== true) {
//                     location.reload();
//                 }
//                 return;
//             }

//             Case B: server returned a partial view with validation errors
//             $modal.find('.modal-content').html(response);
//             $.validator.unobtrusive.parse($modal.find('form'));
//         })
//         .fail(function (xhr) {
//             if (xhr.status === 400 && xhr.responseJSON) {
//                 alert('Validation failed. Please check your inputs.');
//                 console.warn(xhr.responseJSON);
//             } else {
//                 alert('An error occurred while saving.');
//                 console.error(xhr);
//             }
//         }
//     );
// });
