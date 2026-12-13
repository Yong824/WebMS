
function onDeleteSuccess(response) {
    $('.modal.show').modal('hide');
    showToast('Seat layout template deleted successfully!', 'success');
}

function onDeleteFailure(xhr, status, error) {
    const message = xhr.responseJSON?.message || 'Failed to delete seat layout template. Please try again.';
    showToast(message, 'error');
}

function loadLayoutPreview(layoutId) {
    const $preview = $('#previewTblContainer');
    const $content = $('#previewTblContent');
    if (!layoutId || !$preview.length || !$content.length) return;

    $.get('/AdminSeatLayout/GetPreview', { layoutId: layoutId }, function (html) {
        $content.html(html);
        $preview.removeClass('d-none');
    });
}

$(document).on('mouseenter', '.um-table .seat-layout', function () {
    // get the data-layout-id value
    const layoutId = $(this).data('layout-id');

    // get the .popup inside the cell
    const $popup = $(this).find('.popup');

    // load the layout preview
    if (layoutId) {
        loadLayoutPreview(layoutId);
    }
});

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




// $(document).on('change', '[layout-preview]', function () {
//     const layoutId = this.value;
//     if (!layoutId) {
//         $('#previewContainer').addClass('d-none');
//         return;
//     }
//     loadLayoutPreview(layoutId);
// });

/*
$(document).on('submit', 'form[data-ajax-form]', function (e) {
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
                if ($modal.length > 0) {
                    $modal.modal('hide');
                }

                // Handle redirect if provided (e.g., from Hall creation)
                if (res.redirectUrl) {
                    window.location.href = res.redirectUrl;
                    return;
                }

                if ($form.data('no-reload') !== true) {
                    $('#target').load('/AdminSeatLayout/Index', {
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
*/


