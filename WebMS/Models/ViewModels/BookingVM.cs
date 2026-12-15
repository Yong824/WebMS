using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Enums;

#nullable disable warnings

namespace WebMS.Models.ViewModels;

// ─── Seat Selection ──────────────────────────────────────────────────────────

public class SelectSeatVM
{
    public Guid ScheduleId { get; set; }
    public string MovieName { get; set; }
    public string MoviePosterUrl { get; set; }
    public string CinemaName { get; set; }
    public string HallName { get; set; }
    public DateTime Showtime { get; set; }
    public MovieFormat Format { get; set; }
    public int TotalRow { get; set; }
    public int TotalColumn { get; set; }
    public List<SeatSectionLegendVM> Sections { get; set; } = [];
    public List<SeatCellVM> Cells { get; set; } = [];
}

public class SeatSectionLegendVM
{
    public string Name { get; set; }
    public string Color { get; set; }
    public decimal PriceModifier { get; set; }
}

public class SeatCellVM
{
    public Guid? SeatId { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
    public string Label { get; set; }
    public SeatType Type { get; set; }
    public SeatCategory? Category { get; set; }
    public string SectionColor { get; set; }
    public string SectionName { get; set; }
    public decimal Price { get; set; }
    public bool IsBroken { get; set; }
    public SeatScheduleStatus Status { get; set; } = SeatScheduleStatus.Available;

    public bool IsSelectable =>
        Type == SeatType.Seat && !IsBroken && Status == SeatScheduleStatus.Available;
}

public class LockSeatsFormVM
{
    public Guid ScheduleId { get; set; }

    [MinLength(1, ErrorMessage = "Please select at least 1 seat.")]
    [MaxLength(8, ErrorMessage = "You can book at most 8 seats per transaction.")]
    public List<Guid> SelectedSeatIds { get; set; } = [];
}

// ─── Checkout & Payment ──────────────────────────────────────────────────────

public class CheckoutVM
{
    public Guid TransactionId { get; set; }
    public string OrderNumber { get; set; }
    public DateTime HoldExpireAt { get; set; }
    public string MovieName { get; set; }
    public string CinemaName { get; set; }
    public string HallName { get; set; }
    public DateTime Showtime { get; set; }
    public List<string> SeatLabels { get; set; } = [];
    public decimal TicketSubtotal { get; set; }
    public List<FnbAddonItemVM> FnbMenu { get; set; } = [];
}

public class FnbAddonItemVM
{
    public Guid ProductId { get; set; }
    public string Name { get; set; }
    public string Category { get; set; }
    public string ImageUrl { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
}

public class ConfirmPaymentFormVM
{
    public Guid TransactionId { get; set; }

    [DisplayName("Voucher Code")]
    [StringLength(20)]
    public string? VoucherCode { get; set; }

    public Dictionary<Guid, int> FnbQuantities { get; set; } = [];
}

// ─── My Bookings & E-Ticket ──────────────────────────────────────────────────

public class BookingHistoryVM
{
    public string? StatusFilter { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public List<BookingSummaryItemVM> Bookings { get; set; } = [];
}

public class BookingSummaryItemVM
{
    public Guid TransactionId { get; set; }
    public string OrderNumber { get; set; }
    public string MovieName { get; set; }
    public string CinemaName { get; set; }
    public string HallName { get; set; }
    public DateTime Showtime { get; set; }
    public List<string> SeatLabels { get; set; } = [];
    public decimal TotalAmount { get; set; }
    public TransactionStatus Status { get; set; }
    public MovieTicketStatus TicketStatus { get; set; }
    public bool CanCancel { get; set; }
}

public class TicketDetailVM
{
    public Guid TransactionId { get; set; }
    public string OrderNumber { get; set; }
    public string TicketNumber { get; set; }
    public string QrCodeData { get; set; }
    public MovieTicketStatus TicketStatus { get; set; }
    public string MovieName { get; set; }
    public string CinemaName { get; set; }
    public string HallName { get; set; }
    public DateTime Showtime { get; set; }
    public MovieFormat Format { get; set; }
    public List<string> SeatLabels { get; set; } = [];
    public List<TicketFnbItemVM> FnbItems { get; set; } = [];
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class TicketFnbItemVM
{
    public string Name { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
