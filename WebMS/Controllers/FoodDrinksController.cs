using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe;
using Stripe.Checkout;
using System.Security.Claims;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.Entities.Fnbs;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels;
//using WebMS.Models.ViewModels.FoodDrinks;

namespace WebMS.Models.ViewModels;

public class FoodDrinksController(DB db, Helper hp, IConfiguration cf) : Controller
{
    private const int PayWindowMinutes = 30;     // how long the customer has to pay

    // ─── Menu ───
    public IActionResult Index()
    {
        ViewBag.Cart = hp.GetCart();
        var m = db.FnbProducts.AsNoTracking()
                  .Where(p => p.IsActive)
                  .OrderBy(p => p.Name)
                  .ToList();

        if (Request.IsAjax()) return PartialView("_Index", m);
        return View(m);
    }

    // ─── Cart ───
    [HttpPost]
    public IActionResult UpdateCart(Guid productId, int quantity)
    {
        var cart = hp.GetCart();
        var product = db.FnbProducts.AsNoTracking().FirstOrDefault(p => p.Id == productId);

        if (quantity < 1)
        {
            cart.Remove(productId);
        }
        else if (product == null || !product.IsActive || product.Stock <= 0)
        {
            cart.Remove(productId);
            TempData["Error"] = "Sorry, that item is no longer available.";
        }
        else
        {
            cart[productId] = Math.Min(quantity, Math.Min(FnbRules.MaxPerItem, product.Stock));
        }

        hp.SetCart(cart);
        return LocalRedirect(Request.GoBack(Url.Action("Index")!));
    }

    public IActionResult ShoppingCart()
    {
        var cart = hp.GetCart();
        var ids = cart.Keys.ToList();

        var products = db.FnbProducts.AsNoTracking()
                         .Where(p => ids.Contains(p.Id))
                         .ToList();

        // remove cart entries whose product no longer exists
        var missing = ids.Except(products.Select(p => p.Id)).ToList();
        if (missing.Count > 0)
        {
            foreach (var id in missing) cart.Remove(id);
            hp.SetCart(cart);
        }

        var m = new CartVM
        {
            Items = products.Select(p => new CartItemVM
            {
                Product = p,
                Quantity = cart[p.Id],
            }).ToList(),
            Cinemas = db.Cinemas.AsNoTracking().OrderBy(c => c.Name).ToList(),
        };

        if (Request.IsAjax()) return PartialView("_ShoppingCart", m);
        return View(m);
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    [ActionName("Checkout")]
    public IActionResult CheckoutRedirect()
    {
        return RedirectToAction("ShoppingCart");
    }

    // ─── Checkout: reserve stock, create a Pending order, go to payment ───
    [Authorize(Roles = nameof(UserRole.Customer))]
    [HttpPost]
    public IActionResult Checkout(Guid cinemaId)
    {

        var cart = hp.GetCart();
        if (cart.Count == 0) return RedirectToAction("ShoppingCart");

        var userId = GetCurrentUserId();
        if (userId == null) return Challenge();

        var user = db.Users.AsNoTracking().FirstOrDefault(u => u.Id == userId);
        if (user == null) return Challenge();
        if (!user.IsActive)
        {
            TempData["Error"] = user.Status == UserStatus.Blocked
                ? "Your account has been blocked. Please contact support."
                : $"Your account is frozen until {user.FrozenUntil:dd MMM yyyy}.";
            return RedirectToAction("ShoppingCart");
        }

        var cinema = db.Cinemas.AsNoTracking().FirstOrDefault(c => c.Id == cinemaId);
        if (cinema == null)
        {
            TempData["Error"] = "Please choose a cinema to collect your order from.";
            return RedirectToAction("ShoppingCart");
        }

        ExpireOrders(userId.Value);

        var ids = cart.Keys.ToList();
        var products = db.FnbProducts.AsNoTracking()
                         .Where(p => ids.Contains(p.Id))
                         .ToDictionary(p => p.Id);

        using var dbTx = db.Database.BeginTransaction();

        var transaction = new Transaction
        {
            OrderNumber = $"FNB-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}",
            Status = TransactionStatus.Pending,
            UserId = userId,
            CinemaId = cinema.Id,
            CinemaNameSnapshot = cinema.Name,
            ExpiresAt = DateTime.UtcNow.AddMinutes(PayWindowMinutes),
        };

        var problems = new List<string>();
        decimal subtotal = 0m;

        foreach (var (productId, requested) in cart)
        {
            var qty = Math.Clamp(requested, 1, FnbRules.MaxPerItem);

            if (!products.TryGetValue(productId, out var p) || !p.IsActive)
            {
                problems.Add("An item in your cart is no longer available.");
                continue;
            }

            // atomic: only succeeds if enough stock is left
            var updated = db.FnbProducts
                .Where(x => x.Id == productId && x.IsActive && x.Stock >= qty)
                .ExecuteUpdate(s => s.SetProperty(x => x.Stock, x => x.Stock - qty));

            if (updated == 0)
            {
                problems.Add($"Not enough stock for {p.Name}.");
                continue;
            }

            transaction.FnbOrderItems.Add(new FnbOrderItem
            {
                FnbProductId = productId,
                ProductNameSnapshot = p.Name,
                UnitPrice = p.Price,
                Quantity = qty,
            });
            subtotal += p.Price * qty;
        }

        if (problems.Count > 0)
        {
            dbTx.Rollback();    // puts back any stock already taken
            TempData["Error"] = string.Join(" ", problems) + " Please review your cart.";
            return RedirectToAction("ShoppingCart");
        }

        transaction.Subtotal = subtotal;
        transaction.TaxAmount = Math.Round(subtotal * FnbRules.TaxRate, 2, MidpointRounding.AwayFromZero);
        transaction.TotalAmount = transaction.Subtotal + transaction.TaxAmount;

        db.Transactions.Add(transaction);
        db.SaveChanges();
        dbTx.Commit();

        hp.SetCart();
        return RedirectToAction("Pay", new { id = transaction.Id });
    }

    // ─── Payment (Stripe) ───
    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult Pay(Guid id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Challenge();
        ExpireOrders(userId.Value);

        var t = db.Transactions.Include(x => x.FnbOrderItems).Include(x => x.Cinema)
                  .FirstOrDefault(x => x.Id == id && x.UserId == userId);
        if (t == null) return RedirectToAction("Order");

        if (t.Status == TransactionStatus.Success) return RedirectToAction("OrderComplete", new { id });
        if (t.Status != TransactionStatus.Pending)
        {
            TempData["Error"] = "This order has expired. Please place it again.";
            return RedirectToAction("ShoppingCart");
        }

        StripeConfiguration.ApiKey = GetStripeKey(t);

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            ClientReferenceId = t.Id.ToString(),
            SuccessUrl = Url.Action("PaymentSuccess", "FoodDrinks", new { id = t.Id }, Request.Scheme)!,
            CancelUrl = Url.Action("PaymentCancel", "FoodDrinks", new { id = t.Id }, Request.Scheme)!,
            ExpiresAt = DateTime.UtcNow.AddMinutes(PayWindowMinutes + 1),   // Stripe needs at least 30 minutes ahead
            LineItems = t.FnbOrderItems.Select(i => new SessionLineItemOptions
            {
                Quantity = i.Quantity,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = "myr",
                    UnitAmountDecimal = i.UnitPrice * 100,
                    ProductData = new SessionLineItemPriceDataProductDataOptions { Name = i.ProductNameSnapshot },
                },
            }).ToList(),
        };

        // tax as its own line, so Stripe charges the same total as the order
        if (t.TaxAmount > 0)
        {
            options.LineItems.Add(new SessionLineItemOptions
            {
                Quantity = 1,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = "myr",
                    UnitAmountDecimal = t.TaxAmount * 100,
                    ProductData = new SessionLineItemPriceDataProductDataOptions { Name = "SST 6%" },
                },
            });
        }

        var session = new SessionService().Create(options);
        t.PaymentReference = session.Id;
        db.SaveChanges();

        return Redirect(session.Url);
    }

    // Stripe sends the customer here after paying. Always ask Stripe, never trust the URL alone.
    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult PaymentSuccess(Guid id)
    {
        var userId = GetCurrentUserId();
        var t = db.Transactions.Include(x => x.Cinema)
                  .FirstOrDefault(x => x.Id == id && x.UserId == userId);
        if (t == null) return RedirectToAction("Order");

        if (t.Status == TransactionStatus.Pending && t.PaymentReference != null)
        {
            StripeConfiguration.ApiKey = GetStripeKey(t);

            var session = new SessionService().Get(t.PaymentReference);
            if (session.PaymentStatus == "paid")
            {
                // only flips if still Pending, so a late expiry and this can't both win
                db.Transactions
                  .Where(x => x.Id == id && x.Status == TransactionStatus.Pending)
                  .ExecuteUpdate(s => s
                      .SetProperty(x => x.Status, TransactionStatus.Success)
                      .SetProperty(x => x.PaidAt, DateTime.UtcNow));
            }
        }

        return RedirectToAction("OrderComplete", new { id });
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult PaymentCancel(Guid id)
    {
        // the order stays Pending until it expires, so the customer can still retry from Pay
        TempData["Error"] = "Payment was cancelled. You can try again before the order expires.";
        return RedirectToAction("OrderDetail", new { id });
    }

    // ─── Orders ───
    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult OrderComplete(Guid id)
    {
        var userId = GetCurrentUserId();
        var m = db.Transactions.AsNoTracking().Include(t => t.FnbOrderItems)
                  .FirstOrDefault(t => t.Id == id && t.UserId == userId);
        if (m == null) return RedirectToAction("Order");

        return View(m);     // the view shows a message matching m.Status
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult Order()
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Challenge();
        ExpireOrders(userId.Value);

        var m = db.Transactions.AsNoTracking()
                  .Include(t => t.FnbOrderItems)
                  .Where(t => t.UserId == userId && t.FnbOrderItems.Any())
                  .OrderByDescending(t => t.CreatedAt)
                  .ToList();

        return View(m);
    }

    [Authorize(Roles = nameof(UserRole.Customer))]
    public IActionResult OrderDetail(Guid id)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Challenge();
        ExpireOrders(userId.Value);

        var m = db.Transactions.AsNoTracking()
                  .Include(t => t.FnbOrderItems)
                  .FirstOrDefault(t => t.Id == id && t.UserId == userId);
        if (m == null) return RedirectToAction("Order");

        return View(m);
    }

    // ─── Helpers ───

    // each cinema can have its own Stripe account, otherwise use the default key
    private string GetStripeKey(Transaction t)
    {
        return cf["Stripe:SecretKey"]!;
    }

    // Aborts this user's overdue Pending F&B orders and returns their stock.
    private void ExpireOrders(Guid userId)
    {
        var now = DateTime.UtcNow;
        var ids = db.Transactions
                    .Where(t => t.UserId == userId && t.Status == TransactionStatus.Pending
                                && t.ExpiresAt < now && t.FnbOrderItems.Any())
                    .Select(t => t.Id)
                    .ToList();

        foreach (var id in ids)
        {
            using var tx = db.Database.BeginTransaction();

            // flip first: if the order was paid or aborted meanwhile, do nothing
            var flipped = db.Transactions
                            .Where(t => t.Id == id && t.Status == TransactionStatus.Pending)
                            .ExecuteUpdate(s => s.SetProperty(t => t.Status, TransactionStatus.Aborted));
            if (flipped == 0) continue;

            var lines = db.FnbOrderItems.Where(i => i.TransactionId == id)
                          .Select(i => new { i.FnbProductId, i.Quantity })
                          .ToList();

            foreach (var l in lines)
            {
                db.FnbProducts.Where(p => p.Id == l.FnbProductId)
                  .ExecuteUpdate(s => s.SetProperty(p => p.Stock, p => p.Stock + l.Quantity));
            }

            tx.Commit();
        }
    }

    //private Guid? GetCurrentUserId()
    //{
    //    var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
    //    return Guid.TryParse(idClaim, out var userId) ? userId : null;
    //}

    private Guid? GetCurrentUserId()
    {
        var id = User.FindFirstValue("UserId") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(id, out var userId) ? userId : null;
    }
}