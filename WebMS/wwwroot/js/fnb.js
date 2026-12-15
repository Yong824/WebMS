$(function () {
    const $pills = $('#fnbCategoryPills .bello-pill-btn');
    const $search = $('#fnbLiveSearch');
    const $sections = $('.bello-fnb-section');
    const $noMatch = $('#fnbNoMatch');

    if (!$search.length) return;

    let activeCategory = 'all';

    function updateArrows($section) {
        const $prev = $section.find('.bello-fnb-arrow.prev');
        const $next = $section.find('.bello-fnb-arrow.next');
        const track = $section.find('.bello-fnb-track')[0];

        if (!$section.hasClass('is-carousel') || !track) {
            $prev.hide();
            $next.hide();
            return;
        }

        const maxScroll = track.scrollWidth - track.clientWidth;
        if (maxScroll <= 2) {
            $prev.hide();
            $next.hide();
            return;
        }

        $prev.show().prop('disabled', track.scrollLeft <= 2);
        $next.show().prop('disabled', track.scrollLeft >= maxScroll - 2);
    }

    function applyFilters() {
        const keyword = $search.val().trim().toLowerCase();
        const isAllMode = activeCategory === 'all';
        let totalVisible = 0;

        $sections.each(function () {
            const $sec = $(this);
            const matchedCat = isAllMode || $sec.data('section-category') === activeCategory;

            if (!matchedCat) {
                $sec.hide();
                return;
            }

            $sec.toggleClass('is-carousel', isAllMode);

            let secVisible = 0;
            $sec.find('.bello-fnb-col').each(function () {
                const $col = $(this);
                const text = ($col.data('item-search') || '').toString();
                const matched = !keyword || text.includes(keyword);
                $col.toggle(matched);
                if (matched) {
                    secVisible++;
                    totalVisible++;
                }
            });

            $sec.toggle(secVisible > 0);

            if (secVisible > 0) {
                const track = $sec.find('.bello-fnb-track')[0];
                if (track) track.scrollLeft = 0;
                updateArrows($sec);
            }
        });

        $noMatch.toggle(totalVisible === 0);
    }

    $pills.on('click', function () {
        $pills.removeClass('active');
        $(this).addClass('active');
        activeCategory = $(this).data('category');
        applyFilters();
    });

    $search.on('input', applyFilters);

    $(document).on('click', '.bello-fnb-arrow', function () {
        const $btn = $(this);
        const $sec = $btn.closest('.bello-fnb-section');
        const track = $sec.find('.bello-fnb-track')[0];
        if (!track) return;

        const dir = $btn.hasClass('next') ? 1 : -1;
        const step = track.clientWidth;
        track.scrollBy({ left: dir * step, behavior: 'smooth' });
    });

    $('.bello-fnb-track').on('scroll', function () {
        updateArrows($(this).closest('.bello-fnb-section'));
    });

    $(window).on('resize', function () {
        $sections.filter(':visible').each(function () {
            updateArrows($(this));
        });
    });

    applyFilters();
});