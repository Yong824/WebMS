let searchTimer = null;

function onVoucherDeleteSuccess() {
    $('.modal.show').modal('hide');
    showToast('Voucher deleted successfully!', 'success');
}

function onVoucherDeleteFailure(xhr) {
    const message = xhr.responseJSON?.message || 'Failed to delete voucher. Please try again.';
    showToast(message, 'error');
}

// Auto search debounce
$(document).on('input', '#f input[type="search"]', function () {
    clearTimeout(searchTimer);
    const form = this.form;
    searchTimer = setTimeout(() => $(form).submit(), 500);
});

// Status dropdown filter
$(document).on('change', '#statusSelect', function () {
    $('#statusFilter').val($(this).val());
    $('#f').submit();
});

// Open modal via [data-popup]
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
            const message = xhr.responseJSON?.message || 'Could not load the form.';
            showToast(message, 'error');
        });
});

// Submit AJAX modal form
$(document).on('submit', 'form[data-ajax-form]', function (e) {
    e.preventDefault();
    const $form = $(this);
    const $modal = $form.closest('.modal');

    if (!$form.valid() || $form.data('submitting')) return;

    $form.data('submitting', true);
    $form.find('.form-loading').addClass('show');
    $form.find('button[type=submit]').prop('disabled', true);

    $.ajax({
        url: $form.attr('action'),
        type: 'POST',
        data: new FormData($form[0]),
        processData: false,
        contentType: false
    })
        .done(function (res) {
            if (typeof res === 'object' && res.success) {
                if ($modal.length) $modal.modal('hide');
                if (res.message) showToast(res.message, 'success');

                $('#target').load('/AdminVoucher/Index', {
                    search: res.search,
                    status: $('#statusFilter').val() || 'All',
                    sort: res.sort,
                    dir: res.dir,
                    page: res.page
                });
                return;
            }

            $modal.find('.modal-content').html(res);
            $.validator.unobtrusive.parse($modal.find('form'));
        })
        .fail(function (xhr) {
            const errors = xhr.responseJSON?.errors;
            if (errors) {
                const messages = Object.values(errors).flat();
                showToast(messages.join(' | '), 'error');
            } else {
                showToast(xhr.responseJSON?.message || 'An error occurred while saving.', 'error');
            }
        })
        .always(function () {
            $form.removeData('submitting');
            $form.find('.form-loading').removeClass('show');
            $form.find('button[type=submit]').prop('disabled', false);
        });
});