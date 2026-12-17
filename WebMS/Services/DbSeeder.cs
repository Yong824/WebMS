using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.Entities.Fnbs;
using WebMS.Models.Entities.Movies;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Schedules;
using WebMS.Models.Entities.Seating;
using WebMS.Models.Entities.Users;
using WebMS.Models.Enums;

namespace WebMS.Services;

public static class DbSeeder
{
    public static async Task SeedAsync(DB db, AccountService acs)
    {
        // Migrate
        await db.Database.MigrateAsync();

        // 1. Seed Users (Admin + Customer)
        User? admin = await db.Users.FirstOrDefaultAsync(u => u.Email == "admin@bello.com");
        if (admin == null)
        {
            admin = new User
            {
                Name = "Bello Admin",
                Email = "admin@bello.com",
                PhoneNumber = "012-3456789",
                PasswordHash = acs.HashPassword("Admin123!"),
                Birthday = new DateOnly(1995, 5, 15),
                Role = UserRole.Admin,
                Status = UserStatus.Normal,
                EmailConfirmed = true,
                ProfileImage = "images/profiles/33f31a7027fe4357af2d265d1448f66a.jpg"
            };
            db.Users.Add(admin);
        }

        if (!await db.Users.AnyAsync(u => u.Email == "customer@bello.com"))
        {
            db.Users.Add(new User
            {
                Name = "Alex Tan",
                Email = "customer@bello.com",
                PhoneNumber = "011-23456789",
                PasswordHash = acs.HashPassword("Customer123!"),
                Birthday = new DateOnly(2002, 8, 20),
                Role = UserRole.Customer,
                Status = UserStatus.Normal,
                EmailConfirmed = true,
                LoyaltyPoints = 500,
                ProfileImage = "images/profiles/685be12e6151450998fae9ef0f1b0fc6.jpg"
            });
        }

        await db.SaveChangesAsync();

        // 自动修复：如果数据库中已有电影但未关联任何 MovieType，则自动补全分类关联
        await BackfillMissingMovieTypesAsync(db);

        // Only seed catalog data if no cinemas/movies exist yet
        if (await db.Cinemas.AnyAsync() || await db.Movies.AnyAsync())
            return;

        // 2. Seed Cinemas & Images
        var cinema1 = new Cinema
        {
            Name = "BELLO Pavilion KL",
            PhoneNumber = "03-21188833",
            Email = "pavilion@bello.com",
            Address = "Level 5, Pavilion Kuala Lumpur, 168 Jalan Bukit Bintang, 55100 Kuala Lumpur",
            CreatedByUserId = admin.Id,
            Images =
            [
                new CinemaImage { Name = "Pavilion Lobby", FilePath = "images/cinemas/0c8858020c934203aa2771e0c42cd998.jpg", SortOrder = 1, IsMain = true },
                new CinemaImage { Name = "Pavilion Lounge", FilePath = "images/cinemas/17f4a408f84540b991f8df8d5a647824.jpg", SortOrder = 2 }
            ]
        };

        var cinema2 = new Cinema
        {
            Name = "BELLO Sunway Pyramid",
            PhoneNumber = "03-74943100",
            Email = "sunway@bello.com",
            Address = "Level 2, Sunway Pyramid, 3 Jalan PJS 11/15, 47500 Subang Jaya, Selangor",
            CreatedByUserId = admin.Id,
            Images =
            [
                new CinemaImage { Name = "Sunway Entrance", FilePath = "images/cinemas/1c552ed3839b4450bf03c642c1963ed6.jpg", SortOrder = 1, IsMain = true },
                new CinemaImage { Name = "Sunway Hall", FilePath = "images/cinemas/478842a79f1e42ad809576f3f9ca5806.jpg", SortOrder = 2 }
            ]
        };

        db.Cinemas.AddRange(cinema1, cinema2);

        // 3. Seed Seat Layouts & Halls
        var layout1 = BuildSampleLayout("Hall 1 IMAX Layout");
        var layout2 = BuildSampleLayout("Hall 2 Standard Layout");
        db.SeatLayouts.AddRange(layout1, layout2);

        var hall1 = new Hall
        {
            Name = "Hall 1 (IMAX)",
            CinemaId = cinema1.Id,
            SeatLayoutId = layout1.Id,
            CreatedByUserId = admin.Id
        };

        var hall2 = new Hall
        {
            Name = "Hall 2 (Standard)",
            CinemaId = cinema2.Id,
            SeatLayoutId = layout2.Id,
            CreatedByUserId = admin.Id
        };

        db.Halls.AddRange(hall1, hall2);

        // 4. Seed Movie Types & Movies
        var action = new MovieType { Name = "Action", Description = "High-energy action and adventure films." };
        var scifi = new MovieType { Name = "Sci-Fi", Description = "Futuristic science fiction stories." };
        var drama = new MovieType { Name = "Drama", Description = "Compelling character-driven stories." };
        db.MovieTypes.AddRange(action, scifi, drama);

        var posterPath = "images/movies/704e5c08-3fac-4b4e-aa62-91b21a38218b/eae9f2768025451b82a6f5700283dd83.jpg";

        var movie1 = new Movie
        {
            Name = "Dune: Messiah",
            Description = "Paul Atreides faces the consequences of his rise to power across the known universe.",
            Director = "Denis Villeneuve",
            ReleaseAt = DateOnly.FromDateTime(DateTime.Now.AddDays(-7)),
            Duration = 155,
            BasePrice = 18.00m,
            Status = MovieStatus.NowShowing,
            Rating = MovieRating.PG_13,
            RunEndAt = DateTime.Now.AddDays(30),
            UpdatedByUserId = admin.Id,
            Types = [scifi, action],
            Images = [new MovieImage { Name = "Poster", FilePath = posterPath, SortOrder = 1, IsMain = true }]
        };

        var movie2 = new Movie
        {
            Name = "Interstellar: 10th Anniversary",
            Description = "A team of explorers travel through a wormhole in space in an attempt to ensure humanity's survival.",
            Director = "Christopher Nolan",
            ReleaseAt = DateOnly.FromDateTime(DateTime.Now.AddDays(-3)),
            Duration = 169,
            BasePrice = 16.00m,
            Status = MovieStatus.NowShowing,
            Rating = MovieRating.PG_13,
            RunEndAt = DateTime.Now.AddDays(30),
            UpdatedByUserId = admin.Id,
            Types = [scifi, drama],
            Images = [new MovieImage { Name = "Poster", FilePath = posterPath, SortOrder = 1, IsMain = true }]
        };

        var movie3 = new Movie
        {
            Name = "The Dark Knight Returns",
            Description = "Gotham's silent guardian steps out of the shadows for one final stand against chaos.",
            Director = "Matt Reeves",
            ReleaseAt = DateOnly.FromDateTime(DateTime.Now.AddDays(-1)),
            Duration = 140,
            BasePrice = 15.00m,
            Status = MovieStatus.NowShowing,
            Rating = MovieRating.PG_13,
            RunEndAt = DateTime.Now.AddDays(30),
            UpdatedByUserId = admin.Id,
            Types = [action, drama],
            Images = [new MovieImage { Name = "Poster", FilePath = posterPath, SortOrder = 1, IsMain = true }]
        };

        db.Movies.AddRange(movie1, movie2, movie3);

        // 5. Seed Upcoming Schedules (Today + Tomorrow + Day After)
        var baseDate = DateTime.Today;
        var schedules = new List<Schedule>();

        for (int d = 0; d < 3; d++)
        {
            var day = baseDate.AddDays(d);

            // Ensure today's slots are in the future
            var slot1 = day.AddHours(17);
            var slot2 = day.AddHours(20).AddMinutes(30);
            if (slot1 <= DateTime.Now) slot1 = DateTime.Now.AddHours(2);
            if (slot2 <= slot1.AddHours(3)) slot2 = slot1.AddHours(3).AddMinutes(30);

            schedules.Add(new Schedule
            {
                MovieId = movie1.Id,
                HallId = hall1.Id,
                Showtime = slot1,
                EndTime = slot1.AddMinutes(movie1.Duration),
                Format = MovieFormat.Imax,
                ShowtimeTier = ShowtimeTier.Regular,
                TimeMultiplier = ShowtimeTier.Regular.GetDefaultMultiplier(),
                CreatedByUserId = admin.Id
            });

            schedules.Add(new Schedule
            {
                MovieId = movie2.Id,
                HallId = hall1.Id,
                Showtime = slot2,
                EndTime = slot2.AddMinutes(movie2.Duration),
                Format = MovieFormat.Format2D,
                ShowtimeTier = ShowtimeTier.Prime,
                TimeMultiplier = ShowtimeTier.Prime.GetDefaultMultiplier(),
                CreatedByUserId = admin.Id
            });

            schedules.Add(new Schedule
            {
                MovieId = movie3.Id,
                HallId = hall2.Id,
                Showtime = slot1.AddMinutes(15),
                EndTime = slot1.AddMinutes(15 + movie3.Duration),
                Format = MovieFormat.Format2D,
                ShowtimeTier = ShowtimeTier.Regular,
                TimeMultiplier = ShowtimeTier.Regular.GetDefaultMultiplier(),
                CreatedByUserId = admin.Id
            });
        }
        db.Schedules.AddRange(schedules);

        // 6. Seed F&B Products
        db.FnbProducts.AddRange(
            new FnbProduct { Name = "Classic Caramel Popcorn Combo", Category = "Combos", Price = 18.50m, Stock = 50, Description = "Large caramel popcorn + 2 regular soft drinks.", ImagePath = "images/fnbs/05613618-6913-4f44-9137-3461e647e604.png" },
            new FnbProduct { Name = "VIP Couple Combo", Category = "Combos", Price = 29.90m, Stock = 35, Description = "2x Large popcorn, nachos with cheese dip & 2 drinks.", ImagePath = "images/fnbs/23ea0fe1-f31f-499f-939b-002fc5ac5905.jpg" },
            new FnbProduct { Name = "Cheesy Nachos", Category = "Snacks", Price = 12.00m, Stock = 40, Description = "Crispy tortilla chips served with warm nacho cheese.", ImagePath = "images/fnbs/3cc433e1-c347-453d-81f2-5e2598606ec6.png" },
            new FnbProduct { Name = "Iced Cola (Large)", Category = "Beverages", Price = 7.50m, Stock = 80, Description = "Chilled carbonated cola served over ice.", ImagePath = "images/fnbs/812c131f-6bf8-4fbb-91f1-7f66a4fa1a8b.jpg" }
        );

        // 7. Seed Banners
        db.Banners.AddRange(
            new Banner { Title = "Dune: Messiah — Now in IMAX", FilePath = "images/banners/1.png", IsActive = true, SortOrder = 1, MovieId = movie1.Id },
            new Banner { Title = "Interstellar 10th Anniversary", FilePath = "images/banners/2.png", IsActive = true, SortOrder = 2, MovieId = movie2.Id }
        );

        await db.SaveChangesAsync();
    }

    private static async Task BackfillMissingMovieTypesAsync(DB db)
    {
        var uncategorizedMovies = await db.Movies
            .Include(m => m.Types)
            .Where(m => !m.Types.Any())
            .ToListAsync();

        if (uncategorizedMovies.Count == 0)
            return;

        var types = await db.MovieTypes.ToListAsync();
        if (types.Count == 0)
            return;

        MovieType? FindType(params string[] names) =>
            types.FirstOrDefault(t => names.Any(n => t.Name.Equals(n, StringComparison.OrdinalIgnoreCase)));

        var action = FindType("Action");
        var animation = FindType("Animation");
        var comedy = FindType("Comedy");
        var drama = FindType("Drama");
        var horror = FindType("Horror");
        var romance = FindType("Romance");
        var scifi = FindType("Sci-Fi", "Science Fiction");
        var fallback = drama ?? action ?? types.First();

        foreach (var movie in uncategorizedMovies)
        {
            var text = $"{movie.Name} {movie.Description}".ToLowerInvariant();
            var matched = new HashSet<MovieType>();

            if (text.Contains("love") || text.Contains("romance") || text.Contains("wedding") || text.Contains("heart"))
                if (romance != null) matched.Add(romance);

            if (text.Contains("bets") || text.Contains("crime") || text.Contains("fight") || text.Contains("action") || text.Contains("knight") || text.Contains("war") || text.Contains("battle"))
                if (action != null) matched.Add(action);

            if (text.Contains("lost") || text.Contains("mystery") || text.Contains("drama") || text.Contains("story") || text.Contains("family") || text.Contains("life"))
                if (drama != null) matched.Add(drama);

            if (text.Contains("space") || text.Contains("dune") || text.Contains("interstellar") || text.Contains("sci-fi") || text.Contains("future") || text.Contains("alien") || text.Contains("robot"))
                if (scifi != null) matched.Add(scifi);

            if (text.Contains("animat") || text.Contains("cartoon") || text.Contains("pixar") || text.Contains("disney") || text.Contains("anime") || text.Contains("nezha") || text.Contains("boy"))
                if (animation != null) matched.Add(animation);

            if (text.Contains("comedy") || text.Contains("funny") || text.Contains("laugh") || text.Contains("hilarious"))
                if (comedy != null) matched.Add(comedy);

            if (text.Contains("horror") || text.Contains("ghost") || text.Contains("haunted") || text.Contains("scary") || text.Contains("curse") || text.Contains("zombie"))
                if (horror != null) matched.Add(horror);

            if (matched.Count == 0)
                matched.Add(fallback);

            foreach (var t in matched)
                movie.Types.Add(t);
        }

        await db.SaveChangesAsync();
    }

    private static SeatLayout BuildSampleLayout(string name)
    {
        var layout = new SeatLayout
        {
            Name = name,
            TotalRow = 8,
            TotalColumn = 10,
            IsTemplate = false
        };

        var orchestra = new SeatSection { LayoutId = layout.Id, Name = SeatSectionLevel.Orchestra, PriceModifier = 0.00m, Color = "#3b82f6", DisplayOrder = 1 };
        var mezzanine = new SeatSection { LayoutId = layout.Id, Name = SeatSectionLevel.Mezzanine, PriceModifier = 3.00m, Color = "#a855f7", DisplayOrder = 2 };
        var balcony = new SeatSection { LayoutId = layout.Id, Name = SeatSectionLevel.Balcony, PriceModifier = 6.00m, Color = "#eab308", DisplayOrder = 3 };
        layout.Sections.AddRange([orchestra, mezzanine, balcony]);

        for (int r = 0; r < 8; r++)
        {
            for (int c = 0; c < 10; c++)
            {
                if (r == 0)
                {
                    layout.Seats.Add(new Seat { LayoutId = layout.Id, RowNum = r, ColNum = c, Type = SeatType.Screen, Label = "SCREEN" });
                    continue;
                }

                // Middle aisle at col 4 & 5? Keep col 4 as aisle on rows 1..6
                if (c == 4 && r < 7)
                {
                    layout.Seats.Add(new Seat { LayoutId = layout.Id, RowNum = r, ColNum = c, Type = SeatType.Aisle, Label = "" });
                    continue;
                }

                var section = r <= 2 ? orchestra : (r <= 5 ? mezzanine : balcony);
                var category = r == 7 ? SeatCategory.VIP : (r == 1 && (c == 0 || c == 9) ? SeatCategory.OKU : SeatCategory.Standard);
                var label = $"{(char)('A' + r - 1)}{c + 1}";

                layout.Seats.Add(new Seat
                {
                    LayoutId = layout.Id,
                    SectionId = section.Id,
                    RowNum = r,
                    ColNum = c,
                    Type = SeatType.Seat,
                    Category = category,
                    Label = label,
                    IsActive = true,
                    IsBroken = false
                });
            }
        }

        return layout;
    }
}