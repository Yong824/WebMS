using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using System.Text.RegularExpressions;
using System.Net.Mail;

namespace WebMS;

public class Helper(IWebHostEnvironment en)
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

    public string SavePhoto(IFormFile f, string folder)
    {
        var file = Guid.NewGuid().ToString("n") + ".jpg";   // consistent file format = jpg; "n" to remove symbol, keep character and numbers
        var path = Path.Combine(en.WebRootPath, folder, file);

        var options = new ResizeOptions
        {
            Size = new(800, 600),       // Sizing 800 x 600
            Mode = ResizeMode.Crop,     // Crop image
        };

        using var stream = f.OpenReadStream();
        using var img = Image.Load(stream);     // 'using' keyword used to auto close the file after done the action on that file
        img.Mutate(x => x.Resize(options));
        img.Save(path);

        return file;    // return file name for database to store in
    }

    public void DeletePhoto(string file, string folder)
    {
        file = Path.GetFileName(file);
        var path = Path.Combine(en.WebRootPath, folder, file);
        File.Delete(path);
    }
}
