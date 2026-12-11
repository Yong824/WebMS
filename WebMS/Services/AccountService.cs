using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using WebMS.Models.Entities.Users;

namespace WebMS.Services;

public class AccountService (DB db, IHttpContextAccessor ct)
{
    // ------------------------------------------------------------------------
    // Password Hashing
    // ------------------------------------------------------------------------

    private readonly PasswordHasher<object> ph = new();

    public string HashPassword(string password) => ph.HashPassword(0, password);

    public bool VerifyPassword(string hash, string password) =>
        ph.VerifyHashedPassword(0, hash, password) == PasswordVerificationResult.Success;


    public void SignIn(string userId, string email, string role, bool rememberMe, string? name = "", string? avatar = "")
    {
        // (1) Claim, identity and principal
        List<Claim> claims =
        [
            new (ClaimTypes.Name, email),   // User PK
            new (ClaimTypes.Role, role),
            new ("UserId", userId),
            new ("Avatar", avatar ?? ""),
            new ("UserName", name ?? ""),
        ];

        ClaimsIdentity identity = new(claims, "Cookies");

        ClaimsPrincipal principal = new(identity);

        // (2) Remember me (authentication properties)
        AuthenticationProperties properties = new()
        {
            IsPersistent = rememberMe,  // if true, keep the cookie even user close the browser
        };

        // (3) Sign in
        ct.HttpContext!.SignInAsync(principal, properties);
    }

    public void SignOut()
    {
        // Sign out
        ct.HttpContext!.SignOutAsync(); // delete cookies
    }

    public async Task RefreshClaims(string userId, string email, string role, string? name = "", string? avatar = "")
    {
        var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, userId),
        new(ClaimTypes.Name, email),
        new(ClaimTypes.Role, role),
        new("UserName", name ?? ""),
        new("Avatar", avatar ?? "")
    };

        var identity = new ClaimsIdentity(claims,"Cookies");

        var principal = new ClaimsPrincipal(identity);

        // Preserve existing authentication properties
        var auth = await ct.HttpContext!.AuthenticateAsync(
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        await ct.HttpContext!.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            auth.Properties
        );
    }

    public User? GetUser(string email)
    {
        var u = db.Users.FirstOrDefault(u => u.Email == email);
        return u;
    }



}