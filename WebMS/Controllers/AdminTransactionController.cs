using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.Entities.Fnbs;
using WebMS.Models.Entities.Places;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using X.PagedList.Extensions;

namespace WebMS.Controllers;

public class AdminTransactionController(DB db) : Controller
{

    [Authorize(Roles = "Admin")]
    public IActionResult Index(string? search, string? sort, string? dir, TransactionStatus? status, string? range, int page = 1)
    {
        // Search
        ViewBag.Search = search = search?.Trim() ?? "";
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;
        ViewBag.Status = status;
        ViewBag.Range = range;

        var searched = db.Transactions.Include(t => t.User).Include(t => t.Cinema).Where(t => t.OrderNumber.Contains(search));
        if (status.HasValue)
            searched = searched.Where(t => t.Status == status.Value);

        var today = DateTime.Now.Date;
        DateTime? from = range switch
        {
            "today" => today,
            "7d" => today.AddDays(-6),
            "30d" => today.AddDays(-29),
            "month" => new DateTime(today.Year, today.Month, 1),
            _ => null,
        };
        if (from.HasValue)
            searched = searched.Where(t => t.CreatedAt >= from.Value);

        Expression<Func<Transaction, object>> fn = sort switch
        {
            "Id" => t => t.Id,
            "OrderNumber" => t => t.OrderNumber,
            "Customer" => t => t.User == null ? "[none]" : t.User.Name,
            "CinemaName" => t => t.Cinema == null ? "[none]" : t.Cinema.Name,
            "TotalAmount" => t => t.TotalAmount,
            "Status" => t => t.Status,
            "CreatedAt" => t => t.CreatedAt,
            "PaidAt" => t => t.PaidAt == null ? "[none]" : t.PaidAt,
            "TicketCount" => t => t.MovieTickets.Count(),
            "FnbItemCount" => t => t.FnbOrderItems.Count(),
            _ => t => t.CreatedAt,
        };
        var sorted = searched.OrderByDescending(t => t.CreatedAt);

        if (!string.IsNullOrEmpty(sort))
        {
            sorted = dir == "des"
                ? searched.OrderByDescending(fn)
                : searched.OrderBy(fn);
        }

        // Paging
        if (page < 1)
        {
            return RedirectToAction(null, new { search, sort, dir, status, range, page = 1 });
        }

        var m = sorted.Select(t => new TransactionListVM
        {
            Id = t.Id,
            OrderNumber = t.OrderNumber,
            Customer = t.User == null ? "[none]" : t.User.Name,
            CinemaName = t.Cinema == null ? "[none]" : t.Cinema.Name,
            TotalAmount = t.TotalAmount,
            Status = t.Status,
            CreatedAt = t.CreatedAt,
            PaidAt = t.PaidAt,
            TicketCount = t.MovieTickets.Count(),
            FnbItemCount = t.FnbOrderItems.Count(),
        })
        .ToPagedList(page, 10);

        if (page > m.PageCount && m.PageCount > 0)
        {
            return RedirectToAction(null, new { search, sort, dir, status, range, page = m.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_TransTable", m);
        }

        return View(m);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Detail(Guid id)
    {
        var t = db.Transactions
            .Include(t => t.User)
            .Include(t => t.Cinema)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Movie)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.Schedule).ThenInclude(s => s.Hall).ThenInclude(h => h.Cinema)
            .Include(t => t.MovieTickets).ThenInclude(mt => mt.SeatSchedules).ThenInclude(ss => ss.Seat)
            .Include(t => t.FnbOrderItems).ThenInclude(f => f.FnbProduct)
            .FirstOrDefault(t => t.Id == id);

        if (t == null) return NotFound();


        var vm = new TransactionDetailVM
        {
            Id = t.Id,
            OrderNumber = t.OrderNumber,
            PaymentReference = t.PaymentReference,
            CustomerName = t.User?.Name ?? "(deleted user)",
            CustomerEmail = t.User?.Email ?? "",
            CinemaName = t.Cinema?.Name ?? t.CinemaNameSnapshot,
            Subtotal = t.Subtotal,
            TaxAmount = t.TaxAmount,
            TotalAmount = t.TotalAmount,
            Status = t.Status,
            CreatedAt = t.CreatedAt,
            PaidAt = t.PaidAt,
            ExpiresAt = t.ExpiresAt,

            Tickets = t.MovieTickets.Select(mt => new TransactionTicketVM
            {
                Id = mt.Id,
                TicketNumber = mt.TicketNumber,
                MovieTitle = mt.Schedule.Movie.Name,
                CinemaName = mt.Schedule.Hall.Cinema.Name,
                HallName = mt.Schedule.Hall.Name,
                Showtime = mt.Schedule.Showtime,
                Status = mt.Status,
                UsedAt = mt.UsedAt,
                SeatLabels = mt.SeatSchedules
                                 .Select(ss => $"{ss.Seat.Label}")
                                 .ToList(),
            }).ToList(),

            FnbItems = t.FnbOrderItems.Select(f => new TransactionFnbVM
            {
                Id = f.Id,
                Name = f.FnbProduct.Name,
                UnitPrice = f.UnitPrice,
                Quantity = f.Quantity,
            }).ToList(),
        };

        return PartialView("_TransDetail", vm);
    }
}
