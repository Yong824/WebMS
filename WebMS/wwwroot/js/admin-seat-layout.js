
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
