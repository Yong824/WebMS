using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;

namespace WebMS.Controllers;

[Authorize(Roles = "Admin")]
public class AdminOrderController(DB db) : Controller
{
    private const int PageSize = 10;

    // ─── Order & Ticket List (AJAX Supported) ────────────────────────────────

    public async Task<IActionResult> Index(string? search = null, string? status = null, int page = 1)
    {
        if (page < 1) page = 1;

        var query = db.Transactions
            .Include(t => t.User)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Movie)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.SeatSchedules).ThenInclude(ss => ss.Seat)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Staff)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLower();
            query = query.Where(t =>
                t.OrderNumber.ToLower().Contains(kw) ||
                (t.User != null && (t.User.Name.ToLower().Contains(kw) || t.User.Email.ToLower().Contains(kw))) ||
                t.MovieTickets.Any(mt =>
                    mt.TicketNumber.ToLower().Contains(kw) ||
                    mt.Title.ToLower().Contains(kw)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (string.Equals(status, "Used", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(t => t.MovieTickets.Any(mt => mt.Status == MovieTicketStatus.Used));
            }
            else if (Enum.TryParse<TransactionStatus>(status, true, out var txStatus))
            {
                query = query.Where(t => t.Status == txStatus);
            }
        }

        int totalCount = await query.CountAsync();
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        if (page > totalPages) page = totalPages;

        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        var vm = new AdminOrderListVM
        {
            Search = search,
            Status = status,
            Page = page,
            TotalPages = totalPages,
            TotalCount = totalCount,
            Orders = items.Select(t =>
            {
                var ticket = t.MovieTickets.FirstOrDefault();
                return new AdminOrderRowVM
                {
                    TransactionId = t.Id,
                    OrderNumber = t.OrderNumber,
                    TicketNumber = ticket?.TicketNumber ?? "-",
                    CustomerName = t.User?.Name ?? "Deleted User",
                    CustomerEmail = t.User?.Email ?? "-",
                    MovieName = ticket?.Schedule?.Movie?.Name ?? ticket?.Title ?? "-",
                    CinemaName = ticket?.Schedule?.Hall?.Cinema?.Name ?? t.CinemaNameSnapshot,
                    HallName = ticket?.Schedule?.Hall?.Name ?? "-",
                    Showtime = ticket?.Schedule?.Showtime ?? t.CreatedAt,
                    SeatLabels = ticket?.SeatSchedules
                        .OrderBy(s => s.Seat.RowNum)
                        .ThenBy(s => s.Seat.ColNum)
                        .Select(s => s.Seat.Label)
                        .ToList() ?? [],
                    TotalAmount = t.TotalAmount,
                    TransactionStatus = t.Status,
                    TicketStatus = ticket?.Status ?? MovieTicketStatus.Valid,
                    CreatedAt = t.CreatedAt,
                    UsedAt = ticket?.UsedAt,
                    ScannedBy = ticket?.Staff?.Name
                };
            }).ToList()
        };

        if (Request.IsAjax())
            return PartialView("_OrderTable", vm);

        return View(vm);
    }

    // ─── Webcam QR Ticket Scanner Page ───────────────────────────────────────

    public async Task<IActionResult> Scan()
    {
        var recent = await db.MovieTickets
            .Where(mt => mt.Status == MovieTicketStatus.Used && mt.UsedAt != null)
            .Include(mt => mt.Schedule).ThenInclude(s => s.Movie)
            .Include(mt => mt.Schedule).ThenInclude(s => s.Hall)
            .Include(mt => mt.SeatSchedules).ThenInclude(ss => ss.Seat)
            .Include(mt => mt.Transaction).ThenInclude(t => t.User)
            .Include(mt => mt.Staff)
            .OrderByDescending(mt => mt.UsedAt)
            .Take(10)
            .ToListAsync();

        var vm = new QrScanPageVM
        {
            RecentCheckIns = recent.Select(mt => new RecentCheckInVM
            {
                TicketNumber = mt.TicketNumber,
                MovieName = mt.Schedule?.Movie?.Name ?? mt.Title,
                HallName = mt.Schedule?.Hall?.Name ?? "-",
                Seats = string.Join(", ", mt.SeatSchedules
                    .OrderBy(s => s.Seat.RowNum)
                    .ThenBy(s => s.Seat.ColNum)
                    .Select(s => s.Seat.Label)),
                CustomerName = mt.Transaction?.User?.Name ?? "Guest",
                UsedAt = mt.UsedAt!.Value,
                ScannedBy = mt.Staff?.Name ?? "Admin"
            }).ToList()
        };

        return View(vm);
    }

    // ─── AJAX QR Ticket Verification & Check-In ──────────────────────────────

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyTicket([FromBody] QrScanRequestVM vm)
    {
        var rawCode = (vm?.TicketNumber ?? "").Trim();
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return Json(new QrScanResultVM
            {
                Valid = false,
                Code = "Empty",
                Message = "Please scan a QR code or enter a ticket number."
            });
        }

        var ticket = await db.MovieTickets
            .Include(mt => mt.Transaction).ThenInclude(t => t.User)
            .Include(mt => mt.Transaction).ThenInclude(t => t.FnbOrderItems).ThenInclude(f => f.FnbProduct)
            .Include(mt => mt.Schedule).ThenInclude(s => s.Movie)
            .Include(mt => mt.Schedule).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(mt => mt.SeatSchedules).ThenInclude(ss => ss.Seat)
            .Include(mt => mt.Staff)
            .FirstOrDefaultAsync(mt => mt.TicketNumber.ToLower() == rawCode.ToLower());

        if (ticket == null)
        {
            return Json(new QrScanResultVM
            {
                Valid = false,
                Code = "NotFound",
                TicketNumber = rawCode,
                Message = $"Ticket '{rawCode}' was not found in the system."
            });
        }

        var seatLabels = ticket.SeatSchedules
            .OrderBy(s => s.Seat.RowNum)
            .ThenBy(s => s.Seat.ColNum)
            .Select(s => s.Seat.Label)
            .ToList();

        var fnbList = ticket.Transaction.FnbOrderItems
            .Select(f => $"{f.Quantity} × {f.FnbProduct.Name}")
            .ToList();

        var baseResult = new QrScanResultVM
        {
            TicketNumber = ticket.TicketNumber,
            OrderNumber = ticket.Transaction.OrderNumber,
            MovieName = ticket.Schedule.Movie.Name,
            CinemaName = ticket.Schedule.Hall.Cinema.Name,
            HallName = ticket.Schedule.Hall.Name,
            Showtime = ticket.Schedule.Showtime.ToString("ddd, dd MMM yyyy HH:mm"),
            CustomerName = ticket.Transaction.User?.Name ?? "Guest",
            Seats = seatLabels,
            FnbItems = fnbList
        };

        if (ticket.Transaction.Status != TransactionStatus.Success)
        {
            baseResult.Valid = false;
            baseResult.Code = "Unpaid";
            baseResult.Message = $"Payment is not completed (Status: {ticket.Transaction.Status}).";
            return Json(baseResult);
        }

        if (ticket.Status is MovieTicketStatus.Revoked or MovieTicketStatus.Refunded)
        {
            baseResult.Valid = false;
            baseResult.Code = "Cancelled";
            baseResult.Message = $"This ticket is {ticket.Status} and cannot be used for entry.";
            return Json(baseResult);
        }

        if (ticket.Status == MovieTicketStatus.Used)
        {
            baseResult.Valid = false;
            baseResult.Code = "AlreadyUsed";
            baseResult.UsedAt = ticket.UsedAt?.ToString("dd MMM yyyy, HH:mm:ss");
            baseResult.ScannedBy = ticket.Staff?.Name ?? "Admin";
            baseResult.Message = $"Ticket was ALREADY checked in on {baseResult.UsedAt} by {baseResult.ScannedBy}.";
            return Json(baseResult);
        }

        if (ticket.Schedule.EndTime < DateTime.Now)
        {
            baseResult.Valid = false;
            baseResult.Code = "Expired";
            baseResult.Message = "This showtime has already ended.";
            return Json(baseResult);
        }

        // Valid ticket -> Mark Used & mark SeatSchedules Attended
        var staffIdStr = User.FindFirstValue("UserId");
        Guid? staffId = Guid.TryParse(staffIdStr, out var parsedStaff) ? parsedStaff : null;
        var staffName = User.FindFirstValue("UserName") ?? User.Identity?.Name ?? "Admin";
        var now = DateTime.Now;

        ticket.Status = MovieTicketStatus.Used;
        ticket.UsedAt = now;
        ticket.StaffId = staffId;

        foreach (var ss in ticket.SeatSchedules)
        {
            ss.Status = SeatScheduleStatus.Attended;
            ss.AttendedAt = now;
        }

        await db.SaveChangesAsync();

        baseResult.Valid = true;
        baseResult.Code = "CheckedIn";
        baseResult.UsedAt = now.ToString("dd MMM yyyy, HH:mm:ss");
        baseResult.ScannedBy = staffName;
        baseResult.Message = "Check-In Approved! Welcome to BELLO Cinemas.";

        return Json(baseResult);
    }
}
