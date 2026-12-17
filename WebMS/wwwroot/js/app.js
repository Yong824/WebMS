// Initiate GET request (AJAX-supported)
$(document).on('click', '[data-get]', e => {
    e.preventDefault();
    const url = e.target.dataset.get;
    location = url || location;
});

// Back Button (AJAX-supported)
$(document).on('click', '[data-back]', e => {
    e.preventDefault();
    const url = document.referrer;
    location = url || '/';
});

// Trim input
$('[data-trim]').on('change', e => {
    e.target.value = e.target.value.trim();
});

// Temporary Login Lockout Countdown
document.addEventListener('DOMContentLoaded', () => {
    const alertBox = document.getElementById('loginAlertBox');
    if (!alertBox) return;

    let remaining = parseInt(alertBox.dataset.lockoutSeconds, 10) || 0;
    if (remaining <= 0) return;

    const timer = document.getElementById('lockoutTimer');
    const formatTime = sec => {
        const m = Math.floor(sec / 60).toString().padStart(2, '0');
        const s = (sec % 60).toString().padStart(2, '0');
        return `${m}:${s}`;
    };

    if (timer) timer.textContent = formatTime(remaining);

    const timerId = setInterval(() => {
        remaining--;
        if (remaining <= 0) {
            clearInterval(timerId);
            alertBox.className = 'auth-alert auth-alert-success';
            alertBox.textContent = 'Temporary lock expired. You may sign in now.';
            return;
        }
        if (timer) timer.textContent = formatTime(remaining);
    }, 1000);
});

// ─── Admin Users Management (AdminUM/Index) ───────────────────────────────
if (window.jQuery && document.getElementById('userTableBody')) {
    $(function () {
        let currentPage = 1;
        let currentSortBy = 'createdAt';
        let currentSortDir = 'desc';
        let timer = null;

        const avatarColors = ['#e91e63', '#8b5cf6', '#06b6d4', '#2563eb', '#f59e0b', '#10b981', '#ec4899'];

        function getAvatarColor(name) {
            if (!name) return avatarColors[0];
            let hash = 0;
            for (let i = 0; i < name.length; i++) {
                hash = name.charCodeAt(i) + ((hash << 5) - hash);
            }
            return avatarColors[Math.abs(hash) % avatarColors.length];
        }

        function formatNumber(num) {
            return Number(num || 0).toLocaleString('en-US');
        }

        function formatCurrency(num) {
            return 'RM ' + Number(num || 0).toLocaleString('en-US', {
                minimumFractionDigits: 2,
                maximumFractionDigits: 2
            });
        }

        function notify(msg, type = 'success') {
            if (typeof window.showToast === 'function') {
                window.showToast(msg, type);
            } else {
                alert(msg);
            }
        }

        function loadUsers(page = 1) {
            currentPage = page;
            $('#loader').show();

            $.get('/AdminUM/UserList', {
                name: $('#searchName').val(),
                role: $('#filterRole').val(),
                status: $('#filterStatus').val(),
                sortBy: currentSortBy,
                sortDir: currentSortDir,
                page: currentPage
            }).done(function (res) {
                $('#statTotalUsers').text(formatNumber(res.totalUsers));
                $('#statTotalBookings').text(formatNumber(res.totalBookings));
                $('#statTotalPoints').text(formatNumber(res.totalPoints));
                $('#statTotalRevenue').text(formatCurrency(res.totalRevenue));

                $('#pageSummary').text(`Showing ${res.count} of ${res.totalCount} users`);
                $('#pageIndicator').html(
                    `<i class="fa-solid fa-circle-info"></i> <span>Showing ${res.count} of ${res.totalCount} users (Page ${res.page} of ${res.pageCount})</span>`
                );

                const tbody = $('#userTableBody').empty();

                if (!res.items || res.items.length === 0) {
                    tbody.append('<tr><td colspan="7" class="text-center py-4 text-muted">No users found.</td></tr>');
                } else {
                    res.items.forEach(function (u) {
                        const initial = (u.name || '?').trim().charAt(0).toUpperCase();
                        const bgColor = getAvatarColor(u.name);
                        const isVip = u.role === 'Customer' && u.loyaltyPoints >= 10000;
                        const isBlocked = u.status === 'Blocked';
                        const isFrozen = u.status === 'Frozen';
                        const isLocked = isBlocked || isFrozen;

                        const tr = $('<tr>');

                        tr.append(`<td><span class="um-avatar" style="background-color: ${bgColor};">${initial}</span></td>`);

                        const nameTd = $('<td>');
                        const nameLine = $('<div class="fw-bold">').text(u.name);
                        if (isBlocked) {
                            nameLine.append(' <span class="um-blocked-tag">[Blocked]</span>');
                        } else if (isFrozen) {
                            nameLine.append(' <span class="um-blocked-tag" style="background: rgba(245, 158, 11, 0.15); color: #d97706; border-color: rgba(245, 158, 11, 0.4);">[Frozen]</span>');
                        }
                        nameTd.append(nameLine);
                        if (isVip) {
                            nameTd.append('<div class="um-vip-tag">👑 VIP Customer</div>');
                        }
                        tr.append(nameTd);

                        tr.append($('<td class="text-muted">').text(u.email));

                        const roleHtml = u.role === 'Admin'
                            ? '<span class="um-pill pill-admin">🛡️ Admin</span>'
                            : '<span class="um-pill pill-customer">👤 Customer</span>';
                        tr.append($('<td>').html(roleHtml));

                        const pointsHtml = `<span class="um-pill pill-points">🪙 ${formatNumber(u.loyaltyPoints)} pts</span>`;
                        tr.append($('<td>').html(pointsHtml));

                        const bookingTd = $('<td>');
                        bookingTd.append(`<span class="um-pill pill-bookings">🎟️ ${formatNumber(u.bookingCount)}</span>`);
                        if (u.bookingCount > 0 || u.totalSpent > 0) {
                            bookingTd.append(`<div class="um-spent">Spent: ${formatCurrency(u.totalSpent)}</div>`);
                        }
                        tr.append(bookingTd);

                        const actionTd = $('<td class="text-end text-nowrap">');
                        const viewBtn = $(`<button type="button" class="um-action-btn btn-view-user" title="View Details" data-id="${u.id}">
                                            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                                                <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"></path>
                                                <circle cx="12" cy="12" r="3"></circle>
                                            </svg>
                                        </button>`);
                        actionTd.append(viewBtn);

                        if (u.role === 'Customer') {
                            const toggleBtn = $(`<button type="button" class="um-action-btn ${isLocked ? 'btn-unban' : 'btn-ban'} btn-toggle-block"
                                                title="${isFrozen ? 'Unfreeze / Unblock Customer' : (isBlocked ? 'Unblock Customer' : 'Block Customer')}"
                                                data-id="${u.id}"
                                                data-action="${isLocked ? 'unblock' : 'block'}"
                                                data-name="${u.name}">
                                                ${isLocked
                                    ? '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="20 6 9 17 4 12"></polyline></svg>'
                                    : '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"></circle><line x1="4.93" y1="4.93" x2="19.07" y2="19.07"></line></svg>'
                                }
                                            </button>`);
                            actionTd.append(toggleBtn);
                        }

                        tr.append(actionTd);
                        tbody.append(tr);
                    });
                }

                renderPagination(res.page, res.pageCount, res.totalCount);
            }).always(function () {
                $('#loader').hide();
            });
        }

        function renderPagination(page, pageCount, totalCount) {
            const wrap = $('#paginationWrap').empty();
            if (!totalCount || totalCount <= 0) return;

            const ul = $('<ul class="pagination mb-0">');

            const addBtn = (label, targetPage, disabled, active) => {
                const li = $('<li>').addClass('page-item');
                if (disabled) li.addClass('disabled');
                if (active) li.addClass('active');

                if (disabled || active) {
                    li.append($('<span>').addClass('page-link').text(label));
                } else {
                    li.append(
                        $('<a href="#">')
                            .addClass('page-link')
                            .text(label)
                            .on('click', function (e) {
                                e.preventDefault();
                                loadUsers(targetPage);
                            })
                    );
                }
                ul.append(li);
            };

            addBtn('First', 1, page <= 1, false);
            addBtn('Previous', page - 1, page <= 1, false);

            for (let i = 1; i <= pageCount; i++) {
                addBtn(i.toString(), i, false, i === page);
            }

            addBtn('Next', page + 1, page >= pageCount, false);
            addBtn('Last', pageCount, page >= pageCount, false);

            wrap.append(ul);
        }

        $('.um-table th.sortable').on('click', function () {
            const sortField = $(this).data('sort');
            if (currentSortBy === sortField) {
                currentSortDir = currentSortDir === 'asc' ? 'desc' : 'asc';
            } else {
                currentSortBy = sortField;
                currentSortDir = 'asc';
            }

            $('.um-table th.sortable .sort-indicator').text('⇅');
            $(this).find('.sort-indicator').text(currentSortDir === 'asc' ? '▲' : '▼');
            loadUsers(1);
        });

        $('#filterForm').on('submit', function (e) {
            e.preventDefault();
            loadUsers(1);
        });

        $('#searchName').on('input', function () {
            clearTimeout(timer);
            timer = setTimeout(() => loadUsers(1), 400);
        });

        $('.filter-select').on('change', function () {
            loadUsers(1);
        });

        $(document).on('click', '.btn-view-user', function () {
            const id = $(this).data('id');
            const modalEl = document.getElementById('userDetailModal');
            const body = $('#userDetailBody').html('<div class="text-center py-4 text-muted">Loading details...</div>');
            new bootstrap.Modal(modalEl).show();

            $.get('/AdminUM/UserDetails', { id: id })
                .done(function (res) {
                    if (!res.success) return;

                    let bookingsHtml = '<p class="text-muted small mb-0">No paid bookings yet.</p>';
                    if (res.recentBookings && res.recentBookings.length > 0) {
                        bookingsHtml = '<div class="table-responsive"><table class="table table-sm mb-0"><thead><tr><th>Order #</th><th>Cinema</th><th>Tickets</th><th>Amount</th><th>Date</th></tr></thead><tbody>';
                        res.recentBookings.forEach(b => {
                            bookingsHtml += `<tr>
                                                <td class="fw-semibold">${b.orderNumber}</td>
                                                <td>${b.cinema}</td>
                                                <td>${b.ticketCount}</td>
                                                <td>${formatCurrency(b.totalAmount)}</td>
                                                <td class="small text-muted">${b.date}</td>
                                            </tr>`;
                        });
                        bookingsHtml += '</tbody></table></div>';
                    }

                    body.html(`
                        <div class="row g-3 mb-3">
                            <div class="col-md-6">
                                <div class="small text-muted">Full Name</div>
                                <div class="fw-bold">${res.name}</div>
                            </div>
                            <div class="col-md-6">
                                <div class="small text-muted">Email</div>
                                <div class="fw-bold">${res.email}</div>
                            </div>
                            <div class="col-md-4">
                                <div class="small text-muted">Phone Number</div>
                                <div>${res.phoneNumber}</div>
                            </div>
                            <div class="col-md-4">
                                <div class="small text-muted">Birthday</div>
                                <div>${res.birthday}</div>
                            </div>
                            <div class="col-md-4">
                                <div class="small text-muted">Role / Status</div>
                                <div>${res.role} &bull; <strong>${res.status}</strong></div>
                            </div>
                            <div class="col-md-4">
                                <div class="small text-muted">Loyalty Points</div>
                                <div class="fw-bold text-warning">${formatNumber(res.loyaltyPoints)} pts</div>
                            </div>
                            <div class="col-md-4">
                                <div class="small text-muted">Total Bookings</div>
                                <div class="fw-bold">${formatNumber(res.bookingCount)}</div>
                            </div>
                            <div class="col-md-4">
                                <div class="small text-muted">Total Spent</div>
                                <div class="fw-bold text-success">${formatCurrency(res.totalSpent)}</div>
                            </div>
                            <div class="col-md-6">
                                <div class="small text-muted">Joined At</div>
                                <div class="small">${res.createdAt}</div>
                            </div>
                            <div class="col-md-6">
                                <div class="small text-muted">Last Login</div>
                                <div class="small">${res.lastLoginAt}</div>
                            </div>
                        </div>
                        <hr />
                        <h6 class="fw-bold mb-2">Recent Paid Bookings</h6>
                        ${bookingsHtml}
                    `);
                })
                .fail(function () {
                    body.html('<div class="text-danger text-center py-3">Failed to load user details.</div>');
                });
        });

        $('#createAdminForm').on('submit', function (e) {
            e.preventDefault();
            const form = $(this);
            form.find('.field-error').text('');

            $.ajax({
                url: form.attr('action'),
                type: 'POST',
                data: form.serialize(),
                success: function (res) {
                    if (res.success) {
                        bootstrap.Modal.getInstance(document.getElementById('createAdminModal')).hide();
                        form[0].reset();
                        notify(res.message, 'success');
                        loadUsers(1);
                    }
                },
                error: function (xhr) {
                    if (xhr.status === 400 && xhr.responseJSON && xhr.responseJSON.errors) {
                        const errors = xhr.responseJSON.errors;
                        for (const key in errors) {
                            form.find(`[data-error-for="${key}"]`).text(errors[key][0]);
                        }
                    } else {
                        notify('Failed to create admin account.', 'error');
                    }
                }
            });
        });

        $(document).on('click', '.btn-toggle-block', function () {
            const btn = $(this);
            const id = btn.data('id');
            const actionText = btn.data('action');
            const userName = btn.data('name');

            if (!confirm(`Are you sure you want to ${actionText} "${userName}"?`)) {
                return;
            }

            $.post('/AdminUM/ToggleBlock', { id: id })
                .done(function (res) {
                    if (res.success) {
                        notify(res.message, 'success');
                        loadUsers(currentPage);
                    }
                })
                .fail(function (xhr) {
                    const msg = xhr.responseJSON?.message || 'Action failed.';
                    notify(msg, 'error');
                });
        });

        loadUsers(1);
    });
}