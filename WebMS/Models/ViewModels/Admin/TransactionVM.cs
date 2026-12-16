using WebMS.Models.Enums;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class TransactionListVM
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; }
    public string Customer { get; set; }            // "Name · email" or "(deleted)"
    public string CinemaName { get; set; }
    public decimal TotalAmount { get; set; }
    public TransactionStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public int TicketCount { get; set; }
    public int FnbItemCount { get; set; }
}

public class TransactionDetailVM
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; }
    public string? PaymentReference { get; set; }

    public string CustomerName { get; set; }
    public string CustomerEmail { get; set; }
    public string CinemaName { get; set; }

    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }

    public TransactionStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? ExpiresAt { get; set; }

    public List<TransactionTicketVM> Tickets { get; set; } = [];
    public List<TransactionFnbVM> FnbItems { get; set; } = [];
}

public class TransactionTicketVM
{
    public Guid Id { get; set; }
    public string TicketNumber { get; set; }
    public string MovieTitle { get; set; }
    public string CinemaName { get; set; }
    public string HallName { get; set; }
    public DateTime Showtime { get; set; }
    public MovieTicketStatus Status { get; set; }
    public DateTime? UsedAt { get; set; }
    public List<string> SeatLabels { get; set; } = [];
}

public class TransactionFnbVM
{
    public Guid Id { get; set; }
    public string Name { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}