// Admin Webcam QR Ticket Check-In Scanner

document.addEventListener('DOMContentLoaded', () => {
    const readerEl = document.getElementById('qrReader');
    if (!readerEl) return;

    const btnStart = document.getElementById('btnStartCamera');
    const btnStop = document.getElementById('btnStopCamera');
    const cameraSelect = document.getElementById('cameraSelect');
    const fileInput = document.getElementById('qrFileInput');
    const manualInput = document.getElementById('manualTicketInput');
    const btnManual = document.getElementById('btnManualVerify');

    const resultCard = document.getElementById('scanResultCard');
    const placeholder = document.getElementById('scanResultPlaceholder');
    const content = document.getElementById('scanResultContent');
    const resBadge = document.getElementById('resBadge');
    const resTicketNo = document.getElementById('resTicketNo');
    const resMessage = document.getElementById('resMessage');
    const resDetails = document.getElementById('resDetails');
    const resMovie = document.getElementById('resMovie');
    const resHall = document.getElementById('resHall');
    const resShowtime = document.getElementById('resShowtime');
    const resSeats = document.getElementById('resSeats');
    const resCustomer = document.getElementById('resCustomer');
    const resFnbRow = document.getElementById('resFnbRow');
    const resFnb = document.getElementById('resFnb');
    const resMetaRow = document.getElementById('resMetaRow');
    const recentBody = document.getElementById('recentCheckInsBody');

    const token = document.querySelector('#qrAntiforgeryForm input[name="__RequestVerificationToken"]')?.value || '';

    let qrScanner = null;
    let isScanning = false;
    let isVerifying = false;
    let lastCode = '';
    let lastScanAt = 0;

    // ─── Audio Beep via Web Audio API (no external audio file needed) ────────
    function playBeep(isSuccess) {
        try {
            const ctx = new (window.AudioContext || window.webkitAudioContext)();
            const osc = ctx.createOscillator();
            const gain = ctx.createGain();
            osc.type = isSuccess ? 'sine' : 'sawtooth';
            osc.frequency.value = isSuccess ? 880 : 240;
            gain.gain.value = 0.12;
            osc.connect(gain);
            gain.connect(ctx.destination);
            osc.start();
            osc.stop(ctx.currentTime + (isSuccess ? 0.14 : 0.25));
        } catch {
            // Ignore audio errors if browser blocks autoplay
        }
    }

    // ─── Verify Ticket Against Server ────────────────────────────────────────
    async function verifyCode(code) {
        const trimmed = (code || '').trim();
        if (!trimmed || isVerifying) return;

        // 3-second cooldown for identical QR code to prevent webcam spam
        const now = Date.now();
        if (trimmed === lastCode && (now - lastScanAt) < 3000) return;

        lastCode = trimmed;
        lastScanAt = now;
        isVerifying = true;

        try {
            const resp = await fetch('/AdminOrder/VerifyTicket', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': token
                },
                body: JSON.stringify({ ticketNumber: trimmed })
            });

            if (!resp.ok) {
                throw new Error(`HTTP ${resp.status}`);
            }

            const data = await resp.json();
            renderResult(data);
            playBeep(data.valid);

            if (data.valid) {
                prependRecentCheckIn(data);
            }
        } catch (err) {
            renderResult({
                valid: false,
                code: 'Error',
                ticketNumber: trimmed,
                message: 'Failed to contact verification server. Please try again.'
            });
            playBeep(false);
        } finally {
            isVerifying = false;
        }
    }

    function renderResult(data) {
        placeholder.classList.add('d-none');
        content.classList.remove('d-none');

        if (data.valid) {
            resultCard.style.borderColor = '#198754';
            resBadge.className = 'badge fs-6 bg-success';
            resBadge.textContent = 'APPROVED';
            resMessage.className = 'fw-bold mb-3 text-success';
        } else if (data.code === 'AlreadyUsed') {
            resultCard.style.borderColor = '#ffc107';
            resBadge.className = 'badge fs-6 bg-warning text-dark';
            resBadge.textContent = 'ALREADY USED';
            resMessage.className = 'fw-bold mb-3 text-warning';
        } else {
            resultCard.style.borderColor = '#dc3545';
            resBadge.className = 'badge fs-6 bg-danger';
            resBadge.textContent = 'REJECTED';
            resMessage.className = 'fw-bold mb-3 text-danger';
        }

        resTicketNo.textContent = data.ticketNumber || '';
        resMessage.textContent = data.message || '';

        if (data.movieName) {
            resDetails.classList.remove('d-none');
            resMovie.textContent = data.movieName;
            resHall.textContent = `${data.cinemaName || ''} • ${data.hallName || ''}`;
            resShowtime.textContent = data.showtime || '-';
            resSeats.textContent = (data.seats && data.seats.length > 0) ? data.seats.join(', ') : '-';
            resCustomer.textContent = data.customerName || 'Guest';

            if (data.fnbItems && data.fnbItems.length > 0) {
                resFnbRow.classList.remove('d-none');
                resFnb.textContent = data.fnbItems.join(', ');
            } else {
                resFnbRow.classList.add('d-none');
            }

            resMetaRow.textContent = data.usedAt
                ? `Checked in at ${data.usedAt} by ${data.scannedBy || 'Admin'}`
                : '';
        } else {
            resDetails.classList.add('d-none');
        }
    }

    function prependRecentCheckIn(data) {
        const emptyRow = document.getElementById('noCheckInsRow');
        if (emptyRow) emptyRow.remove();

        const tr = document.createElement('tr');
        tr.innerHTML = `
            <td>
                <div class="fw-semibold small">${escapeHtml(data.ticketNumber)}</div>
                <div class="text-muted" style="font-size: 11px;">${escapeHtml(data.customerName || 'Guest')}</div>
            </td>
            <td>
                <div class="small">${escapeHtml(data.movieName)} (${escapeHtml(data.hallName)})</div>
                <div class="text-muted" style="font-size: 11px;">Seats: ${escapeHtml((data.seats || []).join(', '))}</div>
            </td>
            <td class="small text-success fw-semibold">Just now</td>
        `;
        recentBody.prepend(tr);
    }

    function escapeHtml(str) {
        return String(str || '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    // ─── Camera Controls ─────────────────────────────────────────────────────
    async function startCamera(selectedId) {
        if (typeof Html5Qrcode === 'undefined') {
            alert('QR scanner library failed to load. You can still use manual entry.');
            return;
        }

        if (!qrScanner) {
            qrScanner = new Html5Qrcode('qrReader');
        }

        try {
            const devices = await Html5Qrcode.getCameras();
            if (!devices || devices.length === 0) {
                alert('No webcam detected. Use QR image upload or manual ticket entry instead.');
                return;
            }

            cameraSelect.innerHTML = '';
            devices.forEach((d, idx) => {
                const opt = document.createElement('option');
                opt.value = d.id;
                opt.textContent = d.label || `Camera ${idx + 1}`;
                cameraSelect.appendChild(opt);
            });
            cameraSelect.disabled = false;

            const camId = selectedId || devices[0].id;
            cameraSelect.value = camId;

            await qrScanner.start(
                camId,
                { fps: 10, qrbox: { width: 220, height: 220 } },
                (decodedText) => verifyCode(decodedText),
                () => { /* ignore per-frame decode misses */ }
            );

            isScanning = true;
            btnStart.disabled = true;
            btnStop.disabled = false;
        } catch (err) {
            alert('Could not access camera. Check browser permissions or use image upload / manual entry.');
        }
    }

    async function stopCamera() {
        if (qrScanner && isScanning) {
            await qrScanner.stop();
            isScanning = false;
        }
        btnStart.disabled = false;
        btnStop.disabled = true;
    }

    btnStart.addEventListener('click', () => startCamera(cameraSelect.value || null));
    btnStop.addEventListener('click', () => stopCamera());

    cameraSelect.addEventListener('change', async () => {
        if (isScanning) {
            await stopCamera();
            await startCamera(cameraSelect.value);
        }
    });

    // ─── Fallback 1: Scan from Image File ────────────────────────────────────
    fileInput.addEventListener('change', async (e) => {
        const file = e.target.files?.[0];
        if (!file) return;

        try {
            if (isScanning) await stopCamera();
            if (!qrScanner) qrScanner = new Html5Qrcode('qrReader');

            const decodedText = await qrScanner.scanFile(file, true);
            lastCode = ''; // allow immediate re-check for manual file upload
            await verifyCode(decodedText);
        } catch {
            renderResult({
                valid: false,
                code: 'DecodeError',
                message: 'Could not detect a valid QR code in that image.'
            });
            playBeep(false);
        } finally {
            fileInput.value = '';
        }
    });

    // ─── Fallback 2: Manual Ticket Number Entry ──────────────────────────────
    const triggerManual = () => {
        const val = manualInput.value.trim();
        if (!val) return;
        lastCode = ''; // allow explicit manual re-verification
        verifyCode(val);
        manualInput.select();
    };

    btnManual.addEventListener('click', triggerManual);
    manualInput.addEventListener('keydown', (e) => {
        if (e.key === 'Enter') {
            e.preventDefault();
            triggerManual();
        }
    });
});
