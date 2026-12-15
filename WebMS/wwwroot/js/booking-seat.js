// Booking Seat Selection & Checkout Interactions

document.addEventListener('DOMContentLoaded', () => {
    initSeatSelection();
    initCheckoutHelpers();
});

function initSeatSelection() {
    const grid = document.getElementById('seatGrid');
    if (!grid) return;

    const MAX_SEATS = 8;
    const TAX_RATE = 0.06;
    const selected = new Map(); // seatId -> { label, price }

    const chipsEl = document.getElementById('selectedSeatChips');
    const inputsEl = document.getElementById('selectedSeatInputs');
    const countEl = document.getElementById('seatCount');
    const subtotalEl = document.getElementById('ticketSubtotal');
    const taxEl = document.getElementById('ticketTax');
    const totalEl = document.getElementById('ticketTotal');
    const submitBtn = document.getElementById('btnProceedCheckout');

    grid.addEventListener('click', (e) => {
        const btn = e.target.closest('.seat-available');
        if (!btn) return;

        const seatId = btn.dataset.seatId;
        const label = btn.dataset.label;
        const price = parseFloat(btn.dataset.price) || 0;

        if (selected.has(seatId)) {
            selected.delete(seatId);
            btn.classList.remove('selected');
        } else {
            if (selected.size >= MAX_SEATS) {
                alert(`You can select up to ${MAX_SEATS} seats per booking.`);
                return;
            }
            selected.set(seatId, { label, price });
            btn.classList.add('selected');
        }

        renderSummary();
    });

    function renderSummary() {
        let subtotal = 0;
        chipsEl.innerHTML = '';
        inputsEl.innerHTML = '';

        if (selected.size === 0) {
            chipsEl.innerHTML = '<span class="text-white-50 small">No seats selected yet.</span>';
        } else {
            selected.forEach((info, id) => {
                subtotal += info.price;

                const chip = document.createElement('span');
                chip.className = 'seat-chip';
                chip.textContent = `${info.label} (RM ${info.price.toFixed(2)})`;
                chipsEl.appendChild(chip);

                const input = document.createElement('input');
                input.type = 'hidden';
                input.name = 'SelectedSeatIds';
                input.value = id;
                inputsEl.appendChild(input);
            });
        }

        const tax = +(subtotal * TAX_RATE).toFixed(2);
        const total = +(subtotal + tax).toFixed(2);

        countEl.textContent = selected.size;
        subtotalEl.textContent = subtotal.toFixed(2);
        taxEl.textContent = tax.toFixed(2);
        totalEl.textContent = total.toFixed(2);
        submitBtn.disabled = selected.size === 0;
    }
}

function initCheckoutHelpers() {
    // Pricing
    const qtyInputs = document.querySelectorAll('.fnb-qty-input');
    const ticketEl = document.getElementById('checkoutTicketSubtotal');
    if (qtyInputs.length > 0 && ticketEl) {
        const baseTicket = parseFloat(ticketEl.dataset.base) || 0;
        const fnbEl = document.getElementById('checkoutFnbSubtotal');
        const taxEl = document.getElementById('checkoutTax');
        const totalEl = document.getElementById('checkoutTotal');

        const recalc = () => {
            let fnbTotal = 0;
            qtyInputs.forEach((inp) => {
                const qty = Math.max(0, parseInt(inp.value, 10) || 0);
                const price = parseFloat(inp.dataset.fnbPrice) || 0;
                fnbTotal += qty * price;
            });
            const subtotal = baseTicket + fnbTotal;
            const tax = +(subtotal * 0.06).toFixed(2);
            const total = +(subtotal + tax).toFixed(2);

            fnbEl.textContent = fnbTotal.toFixed(2);
            taxEl.textContent = tax.toFixed(2);
            totalEl.textContent = total.toFixed(2);
        };

        qtyInputs.forEach((inp) => inp.addEventListener('input', recalc));
    }

    // Countdown
    const timerBox = document.getElementById('holdTimer');
    const countdownEl = document.getElementById('holdCountdown');
    if (timerBox && countdownEl) {
        const expireAt = new Date(timerBox.dataset.expire).getTime();

        const tick = () => {
            const diffSec = Math.max(0, Math.floor((expireAt - Date.now()) / 1000));
            const mins = String(Math.floor(diffSec / 60)).padStart(2, '0');
            const secs = String(diffSec % 60).padStart(2, '0');
            countdownEl.textContent = `${mins}:${secs}`;

            if (diffSec <= 0) {
                clearInterval(interval);
                alert('Your seat hold has expired. Please select your seats again.');
                window.location.href = '/Home/Movies';
            }
        };

        tick();
        const interval = setInterval(tick, 1000);
    }

    // Submit
    const checkoutForm = document.getElementById('checkoutForm');
    const payBtn = document.getElementById('btnPayNow');
    if (checkoutForm && payBtn) {
        checkoutForm.addEventListener('submit', () => {
            payBtn.disabled = true;
            payBtn.innerHTML = '<span class="spinner-border spinner-border-sm me-2" role="status"></span>Redirecting to Stripe...';
        });
    }
}
