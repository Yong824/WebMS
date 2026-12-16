using WebMS.Models.Entities.Fnbs;

#nullable disable warnings

//namespace WebMS.Models.ViewModels.FoodDrinks;
namespace WebMS.Models.ViewModels;

public class CartItemVM
{
    public FnbProduct Product { get; set; }
    public int Quantity { get; set; }

    public decimal Subtotal => Product.Price * Quantity;

    public bool IsAvailable => Product.IsActive && Product.Stock > 0;
    public bool ExceedsStock => Quantity > Product.Stock;

    public string? Warning =>
        !IsAvailable ? "No longer available" :
        ExceedsStock ? $"Only {Product.Stock} left" : null;
}