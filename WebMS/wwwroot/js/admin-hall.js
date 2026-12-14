$(function () {
    $('[layout-action]').trigger('change');
});

function onDeleteSuccess(response) {
    $('.modal.show').modal('hide');
    showToast('Hall deleted successfully!', 'success');
}

function onDeleteFailure(xhr, status, error) {
    const message = xhr.responseJSON?.message || 'Failed to delete hall. Please try again.';
    showToast(message, 'error');
}

function loadLayoutPreview(layoutId, container = '#previewContainer', content = '#previewContent') {
    const $preview = $(container);
    const $content = $(content);
    if (!layoutId || !$preview.length || !$content.length) return;

    $.get('/AdminHall/GetPreview', { layoutId: layoutId }, function (html) {
        $content.html(html);
        $preview.removeClass('d-none');
    });
}

$(document).on('change', '[layout-action]', function () {
    const isTemplate = this.value === 'UseTemplate';

    $('#templateContainer').toggleClass('d-none', !isTemplate);
    $('#previewContainer').toggleClass('d-none', !isTemplate);

    if (!isTemplate) {
        $('#templateContainer select').val('').trigger('change');
        $('#previewContent').empty();
    }
});

$(document).on('change', '[layout-preview]', function () {
    const layoutId = this.value;
    if (!layoutId) {
        $('#previewContainer').addClass('d-none');
        return;
    }
    loadLayoutPreview(layoutId);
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
                if ($modal.length) $modal.modal('hide');
                if (res.message) showToast(res.message, 'success');

                // Handle redirect if provided (e.g., from Hall creation)
                if (res.redirectUrl) {
                    window.location.href = res.redirectUrl;
                    return;
                }

                if ($form.data('no-reload') !== true) {
                    $('#target').load('/AdminHall/Index', {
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

$(document).on('mouseenter', '.um-table .seat-layout', function () {
    // get the data-layout-id value
    const layoutId = $(this).data('layout-id');

    const $container = $(this).find('.previewTblContainer');
    const $content = $container.find('.previewTblContent');

    if (layoutId && !$content.data('loaded')) {
        loadLayoutPreview(layoutId, $container, $content);
        $content.data('loaded', true);
    }
});

// Trigger when bootstrap dialog displayed to user
$(document).on('shown.bs.modal', '.modal', function () {
    const $preview = $(this).find('#previewContainer[data-layout-id]');
    if (!$preview.length) return;

    const layoutId = $preview.data('layout-id');
    if (layoutId) {
        loadLayoutPreview(layoutId);
    }
});

// Track dirty state so we can warn before navigating away
$(document).on('input change', 'form[data-ajax-form]', function () {
    $(this).data('dirty', true);
});

// Click on existing-layout preview -> go to seat layout editor
$(document).on('click', '#previewContainer[data-layout-id] #previewContent', function () {
    const $container = $(this).closest('#previewContainer');
    const url = $container.data('edit-url');
    if (!url) return;

    const $form = $(this).closest('form');
    if ($form.data('dirty') && !confirm('You have unsaved changes. Continue to the seat layout editor?')) {
        return;
    }

    window.location.href = url;
});
