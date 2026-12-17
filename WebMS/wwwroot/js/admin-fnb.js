$(function () {
    let fnbSearchTimer = null;

    function bindImagePreview(inputSelector, previewSelector) {
        $(document).on('change', inputSelector, function () {
            const file = this.files && this.files[0];
            if (!file) return;

            const reader = new FileReader();
            reader.onload = function (e) {
                $(previewSelector).attr('src', e.target.result).show();
            };
            reader.readAsDataURL(file);
        });
    }

    bindImagePreview('#addFnbImageInput', '#addFnbImagePreview');
    bindImagePreview('#editFnbImageInput', '#editFnbImagePreview');

    // Reset Add modal preview when closed
    $('#addFnbModal').on('hidden.bs.modal', function () {
        $(this).find('form')[0].reset();
        $('#addFnbImagePreview').attr('src', '').hide();
    });

    // Populate Edit modal
    $(document).on('click', '.btn-edit-fnb', function () {
        const $btn = $(this);
        $('#editFnbId').val($btn.data('id'));
        $('#editFnbName').val($btn.data('name'));
        $('#editFnbCategory').val($btn.data('category'));
        $('#editFnbPrice').val($btn.data('price'));
        $('#editFnbStock').val($btn.data('stock'));
        $('#editFnbDescription').val($btn.data('description') || '');
        $('#editFnbImageInput').val('');

        const img = $btn.data('image');
        const $preview = $('#editFnbImagePreview');
        if (img) {
            $preview.attr('src', img).show();
        } else {
            $preview.attr('src', '').hide();
        }
    });

    // Populate Delete modal
    $(document).on('click', '.btn-delete-fnb', function () {
        const $btn = $(this);
        $('#deleteFnbId').val($btn.data('id'));
        $('#deleteFnbName').text($btn.data('name'));
    });

    // Debounced AJAX search & clear ('x' button)
    $(document).on('input search', 'form[data-ajax="true"] input[type="search"]', function () {
        clearTimeout(fnbSearchTimer);
        const form = this.form;
        fnbSearchTimer = setTimeout(function () {
            $(form).submit();
        }, 500);
    });

    // Restore cursor focus in search box after AJAX partial reload
    $(document).on('ajaxComplete', function () {
        const input = document.querySelector('#target input[type="search"]');
        if (input && input.value.length > 0) {
            input.focus();
            input.setSelectionRange(input.value.length, input.value.length);
        }
    });

    // Category dropdown AJAX filter
    $(document).on('change', '#fnbCategoryFilter', function () {
        $('input[name="category"][form="f"]').val($(this).val());
        $('#f').submit();
    });
});