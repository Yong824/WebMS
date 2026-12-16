// ─── Food & Drinks: +/- quantity buttons (menu and cart pages) ───
$(document).on('click', '.plus, .minus', e => {
    const btn = $(e.currentTarget);
    const form = btn.closest('form');
    const input = form.find('[name=quantity]');

    const max = parseInt(input.data('max')) || 10;
    const current = parseInt(input.val()) || 0;
    const increasing = btn.hasClass('plus');
    const next = increasing ? current + 1 : current - 1;

    if (next < 0 || (increasing && next > max)) return;

    input.val(next);
    form.find('button').prop('disabled', true);     // block double clicks
    form.submit();
});

// After every AJAX update, refresh the cart count in the nav bar
$(document).ajaxComplete(() => {
    const n = $('#cart-source').data('count');
    if (n !== undefined) $('#nav-cart-count').text(n);
});