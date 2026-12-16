using WebMS.Models.Entities.Places;

#nullable disable warnings

//namespace WebMS.Models.ViewModels.FoodDrinks;
namespace WebMS.Models.ViewModels;

public class CartVM
{
    public List<CartItemVM> Items { get; set; } = [];
    public List<Cinema> Cinemas { get; set; } = [];

    public decimal Subtotal => Items.Where(i => i.IsAvailable).Sum(i => i.Subtotal);
    public decimal Tax => Math.Round(Subtotal * FnbRules.TaxRate, 2, MidpointRounding.AwayFromZero);
    public decimal Total => Subtotal + Tax;

    public bool CanCheckout => Items.Count > 0 && Items.All(i => i.IsAvailable && !i.ExceedsStock);
}
