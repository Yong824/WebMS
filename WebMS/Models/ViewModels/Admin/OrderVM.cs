using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Enums;

#nullable disable warnings

namespace WebMS.Models.ViewModels.Admin;

public class AdminOrderListVM
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalCount { get; set; }
    public List<AdminOrderRowVM> Orders { get; set; } = [];
}

public class AdminOrderRowVM
{
    public Guid TransactionId { get; set; }
    public string OrderNumber { get; set; }
    public string TicketNumber { get; set; }
    public string CustomerName { get; set; }
    public string CustomerEmail { get; set; }
    public string MovieName { get; set; }
    public string CinemaName { get; set; }
    public string HallName { get; set; }
    public DateTime Showtime { get; set; }
    public List<string> SeatLabels { get; set; } = [];
    public decimal TotalAmount { get; set; }
    public TransactionStatus TransactionStatus { get; set; }
    public MovieTicketStatus TicketStatus { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public string? ScannedBy { get; set; }
}

public class QrScanPageVM
{
    public List<RecentCheckInVM> RecentCheckIns { get; set; } = [];
}

public class RecentCheckInVM
{
    public string TicketNumber { get; set; }
    public string MovieName { get; set; }
    public string HallName { get; set; }
    public string Seats { get; set; }
    public string CustomerName { get; set; }
    public DateTime UsedAt { get; set; }
    public string ScannedBy { get; set; }
}

public class QrScanRequestVM
{
    [DisplayName("Ticket Number")]
    [StringLength(50)]
    public string TicketNumber { get; set; }
}

public class QrScanResultVM
{
    public bool Valid { get; set; }
    public string Code { get; set; }
    public string Message { get; set; }
    public string? TicketNumber { get; set; }
    public string? OrderNumber { get; set; }
    public string? MovieName { get; set; }
    public string? CinemaName { get; set; }
    public string? HallName { get; set; }
    public string? Showtime { get; set; }
    public string? CustomerName { get; set; }
    public List<string> Seats { get; set; } = [];
    public List<string> FnbItems { get; set; } = [];
    public string? UsedAt { get; set; }
    public string? ScannedBy { get; set; }
}
