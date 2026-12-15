using Microsoft.AspNetCore.Identity;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace WebMS;

public class Helper(IWebHostEnvironment en, IHttpContextAccessor ct, IConfiguration config)
{

    // ------------------------------------------------------------------------
    // General Validation Helper
    // ------------------------------------------------------------------------
    public string GetMail(string email)
    {
        email = email.Trim();

        if (string.IsNullOrWhiteSpace(email) || email.Length > 255)
            return "";

        try
        {
            var address = new MailAddress(email);
            if (address.Address.Equals(email, StringComparison.OrdinalIgnoreCase))
                return email;
            else
                return "";
        }
        catch (FormatException)
        {
            return "";
        }
    }

    public string GetPhone(string phone)
    {
        phone = phone.Replace(" ", "");
        if (!string.IsNullOrWhiteSpace(phone) && Regex.IsMatch(phone, @"03-\d{8}|01\d-\d{7,8}"))
            return phone;
        else
            return "";
    }

    // ------------------------------------------------------------------------
    // Photo Upload
    // ------------------------------------------------------------------------

    public string ValidatePhoto(IFormFile f)
    {
        var reType = new Regex(@"^image\/(jpeg|png)$", RegexOptions.IgnoreCase);
        var reName = new Regex(@"^.+\.(jpeg|jpg|png)$", RegexOptions.IgnoreCase);

        if (!reType.IsMatch(f.ContentType) || !reName.IsMatch(f.FileName))
        {
            return "Only JPG and PNG photo is allowed.";
        }
        else if (f.Length > 3 * 1024 * 1024)        // doesn't affect performance, compiler will see hardcoded data with formula then will first calculate and put to the running files, every time run it won't re-calculate.
        {
            return "Photo size cannot more than 3MB.";
        }

        return "";
    }

    public string SavePhoto(IFormFile f, string folder, int? targetW = 800, int? targetH = 600, bool skipResize = false)
    {
        var file = Guid.NewGuid().ToString("n") + ".jpg";   // consistent file format = jpg; "n" to remove symbol, keep character and numbers
        var path = Path.Combine(en.WebRootPath, folder, file);

        using var stream = f.OpenReadStream();
        using var img = Image.Load(stream);     // 'using' keyword used to auto close the file after done the action on that file


        if (!skipResize && targetW.HasValue && targetH.HasValue)
        {
            var options = new ResizeOptions
            {
                Size = new(targetW.Value, targetH.Value),
                Mode = ResizeMode.Crop,     // Crop image
            };
            img.Mutate(x => x.Resize(options));
        }

        img.Save(path);
        return file;    // return file name for database to store in
    }

    public void DeletePhoto(string file, string folder)
    {
        file = Path.GetFileName(file);
        var path = Path.Combine(en.WebRootPath, folder, file);
        File.Delete(path);
    }

    // ------------------------------------------------------------------------
    // Email Sender
    // ------------------------------------------------------------------------

    public async Task SendEmailAsync(string toEmail, string subject, string htmlBody)
    {
        var host = config["Email:Host"] ?? "smtp.gmail.com";
        var port = int.TryParse(config["Email:Port"], out var p) ? p : 587;
        var senderName = config["Email:SenderName"] ?? "BELLO Cinemas";
        var senderEmail = config["Email:SenderEmail"]?.Trim();
        var appPassword = config["Email:AppPassword"]?.Replace(" ", "").Trim();

        if (string.IsNullOrWhiteSpace(senderEmail) || string.IsNullOrWhiteSpace(appPassword))
        {
            throw new InvalidOperationException("SMTP email settings are not configured in appsettings.json.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(senderEmail, senderName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(toEmail);

        using var smtp = new SmtpClient(host, port)
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(senderEmail, appPassword)
        };

        await smtp.SendMailAsync(message);
    }

    // ------------------------------------------------------------------------
    // Cart
    // ------------------------------------------------------------------------

    public Dictionary<Guid, int> GetCart()
    {
        return ct.HttpContext!.Session.Get<Dictionary<Guid, int>>("Cart") ?? [];
    }

    public void SetCart(Dictionary<Guid, int>? dict = null)
    {
        if (dict == null)
        {
            ct.HttpContext!.Session.Remove("Cart");
        }
        else
        {
            ct.HttpContext!.Session.Set("Cart", dict);
        }
    }

}
