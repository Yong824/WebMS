using Stripe.Checkout;

namespace WebMS.Services;

public record PaymentLineItem(string Name, string? Description, decimal UnitPrice, int Quantity = 1);

public class PaymentService(IConfiguration config)
{
    public string MerchantName => config["Stripe:MerchantName"] ?? "BELLO Cinemas";

    public async Task<string> CreateStripeCheckoutSessionAsync(
        Guid transactionId,
        string orderNumber,
        string? customerEmail,
        IEnumerable<PaymentLineItem> items,
        string successUrl,
        string cancelUrl)
    {
        var lineItems = items
            .Where(i => i.UnitPrice > 0 && i.Quantity > 0)
            .Select(i => new SessionLineItemOptions
            {
                Quantity = i.Quantity,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = "myr",
                    UnitAmount = (long)Math.Round(i.UnitPrice * 100m, MidpointRounding.AwayFromZero),
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                    {
                        Name = i.Name,
                        Description = string.IsNullOrWhiteSpace(i.Description) ? null : i.Description
                    }
                }
            })
            .ToList();

        var options = new SessionCreateOptions
        {
            Mode = "payment",
            AllowedPaymentMethodTypes = ["card"],
            WalletOptions = new SessionWalletOptionsOptions
            {
                Link = new SessionWalletOptionsLinkOptions { Display = "never" }
            },
            ClientReferenceId = transactionId.ToString(),
            CustomerEmail = string.IsNullOrWhiteSpace(customerEmail) ? null : customerEmail,
            LineItems = lineItems,
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            Metadata = new Dictionary<string, string>
            {
                ["transactionId"] = transactionId.ToString(),
                ["orderNumber"] = orderNumber,
                ["merchant"] = MerchantName
            }
        };

        var service = new SessionService();
        var session = await service.CreateAsync(options);
        return session.Url;
    }

    public async Task<(bool IsPaid, string? Error)> VerifyStripeSessionAsync(string sessionId, Guid expectedTransactionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return (false, "Missing Stripe checkout session ID.");

        var service = new SessionService();
        var session = await service.GetAsync(sessionId);

        if (session == null)
            return (false, "Stripe checkout session not found.");

        if (!string.Equals(session.ClientReferenceId, expectedTransactionId.ToString(), StringComparison.OrdinalIgnoreCase))
            return (false, "Payment session does not match this order.");

        if (!string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase))
            return (false, $"Payment is not completed (status: {session.PaymentStatus}).");

        return (true, null);
    }
}
