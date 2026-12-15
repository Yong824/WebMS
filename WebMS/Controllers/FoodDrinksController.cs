using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Fnbs;
using WebMS.Models.Entities.Commerce;
using System.Security.Claims;
using WebMS.Models.Entities;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels;

namespace WebMS.Controllers;

public class FoodDrinksController(DB db, Helper hp) : Controller
{
    [HttpPost]
    public IActionResult UpdateCart(Guid productId, int quantity)
    {
        var cart = hp.GetCart();

        if (quantity >= 1 && quantity <= 10)
        {
            var product = db.FnbProducts.Find(productId);
            if (product != null && product.Stock > 0)
            {
                // Cap requested quantity at available stock
                cart[productId] = Math.Min(quantity, product.Stock);
            }
        }
        else
        {
            cart.Remove(productId);
        }

        hp.SetCart(cart);

        //return Redirect(Request.Headers.Referer.ToString());
        var referer = Request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer) && Url.IsLocalUrl(referer))
        {
            return Redirect(referer);
        }

        return RedirectToAction("Index");
    }

    public IActionResult Index()
    {
        ViewBag.Cart = hp.GetCart();
        var m = db.FnbProducts.AsNoTracking().ToList();
        if (Request.IsAjax()) return PartialView("_Index", m);
        
        return View(m);
    }

    public IActionResult ShoppingCart()
    {
        var cart = hp.GetCart();
        var products = db.FnbProducts
                 .AsNoTracking()
                 .Where(p => cart.Keys.Contains(p.Id))
                 .ToList();
        var m = products.Select(p => new CartItemVM
        {
            Product = p,
            Quantity = cart[p.Id],
            Subtotal = p.Price * cart[p.Id],
        }).ToList();

        // Pass cinemas so the user can choose which cinema to collect their F&B from
        ViewBag.Cinemas = db.Cinemas.AsNoTracking().ToList();

        if (Request.IsAjax()) return PartialView("_ShoppingCart", m);

        return View(m);
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    [HttpPost]
    public IActionResult Checkout(Guid? cinemaId)
    {
        // 1. Check if shopping cart is not empty
        var cart = hp.GetCart();
        if (cart.Count() == 0) return RedirectToAction("ShoppingCart");

        //var order = new Order
        //{
        //    Date = DateTime.Today.ToDateOnly(),
        //    Paid = false,
        //    MemberEmail = User.Identity!.Name!,
        //};
        //db.Orders.Add(order);
        // Resolve logged-in UserId (supports Guid in NameIdentifier or fallback lookup by Email)
        var userId = GetCurrentUserId();
        if (userId == null) return Challenge();

        var cinema = cinemaId.HasValue ? db.Cinemas.Find(cinemaId.Value) : null;

        var transaction = new Transaction
        {
            OrderNumber = $"FNB-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}",
            Status = TransactionStatus.Pending,
            UserId = userId,
            CinemaId = cinema?.Id,
            CinemaNameSnapshot = cinema?.Name ?? "Walk-in / Unspecified",
        };

        decimal subtotal = 0m;

        // 3. Create [OrderLine] (child record)
        foreach (var (productId, quantity) in cart)
        {
            var p = db.FnbProducts.Find(productId);
            if (p == null || p.Stock <= 0) continue;

            var validQty = Math.Min(quantity, p.Stock);
            p.Stock -= validQty; // Deduct stock

            transaction.FnbOrderItems.Add(new FnbOrderItem
            {
                UnitPrice = p.Price,
                Quantity = validQty,
                FnbProductId = productId,
            });

            subtotal += p.Price * validQty;

            //order.OrderLines.Add(new()
            //{
            //    Price = p.Price,
            //    Quantity = quantity,
            //    ProductId = productId,
            //});
        }

        //// 4. Save changes + clear shopping cart
        //db.SaveChanges();
        //hp.SetCart();
        //return RedirectToAction("OrderComplete", new { order.Id });

        if (transaction.FnbOrderItems.Count == 0)
        {
            hp.SetCart();
            return RedirectToAction("ShoppingCart");
        }

        // Calculate totals (adjust tax rate if needed, e.g., 6% SST = 0.06m)
        const decimal taxRate = 0.06m;
        transaction.Subtotal = subtotal;
        transaction.TaxAmount = Math.Round(subtotal * taxRate, 2);
        transaction.TotalAmount = transaction.Subtotal + transaction.TaxAmount;

        db.Transactions.Add(transaction);
        db.SaveChanges();

        hp.SetCart();
        return RedirectToAction("OrderComplete", new { id = transaction.Id });
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult OrderComplete(Guid id)
    {
        var userId = GetCurrentUserId();
        var exists = db.Transactions.Any(t => t.Id == id && t.UserId == userId);
        if (!exists) return RedirectToAction("Order");

        ViewBag.Id = id;
        return View();
    }

    // GET: FoodDrinks/Order
    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult Order()
    {
        //var m = db.Orders.Include(o => o.OrderLines)
        //                 .ThenInclude(ol => ol.Product)
        //                 .Where(o => o.MemberEmail == User.Identity!.Name)
        //                 .OrderByDescending(o => o.Id);

        var userId = GetCurrentUserId();
        var m = db.Transactions
                  .Include(t => t.FnbOrderItems)
                  .ThenInclude(oi => oi.FnbProduct)
                  .Where(t => t.UserId == userId && t.FnbOrderItems.Any())
                  .OrderByDescending(t => t.CreatedAt)
                  .ToList();

        return View(m);
    }

    // GET: FoodDrinks/OrderDetail
    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult OrderDetail(Guid id)
    {
        //var m = db.Orders
        //        .Include(o => o.OrderLines)
        //        .ThenInclude(ol => ol.Product)
        //        .FirstOrDefault(o => o.Id == id &&
        //                        o.MemberEmail == User.Identity!.Name);

        var userId = GetCurrentUserId();
        var m = db.Transactions
          .Include(t => t.FnbOrderItems)
          .ThenInclude(oi => oi.FnbProduct)
          .FirstOrDefault(t => t.Id == id && t.UserId == userId);

        if (m == null) return RedirectToAction("Order");

        return View(m);
    }

    private Guid? GetCurrentUserId()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(idClaim, out var userId))
        {
            return userId;
        }

        // Fallback if User.Identity.Name stores the user's Email
        var email = User.Identity?.Name;
        if (!string.IsNullOrEmpty(email))
        {
            return db.Users
                     .Where(u => u.Email == email)
                     .Select(u => (Guid?)u.Id)
                     .FirstOrDefault();
        }

        return null;
    }
}
