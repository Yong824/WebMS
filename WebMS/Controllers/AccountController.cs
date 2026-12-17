using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels;
using WebMS.Services;

namespace WebMS.Controllers;

public class AccountController(DB db, IConfiguration cf, Helper hp, AccountService acs) : Controller
{
    private const int MaxFailedAttempts = 3;
    private const int LockoutMinutes = 5;

    // ─── Login / Register / Logout / Access Denied ────────────────────────

    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.AuthPage = "Login";
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginVM vm, string? returnURL = null)
    {
        ViewBag.AuthPage = "Login";
        ViewBag.ReturnUrl = returnURL;

        vm.Email = hp.GetMail(vm.Email);
        vm.Password = (vm.Password ?? "").Trim();

        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(vm.Email) || string.IsNullOrWhiteSpace(vm.Password))
        {
            ViewBag.Error = "Please enter both email and password.";
            return View(vm);
        }

        var user = db.Users.FirstOrDefault(u => u.Email == vm.Email);

        if (user == null)
        {
            ViewBag.Error = "Invalid email or password.";
            return View(vm);
        }

        // 1. Check permanent block by Admin
        if (user.Status == UserStatus.Blocked)
        {
            var supportNum = cf["Bello:SupportNum"];
            ViewBag.Error = string.IsNullOrWhiteSpace(supportNum)
                ? "Your account has been blocked. Please contact support."
                : $"Your account has been blocked. Please contact support ({supportNum}).";
            return View(vm);
        }

        // 2. Check temporary login block (Frozen) BEFORE verifying password
        if (user.Status == UserStatus.Frozen)
        {
            if (user.FrozenUntil.HasValue && user.FrozenUntil.Value <= DateTime.Now)
            {
                user.Status = UserStatus.Normal;
                user.FailedLoginAttempts = 0;
                user.FrozenAt = null;
                user.FrozenUntil = null;
                await db.SaveChangesAsync();
            }
            else
            {
                var remainingSeconds = user.FrozenUntil.HasValue
                    ? Math.Max(1, (int)Math.Ceiling((user.FrozenUntil.Value - DateTime.Now).TotalSeconds))
                    : LockoutMinutes * 60;

                var untilText = user.FrozenUntil?.ToString("hh:mm:ss tt") ?? "later";
                ViewBag.LockoutSeconds = remainingSeconds;
                ViewBag.Error = $"Account temporarily locked due to multiple failed login attempts. Try again at {untilText}.";
                return View(vm);
            }
        }

        // 3. Verify password & handle failed attempts
        if (!acs.VerifyPassword(user.PasswordHash, vm.Password))
        {
            user.FailedLoginAttempts += 1;
            user.UpdatedAt = DateTime.Now;

            if (user.FailedLoginAttempts >= MaxFailedAttempts)
            {
                user.Status = UserStatus.Frozen;
                user.FrozenAt = DateTime.Now;
                user.FrozenUntil = DateTime.Now.AddMinutes(LockoutMinutes);
                await db.SaveChangesAsync();

                ViewBag.LockoutSeconds = LockoutMinutes * 60;
                ViewBag.Error = $"Too many failed login attempts (3/3). Your account is temporarily locked for {LockoutMinutes} minutes.";
                return View(vm);
            }

            await db.SaveChangesAsync();
            int remainingAttempts = MaxFailedAttempts - user.FailedLoginAttempts;
            ViewBag.Error = $"Invalid email or password. {remainingAttempts} attempt(s) remaining before temporary lock.";
            return View(vm);
        }

        // 4. Login succeeded -> reset counters
        user.FailedLoginAttempts = 0;
        user.FrozenAt = null;
        user.FrozenUntil = null;
        user.LastLoginAt = DateTime.Now;
        await db.SaveChangesAsync();

        acs.SignIn(user.Id.ToString(), user.Email, user.Role.ToString(), vm.RememberMe, user.Name, user.ProfileImage);

        if (!string.IsNullOrWhiteSpace(returnURL) && Url.IsLocalUrl(returnURL))
        {
            return Redirect(returnURL);
        }

        if (user.Role == UserRole.Admin)
        {
            return Redirect("/Admin");
        }

        return RedirectToAction("Index", "Home");
    }

    public IActionResult Register()
    {
        ViewBag.AuthPage = "Register";
        ViewBag.RegisterStep = 1;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterVM vm)
    {
        ViewBag.AuthPage = "Register";
        ViewBag.RegisterStep = 2;

        vm.Email = hp.GetMail(vm.Email);

        if (string.IsNullOrWhiteSpace(vm.Email) || !CheckEmail(vm.Email))
        {
            ViewBag.RegisterStep = 1;
            ModelState.AddModelError("Email", "Please enter a valid email address.");
        }

        if (vm.Password != vm.ConfirmPassword)
        {
            ModelState.AddModelError("ConfirmPassword", "Passwords do not match.");
        }

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        db.Users.Add(new()
        {
            Id = Guid.NewGuid(),
            Name = vm.Name.Trim(),
            Email = vm.Email.Trim(),
            PhoneNumber = "",
            Birthday = new DateOnly(2000, 1, 1),
            PasswordHash = acs.HashPassword(vm.Password),
            Role = UserRole.Customer,
            Status = UserStatus.Normal,
            CreatedAt = DateTime.Now
        });
        await db.SaveChangesAsync();

        TempData["Success"] = "Registration successful! Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    public IActionResult Logout()
    {
        TempData["Info"] = "Logout successfully.";
        acs.SignOut();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccessDenied()
    {
        return View();
    }

    // ─── Forgot Password & 6-Digit OTP Verification ────────────────────────

    public IActionResult ForgotPassword()
    {
        ViewBag.AuthPage = "ForgotPassword";
        ViewBag.ForgotStep = 1;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> ForgotPassword(string email)
    {
        email = hp.GetMail(email);
        ViewBag.AuthPage = "ForgotPassword";
        ViewBag.ForgotStep = 1;
        ViewBag.Email = email;

        if (string.IsNullOrWhiteSpace(email))
        {
            ViewBag.Error = "Please enter a valid email address.";
            return View();
        }

        var user = db.Users.FirstOrDefault(u => u.Email == email);

        if (user == null)
        {
            ViewBag.Error = "No account found with this email address.";
            return View();
        }

        if (user.Status == UserStatus.Blocked)
        {
            var supportNum = cf["Bello:SupportNum"];
            ViewBag.Error = string.IsNullOrWhiteSpace(supportNum)
                ? "Your account has been blocked. Please contact support."
                : $"Your account has been blocked. Please contact support ({supportNum}).";
            return View();
        }

        var otp = RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");
        user.ResetPasswordToken = otp;
        user.ResetPasswordTokenExpiresAt = DateTime.Now.AddMinutes(15);
        await db.SaveChangesAsync();

        var htmlBody = $@"
            <div style='font-family: Arial, sans-serif; max-width: 480px; margin: 0 auto; background-color: #0a1526; color: #ffffff; padding: 28px; border-radius: 12px; border: 1px solid #d4af37;'>
                <h2 style='color: #ffdf73; margin-top: 0; margin-bottom: 12px;'>BELLO Cinemas - Password Reset</h2>
                <p style='color: #cbd5e1; margin-bottom: 16px;'>Use the 6-digit verification code below to reset your password:</p>
                <div style='background-color: #050b14; border: 1px solid #d4af37; border-radius: 8px; padding: 16px; text-align: center; margin: 20px 0;'>
                    <span style='font-size: 32px; font-weight: bold; letter-spacing: 8px; color: #ffdf73;'>{otp}</span>
                </div>
                <p style='color: #cbd5e1; margin-bottom: 16px;'>This OTP expires in <strong style='color: #ffffff;'>15 minutes</strong>.</p>
                <hr style='border: none; border-top: 1px solid #1e293b; margin: 20px 0;' />
                <p style='font-size: 12px; color: #94a3b8; margin-bottom: 0;'>If you did not request a password reset, please ignore this email.</p>
            </div>";

        try
        {
            await hp.SendEmailAsync(user.Email, "BELLO Cinemas - Password Reset OTP", htmlBody);
            ViewBag.ForgotStep = 2;
            ViewBag.Email = email;
            ViewBag.Success = "A 6-digit OTP has been sent to your email.";
        }
        catch (Exception ex)
        {
            ViewBag.Error = $"Failed to send OTP email: {ex.Message}";
        }

        return View();
    }

    [HttpPost]
    public IActionResult VerifyOtp(string email, string otp)
    {
        var cleanEmail = hp.GetMail(email);
        var cleanOtp = (otp ?? "").Trim();

        ViewBag.AuthPage = "ForgotPassword";
        ViewBag.ForgotStep = 2;
        ViewBag.Email = cleanEmail;

        if (string.IsNullOrWhiteSpace(cleanEmail) || cleanOtp.Length != 6)
        {
            ViewBag.Error = "Please enter the 6-digit OTP sent to your email.";
            return View("ForgotPassword");
        }

        var user = db.Users.FirstOrDefault(u =>
            u.Email == cleanEmail &&
            u.ResetPasswordToken == cleanOtp &&
            u.ResetPasswordTokenExpiresAt.HasValue &&
            u.ResetPasswordTokenExpiresAt.Value > DateTime.Now);

        if (user == null)
        {
            ViewBag.Error = "Invalid or expired OTP. Please try again or resend a new OTP.";
            return View("ForgotPassword");
        }

        ViewBag.AuthPage = "ResetPassword";
        ViewBag.Email = cleanEmail;
        ViewBag.Otp = cleanOtp;
        return View("ResetPassword");
    }

    public IActionResult ResetPassword()
    {
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(string email, string otp, string newPassword, string confirmPassword)
    {
        var cleanEmail = hp.GetMail(email);
        var cleanOtp = (otp ?? "").Trim();

        var user = db.Users.FirstOrDefault(u =>
            u.Email == cleanEmail &&
            u.ResetPasswordToken == cleanOtp &&
            u.ResetPasswordTokenExpiresAt.HasValue &&
            u.ResetPasswordTokenExpiresAt.Value > DateTime.Now);

        if (user == null)
        {
            ViewBag.AuthPage = "ForgotPassword";
            ViewBag.ForgotStep = 1;
            ViewBag.Email = cleanEmail;
            ViewBag.Error = "Your OTP session has expired. Please request a new OTP.";
            return View("ForgotPassword");
        }

        ViewBag.AuthPage = "ResetPassword";
        ViewBag.Email = cleanEmail;
        ViewBag.Otp = cleanOtp;

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            ViewBag.Error = "New password must be at least 6 characters.";
            return View("ResetPassword");
        }

        if (newPassword != confirmPassword)
        {
            ViewBag.Error = "Passwords do not match.";
            return View("ResetPassword");
        }

        user.PasswordHash = acs.HashPassword(newPassword);
        user.ResetPasswordToken = null;
        user.ResetPasswordTokenExpiresAt = null;

        if (user.Status == UserStatus.Frozen)
        {
            user.Status = UserStatus.Normal;
        }
        user.FailedLoginAttempts = 0;
        user.FrozenAt = null;
        user.FrozenUntil = null;
        user.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync();

        TempData["Success"] = "Your password has been reset successfully! Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    // ─── Validation Helpers ───────────────────────────────────────────────

    public bool CheckEmail(string email)
    {
        return !db.Users.Any(u => u.Email == email);
    }

    public IActionResult CheckEmailJson(string? email)
    {
        string m = hp.GetMail(email);
        if (string.IsNullOrWhiteSpace(m))
        {
            return Json(new { valid = false, message = "Please enter a valid email address." });
        }

        if (db.Users.Any(u => u.Email == m))
        {
            return Json(new { valid = false, message = "This email is already registered." });
        }

        return Json(new { valid = true, email = m });
    }
}