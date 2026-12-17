using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using WebMS.Models.Entities;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.Entities.Movies;
using WebMS.Models.Entities.Users;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels;
using WebMS.Services;

namespace WebMS.Controllers;

public class HomeController(DB db, Helper hp, AccountService acs) : Controller
{
    public async Task<IActionResult> Index()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var banners = await db.Banners
            .Include(b => b.Movie)
            .Where(b => b.IsActive
                && (b.StartDate == null || b.StartDate <= today)
                && (b.EndDate == null || b.EndDate >= today))
            .OrderBy(b => b.SortOrder)
            .ToListAsync();

        var nowShowingMovies = await db.Movies
            .Include(m => m.Types)
            .Include(m => m.Images)
            .OrderByDescending(m => m.CreatedAt)
            .Take(12)
            .ToListAsync();

        var featuredCombos = await db.FnbProducts
            .Where(p => p.Stock > 0 && p.Category != null && p.Category.ToLower() == "combos")
            .OrderBy(p => p.Name)
            .Take(2)
            .ToListAsync();

        ViewBag.Banners = banners;
        ViewBag.NowShowingMovies = nowShowingMovies;
        ViewBag.FeaturedCombos = featuredCombos;
        return View();
    }

    // ─── Customer Profile ─────────────────────────────────────────────────

    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Profile()
    {
        var user = await GetCurrentCustomerAsync();
        if (user == null)
            return RedirectToAction("Login", "Account");

        var vm = await BuildCustomerProfileVMAsync(user);
        return View(vm);
    }
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> PointsHistory()
    {
        var user = await GetCurrentCustomerAsync();
        if (user == null)
            return RedirectToAction("Login", "Account");

        var paidTransactions = await db.Transactions
            .Where(t => t.UserId == user.Id && t.PaidAt != null && t.Status == TransactionStatus.Success)
            .OrderByDescending(t => t.PaidAt ?? t.CreatedAt)
            .ToListAsync();

        var earnedItems = paidTransactions.Select(t =>
        {
            var earnedPts = (int)Math.Floor(t.TotalAmount);
            var orderNo = !string.IsNullOrWhiteSpace(t.OrderNumber)
                ? t.OrderNumber
                : "#" + t.Id.ToString("N")[..6].ToUpper();

            return new PointsHistoryItemVM
            {
                IsEarned = true,
                Points = earnedPts,
                Title = "Earned",
                Description = $"Earned {earnedPts} points from booking {orderNo} (RM {t.TotalAmount:0.00})",
                Date = t.PaidAt ?? t.CreatedAt
            };
        }).Where(x => x.Points > 0);

        var redeemedRecords = await (
            from r in db.RedeemedVoucherRecords
            join v in db.VoucherCatalogEntrys on r.VoucherId equals v.Id into vj
            from v in vj.DefaultIfEmpty()
            where r.UserId == user.Id
            select new
            {
                r.Title,
                r.RedeemedAt,
                PointsCost = v != null ? v.PointsCost : 0
            }
        ).ToListAsync();

        var redeemedItems = redeemedRecords.Select(r => new PointsHistoryItemVM
        {
            IsEarned = false,
            Points = r.PointsCost,
            Title = "Redeemed",
            Description = $"Redeemed voucher \"{r.Title}\"",
            Date = r.RedeemedAt
        });

        var allItems = earnedItems
            .Concat(redeemedItems)
            .OrderByDescending(x => x.Date)
            .ToList();

        var vm = new PointsHistoryPageVM
        {
            LoyaltyPoints = user.LoyaltyPoints,
            Items = allItems
        };

        return View(vm);
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProfile(CustomerProfileEditVM input)
    {
        var user = await GetCurrentCustomerAsync();
        if (user == null)
            return RedirectToAction("Login", "Account");

        var cleanName = (input.Name ?? "").Trim();
        var cleanEmail = (input.Email ?? "").Trim();
        var cleanPhone = (input.PhoneNumber ?? "").Trim();

        if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Length > 100)
        {
            ModelState.AddModelError(nameof(input.Name), "Full name is required (max 100 characters).");
        }

        if (string.IsNullOrWhiteSpace(cleanEmail) || !IsValidEmail(cleanEmail))
        {
            ModelState.AddModelError(nameof(input.Email), "Please enter a valid email address.");
        }
        else if (await db.Users.AnyAsync(u => u.Email == cleanEmail && u.Id != user.Id))
        {
            ModelState.AddModelError(nameof(input.Email), "This email is already in use.");
        }

        if (!string.IsNullOrWhiteSpace(cleanPhone) && !IsValidPhone(cleanPhone))
        {
            ModelState.AddModelError(nameof(input.PhoneNumber), "Invalid phone number format.");
        }

        if (input.AvatarFile != null && input.AvatarFile.Length > 0)
        {
            var photoErr = hp.ValidatePhoto(input.AvatarFile);
            if (!string.IsNullOrEmpty(photoErr))
            {
                ModelState.AddModelError(nameof(input.AvatarFile), photoErr);
            }
        }

        if (!ModelState.IsValid)
        {
            var vm = await BuildCustomerProfileVMAsync(user, input, null, "editProfileModal");
            TempData["Error"] = "Please check your profile details.";
            return View("Profile", vm);
        }

        string? savedFile = null;
        string? oldFile = user.ProfileImage;

        if (input.AvatarFile != null && input.AvatarFile.Length > 0)
        {
            var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "profiles");
            Directory.CreateDirectory(uploadDir);

            savedFile = hp.SavePhoto(input.AvatarFile, "images/profiles");
            user.ProfileImage = $"images/profiles/{savedFile}";
        }

        user.Name = cleanName;
        user.Email = cleanEmail;
        user.PhoneNumber = cleanPhone;
        user.Birthday = input.Birthday;
        user.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync();

        if (!string.IsNullOrEmpty(savedFile) && !string.IsNullOrEmpty(oldFile))
        {
            hp.DeletePhoto(Path.GetFileName(oldFile), "images/profiles");
        }

        await acs.RefreshClaims(user.Id.ToString(), user.Email, user.Role.ToString(), user.Name, user.ProfileImage);
        TempData["Success"] = "Profile updated successfully.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(CustomerChangePasswordVM input)
    {
        var user = await GetCurrentCustomerAsync();
        if (user == null)
            return RedirectToAction("Login", "Account");

        if (string.IsNullOrWhiteSpace(input.CurrentPassword))
        {
            ModelState.AddModelError(nameof(input.CurrentPassword), "Current password is required.");
        }
        else if (!acs.VerifyPassword(user.PasswordHash, input.CurrentPassword))
        {
            ModelState.AddModelError(nameof(input.CurrentPassword), "Current password is incorrect.");
        }

        if (string.IsNullOrWhiteSpace(input.NewPassword) || input.NewPassword.Length < 6)
        {
            ModelState.AddModelError(nameof(input.NewPassword), "New password must be at least 6 characters.");
        }

        if (input.NewPassword != input.ConfirmPassword)
        {
            ModelState.AddModelError(nameof(input.ConfirmPassword), "Passwords do not match.");
        }

        if (!ModelState.IsValid)
        {
            var vm = await BuildCustomerProfileVMAsync(user, null, input, "changePasswordModal");
            TempData["Error"] = "Failed to change password. Please check the form.";
            return View("Profile", vm);
        }

        user.PasswordHash = acs.HashPassword(input.NewPassword);
        user.UpdatedAt = DateTime.Now;
        await db.SaveChangesAsync();

        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAccount(string currentPassword)
    {
        var user = await GetCurrentCustomerAsync();
        if (user == null)
            return RedirectToAction("Login", "Account");

        if (string.IsNullOrWhiteSpace(currentPassword) || !acs.VerifyPassword(user.PasswordHash, currentPassword))
        {
            var vm = await BuildCustomerProfileVMAsync(user, null, null, "deleteAccountModal");
            ViewBag.DeleteError = "Incorrect password. Account deletion cancelled.";
            TempData["Error"] = "Incorrect password. Account deletion cancelled.";
            return View("Profile", vm);
        }

        user.Status = UserStatus.Blocked;
        user.Email = $"deleted_{user.Id:N}@bello.local";
        user.PasswordHash = acs.HashPassword(Guid.NewGuid().ToString("N"));
        user.UpdatedAt = DateTime.Now;

        await db.SaveChangesAsync();
        acs.SignOut();

        TempData["Success"] = "Your account has been deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ─── Voucher Shop & My Vouchers ───────────────────────────────────────

    [Authorize]
    public async Task<IActionResult> Vouchers(string tab = "wallet", string status = "available")
    {
        var user = await GetCurrentCustomerAsync();
        if (user == null)
            return RedirectToAction("Login", "Account");

        bool isAdmin = User.IsInRole("Admin");
        var activeTab = isAdmin || string.Equals(tab, "shop", StringComparison.OrdinalIgnoreCase)
            ? "shop"
            : "wallet";

        var shopItems = await db.VoucherCatalogEntrys
            .Where(v => v.IsActive && v.Stock > 0)
            .OrderBy(v => v.PointsCost)
            .ToListAsync();

        if (isAdmin)
        {
            return View(new CustomerVoucherPageVM
            {
                ActiveTab = "shop",
                ShopItems = shopItems
            });
        }

        var activeStatus = (status ?? "available").ToLowerInvariant() switch
        {
            "used" => "used",
            "expired" => "expired",
            _ => "available"
        };

        var allUserVouchers = await db.RedeemedVoucherRecords
            .Where(v => v.UserId == user.Id)
            .OrderByDescending(v => v.RedeemedAt)
            .ToListAsync();

        bool hasExpiredUpdates = false;
        foreach (var v in allUserVouchers.Where(v => v.Status == VoucherRecordStatus.Available && v.ExpiresAt <= DateTime.Now))
        {
            v.Status = VoucherRecordStatus.Expired;
            hasExpiredUpdates = true;
        }
        if (hasExpiredUpdates)
        {
            await db.SaveChangesAsync();
        }

        var vm = new CustomerVoucherPageVM
        {
            LoyaltyPoints = user.LoyaltyPoints,
            ActiveTab = activeTab,
            ActiveStatus = activeStatus,
            AvailableCount = allUserVouchers.Count(v => v.Status == VoucherRecordStatus.Available),
            UsedCount = allUserVouchers.Count(v => v.Status == VoucherRecordStatus.Used),
            ExpiredCount = allUserVouchers.Count(v => v.Status == VoucherRecordStatus.Expired),
            UserVouchers = allUserVouchers.Where(v => activeStatus switch
            {
                "used" => v.Status == VoucherRecordStatus.Used,
                "expired" => v.Status == VoucherRecordStatus.Expired,
                _ => v.Status == VoucherRecordStatus.Available
            }).ToList(),
            ShopItems = shopItems
        };

        return View(vm);
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RedeemVoucher(Guid voucherId)
    {
        var user = await GetCurrentCustomerAsync();
        if (user == null)
            return RedirectToAction("Login", "Account");

        var item = await db.VoucherCatalogEntrys.FirstOrDefaultAsync(v => v.Id == voucherId && v.IsActive);
        if (item == null || item.Stock <= 0)
        {
            TempData["Error"] = "Voucher is unavailable or out of stock.";
            return RedirectToAction(nameof(Vouchers), new { tab = "shop" });
        }

        if (user.LoyaltyPoints < item.PointsCost)
        {
            TempData["Error"] = "Not enough loyalty points to redeem this voucher.";
            return RedirectToAction(nameof(Vouchers), new { tab = "shop" });
        }

        user.LoyaltyPoints -= item.PointsCost;
        user.UpdatedAt = DateTime.Now;
        item.Stock -= 1;
        item.RedeemedCount += 1;

        db.RedeemedVoucherRecords.Add(new RedeemedVoucherRecord
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            VoucherId = item.Id,
            Title = item.Name,
            DiscountLabel = $"{item.DiscountPercent:0.00}%",
            VoucherCode = GenerateVoucherCode(),
            MinSpend = item.MinSpend,
            MaxDiscount = item.MaxDiscount,
            RedeemedAt = DateTime.Now,
            ExpiresAt = DateTime.Now.AddDays(30),
            Status = VoucherRecordStatus.Available
        });

        await db.SaveChangesAsync();

        TempData["Success"] = $"Redeemed {item.Name} successfully.";
        return RedirectToAction(nameof(Vouchers), new { tab = "wallet", status = "available" });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UseVoucher(Guid recordId)
    {
        var userIdRaw = User.FindFirstValue("UserId");
        if (!Guid.TryParse(userIdRaw, out var userId))
            return RedirectToAction("Login", "Account");

        var voucher = await db.RedeemedVoucherRecords
            .FirstOrDefaultAsync(v => v.Id == recordId && v.UserId == userId);

        if (voucher == null || voucher.Status != VoucherRecordStatus.Available || voucher.ExpiresAt <= DateTime.Now)
        {
            TempData["Error"] = "This voucher is no longer available.";
            return RedirectToAction(nameof(Vouchers), new { tab = "wallet" });
        }

        TempData["SelectedVoucherCode"] = voucher.VoucherCode;
        return RedirectToAction(nameof(Movies));
    }

    // ─── Public Pages ─────────────────────────────────────────────────────

    public async Task<IActionResult> Cinemas()
    {
        var cinemas = await db.Cinemas
            .Include(c => c.Images)
            .Include(c => c.Halls)
            .OrderBy(c => c.Name)
            .ToListAsync();

        return View(cinemas);
    }

    public async Task<IActionResult> CinemaDetails(Guid id)
    {
        if (id == Guid.Empty)
        {
            return RedirectToAction(nameof(Cinemas));
        }

        var cinema = await db.Cinemas
            .Include(c => c.Images)
            .Include(c => c.Halls)
                .ThenInclude(h => h.SeatLayout)
                    .ThenInclude(sl => sl!.Seats)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (cinema == null)
        {
            return RedirectToAction(nameof(Cinemas));
        }

        return View(cinema);
    }

    public async Task<IActionResult> Movies(Guid? typeId = null, string? q = null, int page = 1, Guid? cinemaId = null)
    {
        const int pageSize = 6;
        if (page < 1) page = 1;

        bool hasCinemaFilter = cinemaId.HasValue && cinemaId.Value != Guid.Empty;

        var typeCounts = await db.MovieTypes
            .Select(t => new
            {
                t.Id,
                Count = t.Movies.Count(m =>
                    !hasCinemaFilter || m.Schedules.Any(s => s.Hall.CinemaId == cinemaId))
            })
            .ToDictionaryAsync(x => x.Id, x => x.Count);

        int allMoviesCount = await db.Movies
            .CountAsync(m => !hasCinemaFilter || m.Schedules.Any(s => s.Hall.CinemaId == cinemaId));

        var movieTypes = await db.MovieTypes.OrderBy(t => t.Name).ToListAsync();

        IQueryable<Movie> query = db.Movies.Include(m => m.Types).Include(m => m.Images);

        if (hasCinemaFilter)
        {
            query = query.Where(m => m.Schedules.Any(s => s.Hall.CinemaId == cinemaId));
        }

        if (typeId.HasValue && typeId.Value != Guid.Empty)
        {
            query = query.Where(m => m.Types.Any(t => t.Id == typeId.Value));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var keyword = q.Trim().ToLower();
            query = query.Where(m =>
                m.Name.ToLower().Contains(keyword) ||
                m.Director.ToLower().Contains(keyword));
        }

        query = query.OrderByDescending(m => m.CreatedAt);

        int totalMovies = await query.CountAsync();
        int totalPages = (int)Math.Ceiling(totalMovies / (double)pageSize);
        if (totalPages > 0 && page > totalPages) page = totalPages;

        var movies = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.MovieTypes = movieTypes;
        ViewBag.TypeMovieCounts = typeCounts;
        ViewBag.AllMoviesCount = allMoviesCount;
        ViewBag.SelectedTypeId = typeId;
        ViewBag.SearchQuery = q ?? "";
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalMovies = totalMovies;
        ViewBag.SelectedCinemaId = hasCinemaFilter ? cinemaId : null;

        if (hasCinemaFilter)
        {
            ViewBag.SelectedCinema = await db.Cinemas.FirstOrDefaultAsync(c => c.Id == cinemaId);
        }

        return View(movies);
    }

    public async Task<IActionResult> MovieDetails(Guid id, Guid? cinemaId = null)
    {
        if (id == Guid.Empty)
            return RedirectToAction(nameof(Movies));

        var movie = await db.Movies
            .Include(m => m.Types)
            .Include(m => m.Images)
            .Include(m => m.Schedules)
                .ThenInclude(s => s.Hall)
                    .ThenInclude(h => h.Cinema)
            .FirstOrDefaultAsync(m => m.Id == id);

        if (movie == null)
            return RedirectToAction(nameof(Movies));

        bool hasCinemaFilter = cinemaId.HasValue && cinemaId.Value != Guid.Empty;

        ViewBag.SelectedCinemaId = hasCinemaFilter ? cinemaId : null;
        ViewBag.SelectedCinema = hasCinemaFilter
            ? await db.Cinemas.FirstOrDefaultAsync(c => c.Id == cinemaId)
            : null;

        return View(movie);
    }


    // ─── Private Helpers ──────────────────────────────────────────────────

    private static string GenerateVoucherCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var buf = new char[8];
        for (int i = 0; i < buf.Length; i++)
        {
            buf[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return new string(buf);
    }

    private async Task<User?> GetCurrentCustomerAsync()
    {
        var userIdStr = User.FindFirstValue("UserId");
        if (!Guid.TryParse(userIdStr, out var userId))
        {
            return null;
        }

        return await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
    }

    private async Task<CustomerProfilePageVM> BuildCustomerProfileVMAsync(
        User user,
        CustomerProfileEditVM? editOverride = null,
        CustomerChangePasswordVM? pwdOverride = null,
        string? openModal = null)
    {
        var paidTransactions = await db.Transactions
            .Where(t => t.UserId == user.Id && t.PaidAt != null && t.Status == TransactionStatus.Success)
            .Include(t => t.MovieTickets)
                .ThenInclude(mt => mt.Schedule)
                    .ThenInclude(s => s.Movie)
            .Include(t => t.MovieTickets)
                .ThenInclude(mt => mt.SeatSchedules)
            .OrderByDescending(t => t.PaidAt ?? t.CreatedAt)
            .ToListAsync();

        var totalBookings = paidTransactions.Count;

        var moviesWatched = paidTransactions
            .SelectMany(t => t.MovieTickets)
            .Where(mt => mt.Schedule != null)
            .Select(mt => mt.Schedule.MovieId)
            .Distinct()
            .Count();

        var recentBookings = paidTransactions
            .Take(6)
            .Select(t =>
            {
                var firstTicket = t.MovieTickets.FirstOrDefault();
                var schedule = firstTicket?.Schedule;
                var movieTitle = schedule?.Movie?.Name
                    ?? firstTicket?.Title
                    ?? t.CinemaNameSnapshot
                    ?? "BELLO Booking";

                var showDateTimeText = (t.PaidAt ?? t.CreatedAt).ToString("MMM dd, yyyy HH:mm");

                var seatCount = t.MovieTickets.Sum(mt => mt.SeatSchedules?.Count ?? 0);
                var shortOrder = !string.IsNullOrWhiteSpace(t.OrderNumber)
                    ? t.OrderNumber
                    : "#" + t.Id.ToString("N")[..6].ToUpper();

                return new RecentBookingItemVM
                {
                    MovieTitle = movieTitle,
                    ShowDateTimeText = showDateTimeText,
                    SeatCount = seatCount,
                    TotalAmount = t.TotalAmount,
                    OrderNumber = shortOrder
                };
            })
            .ToList();

        var avatarUrl = !string.IsNullOrWhiteSpace(user.ProfileImage)
            ? "/" + user.ProfileImage.TrimStart('/') + "?v=" + Uri.EscapeDataString(user.ProfileImage)
            : "";

        return new CustomerProfilePageVM
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            Birthday = user.Birthday,
            RoleName = user.Role.ToString(),
            LoyaltyPoints = user.LoyaltyPoints,
            TotalBookings = totalBookings,
            MoviesWatched = moviesWatched,
            AvatarUrl = avatarUrl,
            AvatarLetter = string.IsNullOrWhiteSpace(user.Name) ? "U" : user.Name[..1].ToUpper(),
            RecentBookings = recentBookings,
            OpenModal = openModal,
            EditForm = editOverride ?? new CustomerProfileEditVM
            {
                Name = user.Name,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Birthday = user.Birthday
            },
            PasswordForm = pwdOverride ?? new CustomerChangePasswordVM()
        };
    }

    private static bool IsValidPhone(string phone)
    {
        var clean = phone.Replace(" ", "");
        return Regex.IsMatch(clean, @"^(03-\d{8}|01\d-\d{7,8})$");
    }

    private bool IsValidEmail(string email)
    {
        email = email.Trim();
        if (string.IsNullOrWhiteSpace(email) || email.Length > 255)
            return false;

        try
        {
            var address = new MailAddress(email);
            return address.Address.Equals(email, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}