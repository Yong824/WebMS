using WebMS.Models.Entities.Fnbs;

namespace WebMS.Models.ViewModels;

public class CartItemVM
{
    public FnbProduct Product { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal Subtotal { get; set; }
}