using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.Entities.Fnbs;
using WebMS.Models.Entities.Schedules;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels;
using WebMS.Services;

namespace WebMS.Controllers;

public class BookingController(DB db, PricingService pricing) : Controller
{
    private const int SeatHoldMinutes = 10;
    private const decimal TaxRate = 0.06m;

    // ─── My Bookings (Customer Booking History) ──────────────────────────────

    [Authorize]
    public async Task<IActionResult> Index(string? status = null, string? search = null, int page = 1)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return RedirectToAction("Login", "Account");

        var query = db.Transactions
            .Where(t => t.UserId == userId.Value)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Movie)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.SeatSchedules).ThenInclude(ss => ss.Seat)
            .AsQueryable();

        if (Enum.TryParse<TransactionStatus>(status, true, out var parsedStatus))
            query = query.Where(t => t.Status == parsedStatus);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLower();
            query = query.Where(t =>
                t.OrderNumber.ToLower().Contains(kw) ||
                t.MovieTickets.Any(mt => mt.Title.ToLower().Contains(kw)));
        }

        var list = await query.OrderByDescending(t => t.CreatedAt).ToListAsync();
        var now = DateTime.Now;

        var vm = new BookingHistoryVM
        {
            StatusFilter = status,
            Search = search,
            Page = page,
            Bookings = list.Select(t =>
            {
                var ticket = t.MovieTickets.FirstOrDefault();
                var showtime = ticket?.Schedule?.Showtime ?? t.CreatedAt;

                return new BookingSummaryItemVM
                {
                    TransactionId = t.Id,
                    OrderNumber = t.OrderNumber,
                    MovieName = ticket?.Schedule?.Movie?.Name ?? ticket?.Title ?? "Booking",
                    CinemaName = ticket?.Schedule?.Hall?.Cinema?.Name ?? t.CinemaNameSnapshot,
                    HallName = ticket?.Schedule?.Hall?.Name ?? "-",
                    Showtime = showtime,
                    SeatLabels = ticket?.SeatSchedules
                        .OrderBy(s => s.Seat.RowNum)
                        .ThenBy(s => s.Seat.ColNum)
                        .Select(s => s.Seat.Label)
                        .ToList() ?? [],
                    TotalAmount = t.TotalAmount,
                    Status = t.Status,
                    TicketStatus = ticket?.Status ?? MovieTicketStatus.Valid,
                    CanCancel = t.Status == TransactionStatus.Success
                                && ticket?.Status == MovieTicketStatus.Valid
                                && showtime > now.AddHours(2)
                };
            }).ToList()
        };

        if (Request.IsAjax())
            return PartialView("_BookingList", vm);

        return View(vm);
    }

    // ─── Step 1: Interactive Seat Selection ──────────────────────────────────

    public async Task<IActionResult> SelectSeat(Guid scheduleId)
    {
        if (scheduleId == Guid.Empty)
            return RedirectToAction("Movies", "Home");

        var schedule = await db.Schedules
            .Include(s => s.Movie).ThenInclude(m => m.Images)
            .Include(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(s => s.Hall).ThenInclude(h => h.SeatLayout).ThenInclude(l => l!.Sections)
            .Include(s => s.Hall).ThenInclude(h => h.SeatLayout).ThenInclude(l => l!.Seats.Where(seat => seat.IsActive))
            .Include(s => s.SeatSchedules)
            .FirstOrDefaultAsync(s => s.Id == scheduleId);

        if (schedule?.Hall?.SeatLayout == null)
        {
            TempData["Error"] = "Showtime or hall seat layout not found.";
            return RedirectToAction("Movies", "Home");
        }

        if (schedule.Showtime <= DateTime.Now)
        {
            TempData["Error"] = "This showtime has already started.";
            return RedirectToAction("MovieDetails", "Home", new { id = schedule.MovieId });
        }

        var layout = schedule.Hall.SeatLayout;
        var now = DateTime.Now;
        var ssMap = schedule.SeatSchedules.ToDictionary(ss => ss.SeatId);
        var sectionMap = layout.Sections.ToDictionary(sec => sec.Id);

        var poster = schedule.Movie.Images
            .OrderByDescending(i => i.IsMain)
            .ThenBy(i => i.SortOrder)
            .FirstOrDefault()?.FilePath ?? "";

        var vm = new SelectSeatVM
        {
            ScheduleId = schedule.Id,
            MovieName = schedule.Movie.Name,
            MoviePosterUrl = poster,
            CinemaName = schedule.Hall.Cinema.Name,
            HallName = schedule.Hall.Name,
            Showtime = schedule.Showtime,
            Format = schedule.Format,
            TotalRow = layout.TotalRow,
            TotalColumn = layout.TotalColumn,
            Sections = layout.Sections
                .OrderBy(s => s.DisplayOrder)
                .Select(s => new SeatSectionLegendVM
                {
                    Name = s.Name.ToString(),
                    Color = s.Color,
                    PriceModifier = s.PriceModifier
                }).ToList(),
            Cells = layout.Seats.Select(seat =>
            {
                seat.Section = seat.SectionId.HasValue && sectionMap.TryGetValue(seat.SectionId.Value, out var sec)
                    ? sec
                    : null;

                var status = SeatScheduleStatus.Available;
                if (ssMap.TryGetValue(seat.Id, out var ss))
                {
                    status = (ss.Status == SeatScheduleStatus.Locked && ss.HoldExpireAt <= now)
                        ? SeatScheduleStatus.Available
                        : ss.Status;
                }

                return new SeatCellVM
                {
                    SeatId = seat.Id,
                    Row = seat.RowNum,
                    Col = seat.ColNum,
                    Label = seat.Label,
                    Type = seat.Type,
                    Category = seat.Category,
                    SectionColor = seat.Section?.Color ?? "#4e7bb8",
                    SectionName = seat.Section?.Name.ToString() ?? "Standard",
                    Price = seat.Type == SeatType.Seat
                        ? pricing.CalculateTicketPrice(seat, schedule, schedule.Movie)
                        : 0m,
                    IsBroken = seat.IsBroken,
                    Status = status
                };
            }).ToList()
        };

        return View(vm);
    }

    // ─── Step 2: Lock Selected Seats & Create Pending Transaction ────────────

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LockSeats(LockSeatsFormVM vm)
    {
        var userId = GetCurrentUserId();
        if (userId == null)
        {
            return RedirectToAction("Login", "Account", new
            {
                returnUrl = Url.Action(nameof(SelectSeat), new { scheduleId = vm.ScheduleId })
            });
        }

        var seatIds = vm.SelectedSeatIds.Distinct().ToList();
        if (!ModelState.IsValid || seatIds.Count is < 1 or > 8)
        {
            TempData["Error"] = "Please select between 1 and 8 seats.";
            return RedirectToAction(nameof(SelectSeat), new { scheduleId = vm.ScheduleId });
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var schedule = await db.Schedules
                .Include(s => s.Movie)
                .Include(s => s.Hall).ThenInclude(h => h.Cinema)
                .FirstOrDefaultAsync(s => s.Id == vm.ScheduleId);

            if (schedule == null || schedule.Showtime <= DateTime.Now || schedule.Hall.SeatLayoutId == null)
            {
                TempData["Error"] = "Showtime is no longer available.";
                return RedirectToAction("Movies", "Home");
            }

            var seats = await db.Seats
                .Include(s => s.Section)
                .Where(s => seatIds.Contains(s.Id)
                    && s.LayoutId == schedule.Hall.SeatLayoutId
                    && s.IsActive && !s.IsBroken && s.Type == SeatType.Seat)
                .ToListAsync();

            if (seats.Count != seatIds.Count)
            {
                TempData["Error"] = "One or more selected seats are invalid.";
                return RedirectToAction(nameof(SelectSeat), new { scheduleId = vm.ScheduleId });
            }

            var now = DateTime.Now;
            var existing = await db.SeatSchedules
                .Where(ss => ss.ScheduleId == schedule.Id && seatIds.Contains(ss.SeatId))
                .ToListAsync();

            bool hasConflict = existing.Any(ss =>
                ss.Status is SeatScheduleStatus.Sold or SeatScheduleStatus.Attended or SeatScheduleStatus.Absent ||
                (ss.Status == SeatScheduleStatus.Locked && ss.HoldExpireAt > now));

            if (hasConflict)
            {
                TempData["Error"] = "One or more selected seats were just taken. Please pick different seats.";
                return RedirectToAction(nameof(SelectSeat), new { scheduleId = vm.ScheduleId });
            }

            decimal subtotal = seats.Sum(seat => pricing.CalculateTicketPrice(seat, schedule, schedule.Movie));
            decimal tax = Math.Round(subtotal * TaxRate, 2);
            var expireAt = now.AddMinutes(SeatHoldMinutes);

            var transaction = new Transaction
            {
                OrderNumber = $"ORD-{now:yyMMdd}-{Random.Shared.Next(10000, 99999)}",
                Subtotal = subtotal,
                TaxAmount = tax,
                TotalAmount = subtotal + tax,
                CreatedAt = now,
                Status = TransactionStatus.Pending,
                UserId = userId.Value,
                CinemaId = schedule.Hall.CinemaId,
                CinemaNameSnapshot = schedule.Hall.Cinema.Name
            };
            db.Transactions.Add(transaction);

            var orderedLabels = seats
                .OrderBy(s => s.RowNum)
                .ThenBy(s => s.ColNum)
                .Select(s => s.Label);

            var ticketNumber = $"TKT-{now:yyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
            var ticket = new MovieTicket
            {
                Title = schedule.Movie.Name,
                Description = $"{schedule.Hall.Cinema.Name} | {schedule.Hall.Name} | {string.Join(", ", orderedLabels)}",
                TicketNumber = ticketNumber,
                QrCodeData = ticketNumber,
                Status = MovieTicketStatus.Valid,
                IssuedAt = now,
                TransactionId = transaction.Id,
                ScheduleId = schedule.Id
            };
            db.MovieTickets.Add(ticket);

            var existingMap = existing.ToDictionary(ss => ss.SeatId);
            foreach (var seat in seats)
            {
                if (existingMap.TryGetValue(seat.Id, out var ss))
                {
                    ss.Status = SeatScheduleStatus.Locked;
                    ss.HoldExpireAt = expireAt;
                    ss.MovieTicketId = ticket.Id;
                }
                else
                {
                    db.SeatSchedules.Add(new SeatSchedule
                    {
                        ScheduleId = schedule.Id,
                        SeatId = seat.Id,
                        Status = SeatScheduleStatus.Locked,
                        HoldExpireAt = expireAt,
                        MovieTicketId = ticket.Id
                    });
                }
            }

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return RedirectToAction(nameof(Checkout), new { transactionId = transaction.Id });
        }
        catch
        {
            await tx.RollbackAsync();
            TempData["Error"] = "Could not lock seats. Please try again.";
            return RedirectToAction(nameof(SelectSeat), new { scheduleId = vm.ScheduleId });
        }
    }

    // ─── Step 3: Checkout (F&B Add-ons + Voucher + Payment) ──────────────────

    [Authorize]
    public async Task<IActionResult> Checkout(Guid transactionId)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return RedirectToAction("Login", "Account");

        var transaction = await db.Transactions
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Movie)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.SeatSchedules).ThenInclude(ss => ss.Seat)
            .FirstOrDefaultAsync(t => t.Id == transactionId
                && t.UserId == userId.Value
                && t.Status == TransactionStatus.Pending);

        var ticket = transaction?.MovieTickets.FirstOrDefault();
        var holdExpireAt = ticket?.SeatSchedules.Min(ss => ss.HoldExpireAt);

        if (transaction == null || ticket == null || holdExpireAt == null || holdExpireAt <= DateTime.Now)
        {
            if (transaction != null)
            {
                transaction.Status = TransactionStatus.Aborted;
                foreach (var ss in ticket?.SeatSchedules ?? [])
                {
                    ss.Status = SeatScheduleStatus.Available;
                    ss.HoldExpireAt = null;
                    ss.MovieTicketId = null;
                }
                await db.SaveChangesAsync();
            }

            TempData["Error"] = "Your booking session has expired. Please select your seats again.";
            return RedirectToAction("Movies", "Home");
        }

        var fnbMenu = await db.FnbProducts
            .Where(p => p.Stock > 0)
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .Select(p => new FnbAddonItemVM
            {
                ProductId = p.Id,
                Name = p.Name,
                Category = p.Category ?? "Snacks",
                ImageUrl = p.ImagePath ?? "",
                Price = p.Price,
                Stock = p.Stock
            }).ToListAsync();

        var vm = new CheckoutVM
        {
            TransactionId = transaction.Id,
            OrderNumber = transaction.OrderNumber,
            HoldExpireAt = holdExpireAt.Value,
            MovieName = ticket.Schedule.Movie.Name,
            CinemaName = ticket.Schedule.Hall.Cinema.Name,
            HallName = ticket.Schedule.Hall.Name,
            Showtime = ticket.Schedule.Showtime,
            SeatLabels = ticket.SeatSchedules
                .OrderBy(ss => ss.Seat.RowNum)
                .ThenBy(ss => ss.Seat.ColNum)
                .Select(ss => ss.Seat.Label)
                .ToList(),
            TicketSubtotal = transaction.Subtotal,
            FnbMenu = fnbMenu
        };

        return View(vm);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPayment(ConfirmPaymentFormVM vm)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return RedirectToAction("Login", "Account");

        if (!ModelState.IsValid)
            return RedirectToAction(nameof(Checkout), new { transactionId = vm.TransactionId });

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var transaction = await db.Transactions
                .Include(t => t.MovieTickets).ThenInclude(mt => mt.SeatSchedules)
                .FirstOrDefaultAsync(t => t.Id == vm.TransactionId
                    && t.UserId == userId.Value
                    && t.Status == TransactionStatus.Pending);

            var ticket = transaction?.MovieTickets.FirstOrDefault();
            if (transaction == null || ticket == null || ticket.SeatSchedules.Any(ss => ss.HoldExpireAt <= DateTime.Now))
            {
                TempData["Error"] = "Seat hold expired before payment completed.";
                return RedirectToAction("Movies", "Home");
            }

            // 1. Validate & add F&B items, deduct stock
            decimal fnbSubtotal = 0m;
            var requestedFnb = vm.FnbQuantities.Where(kv => kv.Value > 0).ToList();
            if (requestedFnb.Count > 0)
            {
                var prodIds = requestedFnb.Select(kv => kv.Key).ToList();
                var products = await db.FnbProducts
                    .Where(p => prodIds.Contains(p.Id))
                    .ToDictionaryAsync(p => p.Id);

                foreach (var (prodId, qty) in requestedFnb)
                {
                    if (!products.TryGetValue(prodId, out var prod) || prod.Stock < qty)
                    {
                        await tx.RollbackAsync();
                        TempData["Error"] = $"Insufficient stock for {(products.TryGetValue(prodId, out var p) ? p.Name : "selected item")}.";
                        return RedirectToAction(nameof(Checkout), new { transactionId = vm.TransactionId });
                    }

                    prod.Stock -= qty;
                    fnbSubtotal += prod.Price * qty;
                    db.FnbOrderItems.Add(new FnbOrderItem
                    {
                        TransactionId = transaction.Id,
                        FnbProductId = prod.Id,
                        UnitPrice = prod.Price,
                        Quantity = qty
                    });
                }
            }

            // 2. Recalculate totals server-side
            transaction.Subtotal += fnbSubtotal;
            transaction.TaxAmount = Math.Round(transaction.Subtotal * TaxRate, 2);
            transaction.TotalAmount = transaction.Subtotal + transaction.TaxAmount;
            transaction.Status = TransactionStatus.Success;
            transaction.PaidAt = DateTime.Now;

            // 3. Mark seats Sold
            foreach (var ss in ticket.SeatSchedules)
            {
                ss.Status = SeatScheduleStatus.Sold;
                ss.HoldExpireAt = null;
            }

            // 4. Award loyalty points
            var user = await db.Users.FindAsync(userId.Value);
            if (user != null)
            {
                user.LoyaltyPoints += (int)Math.Floor(transaction.TotalAmount);
                user.UpdatedAt = DateTime.Now;
            }

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Success"] = "Payment confirmed! Here is your E-Ticket.";
            return RedirectToAction(nameof(Ticket), new { id = transaction.Id });
        }
        catch
        {
            await tx.RollbackAsync();
            TempData["Error"] = "Payment failed. Please try again.";
            return RedirectToAction(nameof(Checkout), new { transactionId = vm.TransactionId });
        }
    }

    // ─── Step 4: E-Ticket & Cancellation ─────────────────────────────────────

    [Authorize]
    public async Task<IActionResult> Ticket(Guid id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return RedirectToAction("Login", "Account");

        var t = await db.Transactions
            .Include(x => x.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Movie)
            .Include(x => x.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(x => x.MovieTickets).ThenInclude(mt => mt.SeatSchedules).ThenInclude(ss => ss.Seat)
            .Include(x => x.FnbOrderItems).ThenInclude(f => f.FnbProduct)
            .FirstOrDefaultAsync(x => x.Id == id && (x.UserId == userId.Value || User.IsInRole("Admin")));

        var ticket = t?.MovieTickets.FirstOrDefault();
        if (t == null || ticket == null)
            return RedirectToAction(nameof(Index));

        var vm = new TicketDetailVM
        {
            TransactionId = t.Id,
            OrderNumber = t.OrderNumber,
            TicketNumber = ticket.TicketNumber,
            QrCodeData = ticket.QrCodeData ?? ticket.TicketNumber,
            TicketStatus = ticket.Status,
            MovieName = ticket.Schedule.Movie.Name,
            CinemaName = ticket.Schedule.Hall.Cinema.Name,
            HallName = ticket.Schedule.Hall.Name,
            Showtime = ticket.Schedule.Showtime,
            Format = ticket.Schedule.Format,
            SeatLabels = ticket.SeatSchedules
                .OrderBy(s => s.Seat.RowNum)
                .ThenBy(s => s.Seat.ColNum)
                .Select(s => s.Seat.Label)
                .ToList(),
            FnbItems = t.FnbOrderItems.Select(f => new TicketFnbItemVM
            {
                Name = f.FnbProduct.Name,
                Quantity = f.Quantity,
                UnitPrice = f.UnitPrice
            }).ToList(),
            Subtotal = t.Subtotal,
            TaxAmount = t.TaxAmount,
            TotalAmount = t.TotalAmount,
            PaidAt = t.PaidAt
        };

        return View(vm);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelBooking(Guid id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return RedirectToAction("Login", "Account");

        var t = await db.Transactions
            .Include(x => x.MovieTickets).ThenInclude(mt => mt.Schedule)
            .Include(x => x.MovieTickets).ThenInclude(mt => mt.SeatSchedules)
            .FirstOrDefaultAsync(x => x.Id == id
                && x.UserId == userId.Value
                && x.Status == TransactionStatus.Success);

        var ticket = t?.MovieTickets.FirstOrDefault();
        if (t == null || ticket == null || ticket.Status != MovieTicketStatus.Valid || ticket.Schedule.Showtime <= DateTime.Now.AddHours(2))
        {
            TempData["Error"] = "This booking can no longer be cancelled (must be at least 2 hours before showtime).";
            return RedirectToAction(nameof(Index));
        }

        t.Status = TransactionStatus.Aborted;
        ticket.Status = MovieTicketStatus.Refunded;
        foreach (var ss in ticket.SeatSchedules)
        {
            ss.Status = SeatScheduleStatus.Available;
            ss.HoldExpireAt = null;
            ss.MovieTicketId = null;
        }

        await db.SaveChangesAsync();
        TempData["Success"] = $"Booking {t.OrderNumber} has been cancelled and your seats were released.";
        return RedirectToAction(nameof(Index));
    }

    // ─── Helper ──────────────────────────────────────────────────────────────

    private Guid? GetCurrentUserId()
    {
        var raw = User.FindFirstValue("UserId");
        return Guid.TryParse(raw, out var id) ? id : null;
    }
}
