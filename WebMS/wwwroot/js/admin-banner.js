$(function () {
    const $modal = $('#bannerModal');
    if (!$modal.length) return;

    const defaultSortOrder = $modal.data('default-sort') || 1;
    const trailerMap = $modal.data('trailers') || {};

    // Auto-fill trailer URL when movie changes
    $('#bannerFormMovieId').on('change', function () {
        const movieId = $(this).val();
        $('#bannerFormTrailerUrl').val(trailerMap[movieId] || '');
    });

    // Live Image Preview
    $('#bannerFormFileInput').on('change', function () {
        const file = this.files && this.files[0];
        if (!file) return;

        const reader = new FileReader();
        reader.onload = function (e) {
            $('#bannerFormPreview').attr('src', e.target.result).show();
        };
        reader.readAsDataURL(file);
    });

    // Add Mode
    $('#btnOpenAddBanner').on('click', function () {
        $('#bannerFormId').val('');
        $('#bannerFormMovieId').val('');
        $('#bannerFormSortOrder').val(defaultSortOrder);
        $('#bannerFormFileInput').val('').prop('required', true);
        $('#bannerFormPreview').attr('src', '').hide();
        $('#bannerFormTrailerUrl').val('');
        $('#bannerFormStartDate').val('');
        $('#bannerFormEndDate').val('');
        $('#bannerFormIsActive').prop('checked', true);

        $('#bannerModalTitle').text('Add Home Banner');
        $('#bannerFileLabel').text('Banner Image (Widescreen)');
        $('#bannerFormSubmitBtn').text('Save Banner');
    });

    // Edit Mode
    $(document).on('click', '.btn-edit-banner', function () {
        const $btn = $(this);
        $('#bannerFormId').val($btn.data('id'));
        $('#bannerFormMovieId').val($btn.data('movie-id') || '');
        $('#bannerFormSortOrder').val($btn.data('sort-order') || 1);
        $('#bannerFormFileInput').val('').prop('required', false);
        $('#bannerFormTrailerUrl').val($btn.data('trailer') || '');
        $('#bannerFormStartDate').val($btn.data('start-date') || '');
        $('#bannerFormEndDate').val($btn.data('end-date') || '');
        $('#bannerFormIsActive').prop('checked', $btn.data('is-active') === true || $btn.data('is-active') === 'true');

        const img = $btn.data('image');
        if (img) {
            $('#bannerFormPreview').attr('src', img).show();
        } else {
            $('#bannerFormPreview').attr('src', '').hide();
        }

        $('#bannerModalTitle').text('Edit Home Banner');
        $('#bannerFileLabel').text('Replace Banner Image (Optional)');
        $('#bannerFormSubmitBtn').text('Save Changes');
    });

    // Delete Modal
    $(document).on('click', '.btn-delete-banner', function () {
        const $btn = $(this);
        $('#deleteBannerId').val($btn.data('id'));
        $('#deleteBannerName').text($btn.data('name'));
    });

    // Search & Status Filter
    const $searchInput = $('#bannerSearchInput');
    const $statusFilter = $('#bannerStatusFilter');
    const $btnReset = $('#btnBannerReset');
    const $rows = $('#bannersTable tbody tr.banner-row');
    const $countText = $('#bannerCountText');
    const total = $rows.length;

    function filterBanners() {
        const q = ($searchInput.val() || '').trim().toLowerCase();
        const status = ($statusFilter.val() || '').toLowerCase();
        let visible = 0;

        $rows.each(function () {
            const $row = $(this);
            const rowSearch = ($row.data('search') || '').toString();
            const rowStatus = ($row.data('status') || '').toString();
            const show = (!q || rowSearch.includes(q)) && (!status || rowStatus === status);
            $row.toggle(show);
            if (show) visible++;
        });

        $countText.text(`Showing ${visible} of ${total} banners`);
        $btnReset.toggle(Boolean(q || status));
    }

    $('#btnBannerSearch').on('click', filterBanners);
    $statusFilter.on('change', filterBanners);
    $searchInput.on('input', filterBanners).on('keydown', function (e) {
        if (e.key === 'Enter') {
            e.preventDefault();
            filterBanners();
        }
    });

    $btnReset.on('click', function () {
        $searchInput.val('');
        $statusFilter.val('');
        filterBanners();
    });
});