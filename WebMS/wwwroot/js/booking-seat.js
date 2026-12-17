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

    // Submit Loading State
    const checkoutForm = document.getElementById('checkoutForm');
    const payBtn = document.getElementById('btnPayNow');
    if (checkoutForm && payBtn) {
        checkoutForm.addEventListener('submit', () => {
            payBtn.disabled = true;
            payBtn.innerHTML = '<span class="spinner-border spinner-border-sm me-2" role="status"></span>Redirecting to Stripe...';
        });
    }

    // F&B & Auto-Voucher Pricing Recalculation
    const ticketEl = document.getElementById('checkoutTicketSubtotal');
    if (!ticketEl) return;

    const qtyInputs = document.querySelectorAll('.fnb-qty-input');
    const voucherInput = document.getElementById('voucherCodeInput');
    const fnbEl = document.getElementById('checkoutFnbSubtotal');
    const discountRow = document.getElementById('checkoutDiscountRow');
    const discountEl = document.getElementById('checkoutDiscount');
    const taxEl = document.getElementById('checkoutTax');
    const totalEl = document.getElementById('checkoutTotal');
    const feedbackEl = document.getElementById('voucherFeedback');
    const applyBtn = document.getElementById('btnApplyVoucher');

    let currentDiscount = 0;
    let debounceTimer = null;

    function getSubtotals() {
        const ticketBase = parseFloat(ticketEl.dataset.base || '0') || 0;
        let fnbTotal = 0;
        qtyInputs.forEach(inp => {
            const qty = Math.max(0, parseInt(inp.value, 10) || 0);
            const price = parseFloat(inp.dataset.fnbPrice || '0') || 0;
            fnbTotal += qty * price;
        });
        return { ticketBase, fnbTotal, subtotal: ticketBase + fnbTotal };
    }

    function renderSummary() {
        const { fnbTotal, subtotal } = getSubtotals();
        const appliedDiscount = Math.min(currentDiscount, subtotal);
        const discountedSubtotal = Math.max(0, subtotal - appliedDiscount);
        const tax = Math.round(discountedSubtotal * 0.06 * 100) / 100;
        const total = Math.round((discountedSubtotal + tax) * 100) / 100;

        if (fnbEl) fnbEl.textContent = fnbTotal.toFixed(2);

        if (appliedDiscount > 0) {
            discountRow?.classList.remove('d-none');
            if (discountEl) discountEl.textContent = appliedDiscount.toFixed(2);
        } else {
            discountRow?.classList.add('d-none');
            if (discountEl) discountEl.textContent = '0.00';
        }

        if (taxEl) taxEl.textContent = tax.toFixed(2);
        if (totalEl) totalEl.textContent = total.toFixed(2);
    }

    async function checkAndApplyVoucher() {
        if (!voucherInput) return;

        const code = voucherInput.value.trim().toUpperCase();
        voucherInput.value = code;

        if (!code) {
            currentDiscount = 0;
            if (feedbackEl) feedbackEl.innerHTML = '';
            renderSummary();
            return;
        }

        const { subtotal } = getSubtotals();
        try {
            const res = await fetch(`/Booking/ValidateVoucher?code=${encodeURIComponent(code)}&subtotal=${subtotal.toFixed(2)}`);
            const data = await res.json();

            if (data.valid) {
                currentDiscount = parseFloat(data.discount) || 0;
                if (feedbackEl) {
                    feedbackEl.innerHTML = `<span class="text-success"><i class="fa-solid fa-circle-check me-1"></i>${data.message}</span>`;
                }
            } else {
                currentDiscount = 0;
                if (feedbackEl) {
                    feedbackEl.innerHTML = `<span class="text-danger"><i class="fa-solid fa-circle-exclamation me-1"></i>${data.message}</span>`;
                }
            }
        } catch {
            currentDiscount = 0;
            if (feedbackEl) {
                feedbackEl.innerHTML = `<span class="text-danger">Unable to validate voucher right now.</span>`;
            }
        }

        renderSummary();
    }

    if (voucherInput) {
        voucherInput.addEventListener('input', () => {
            clearTimeout(debounceTimer);
            debounceTimer = setTimeout(checkAndApplyVoucher, 400);
        });

        if (voucherInput.value.trim()) {
            checkAndApplyVoucher();
        }
    }

    applyBtn?.addEventListener('click', checkAndApplyVoucher);

    qtyInputs.forEach(inp => {
        inp.addEventListener('input', () => {
            if (voucherInput && voucherInput.value.trim()) {
                checkAndApplyVoucher();
            } else {
                renderSummary();
            }
        });
    });
}








