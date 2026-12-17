using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Net.NetworkInformation;
using WebMS.Models.Entities.Movies;
using WebMS.Models.Entities.Places;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using X.PagedList.Extensions;
using System.Security.Claims;
using static System.Net.WebRequestMethods;

namespace WebMS.Controllers;

public class AdminMovieController (DB db, IWebHostEnvironment env, Helper hp) : Controller
{
    private Guid GetAdminId() => Guid.Parse(User.FindFirstValue("UserId")!);

    // Allowed image extensions
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Index(string? search, string? sort, string? dir, int page = 1)
    {
        // Search
        ViewBag.Search = search = search?.Trim() ?? "";
        var searched = db.Movies
            .Include(m => m.Images)
            .Include(m => m.Types)
            .Include(m => m.FavoriteMovies)
            .Include(m => m.UpdatedByUser)
            .Where(m => m.Name.Contains(search));

        // Sort
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        Func<Movie, object> fn = sort switch
        {
            "Id" => m => m.Id,
            "Name" => m => m.Name,
            "Description" => m => m.Description ?? "",
            "Director" => m => m.Director,
            "ReleaseAt" => m => m.ReleaseAt,
            "CreatedAt" => m => m.CreatedAt,
            "UpdatedAt" => m => m.UpdatedAt,
            "UpdatedByUser" => m => m.UpdatedByUser,
            "Duration" => m => m.Duration,
            "TrailerPath" => m => m.TrailerPath,
            "BasePrice" => m => m.BasePrice,
            "Status" => m => m.Status,
            "Rating" => m => m.Rating,
            _ => m => m.Name,
        };

        var sorted = dir == "des" ?
                     searched.OrderByDescending(fn) :
                     searched.OrderBy(fn);

        // Paging
        if (page < 1)
        {
            return RedirectToAction(null, new { search, sort, dir, page = 1 });
        }

        var vm = sorted.Select(m => new MovieVM
        {
            Id = m.Id,
            Name = m.Name,
            Description = m.Description,
            Director = m.Director,
            ReleaseAt = m.ReleaseAt,
            CreatedAt = m.CreatedAt,
            UpdatedAt = m.UpdatedAt,
            UpdatedByUser = m.UpdatedByUser,
            Duration = m.Duration,
            TrailerPath = m.TrailerPath,
            BasePrice = m.BasePrice,
            Status = m.Status,
            Rating = m.Rating,
            Images = m.Images,
            Types = m.Types,
            FavoriteMovies = m.FavoriteMovies,
        })
        .ToPagedList(page, 10);

        if (page > vm.PageCount && vm.PageCount > 0)
        {
            return RedirectToAction(null, new { search, sort, dir, page = vm.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_MovieTable", vm);
        }

        return View(vm);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Create(string? search, string? sort, string? dir, int page = 1)
    {
        var vm = new MovieFormVM
        {
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        PopulateDropdowns();
        return PartialView("_MovieForm", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MovieFormVM vm)
    {
        vm.Id = Guid.NewGuid();

        if (vm.RunEndAt < DateTime.Now)
        {
            ModelState.AddModelError("RunEndAt", "The time of run end at must be in the future.");
        }

        if (!CheckStatusEnum(vm.Status))
        {
            ModelState.AddModelError("Status", "Invalid status selected.");
        }

        if (!CheckRatingEnum(vm.Rating))
        {
            ModelState.AddModelError("Rating", "Invalid rating selected.");
        }

        if (!vm.TypeIds.Any())
        {
            ModelState.AddModelError("TypeIds", "Please select a movie type.");
        }
        else
        {
            foreach (var id in vm.TypeIds)
            {
                if (CheckType(id))
                {
                    ModelState.AddModelError("TypeIds", "Invalid movie type selected.");
                    break;
                }
            }
        }

        if (ModelState.IsValid)
        {
            db.Movies.Add(new()
            {
                Id = vm.Id,
                Name = vm.Name,
                Description = vm.Description,
                Director = vm.Director,
                ReleaseAt = vm.ReleaseAt,
                Duration = vm.Duration,
                TrailerPath = vm.TrailerPath,
                BasePrice = vm.BasePrice,
                Status = vm.Status,
                RunEndAt = vm.RunEndAt,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now,
                UpdatedByUserId = GetAdminId(),
                Types = GetTypesSelected(vm.TypeIds),
                Rating = vm.Rating,
            });

            // ─── Handle image uploads ───
            var saved = new List<string>();
            string idStr = vm.Id.ToString();
            var dir = Path.Combine("images", "movies", idStr);

            var physicalDir = Path.Combine(env.WebRootPath, dir);   // or Path.Combine("wwwroot", dir)
            Directory.CreateDirectory(physicalDir);
            try
            {
                int nextOrder = vm.MainImageIndex == 0 ? 1 : 0;

                for (int i = 0; i < vm.Images?.Count; i++)
                {
                    if (i > 20) break;
                    var f = hp.SavePhoto(vm.Images[i], dir, skipResize: true);
                    saved.Add(f);

                    bool isMain = (i == vm.MainImageIndex);

                    db.MovieImages.Add(new MovieImage
                    {
                        MovieId = vm.Id,
                        FilePath = $"images/movies/{idStr}/{f}",
                        Name = f,
                        IsMain = isMain,
                        SortOrder = isMain ? 0 : nextOrder++
                    });
                }

                await db.SaveChangesAsync();

                return Json(new
                {
                    success = true,
                    message = "Movie added successfully!",
                    search = vm.TbParameter?.Search,
                    sort = vm.TbParameter?.Sort,
                    dir = vm.TbParameter?.Dir,
                    page = vm.TbParameter?.Page
                });
            }
            catch
            {
                // delete the saved file in case failed to insert to database record
                foreach (var f in saved)
                {
                    hp.DeletePhoto(f, dir);
                }

                throw;
            }
        } 
        else 
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors
                        .Select(e => e.ErrorMessage)
                        .ToArray()
                );

            return BadRequest(new
            {
                success = false,
                errors
            });
        }
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Edit(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var m = db.Movies.Include(m => m.Images).Include(m => m.Types).FirstOrDefault(m => m.Id == id);

        if (m == null)
            return NotFound(new { message = $"Movie not found, id: {id}" });

        var vm = new MovieFormVM
        {
            Id = m.Id,
            Name = m.Name,
            Description = m.Description,
            Director = m.Director,
            ReleaseAt = m.ReleaseAt,
            Duration = m.Duration,
            TrailerPath = m.TrailerPath,
            BasePrice = m.BasePrice,
            Status = m.Status,
            RunEndAt = m.RunEndAt,
            TypeIds = GetTypeIds(m.Types),
            Rating = m.Rating,
            ExistingImages = m.Images
                .OrderBy(i => i.SortOrder)
                .Select(i => new MovieImageVM
                {
                    Id = i.Id,
                    FilePath = i.FilePath,
                    IsMain = i.IsMain,
                    SortOrder = i.SortOrder,
                })
                .ToList(),
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        PopulateDropdowns();
        return PartialView("_MovieForm", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(MovieFormVM vm)
    {
        var m = db.Movies.Include(m => m.Images).Include(m => m.Types).FirstOrDefault(m => m.Id == vm.Id);
        if (m == null)
            return NotFound(new { message = $"Movie not found, id: {vm.Id}" });

        if (vm.RunEndAt < DateTime.Now)
            ModelState.AddModelError("RunEndAt", "The time of run end at must be in the future.");

        if (!CheckStatusEnum(vm.Status))
            ModelState.AddModelError("Status", "Invalid status selected.");

        if (!CheckRatingEnum(vm.Rating))
            ModelState.AddModelError("Rating", "Invalid rating selected.");

        if (m.Duration != vm.Duration)
        {
            var scheduleError = await ValidateMovieSchedule(vm.Id,vm.Duration);

            if (scheduleError != null)
                ModelState.AddModelError("Duration", scheduleError);
        }

        if (!vm.TypeIds.Any())
        {
            ModelState.AddModelError("TypeIds", "Please select a movie type.");
        }
        else
        {
            foreach (var id in vm.TypeIds)
            {
                if (CheckType(id))
                {
                    ModelState.AddModelError("TypeIds", "Invalid movie type selected.");
                    break;
                }
            }
        }

        // Find images belonging to this movie only
        var removed = m.Images
            .Where(i => vm.RemoveImageIds.Contains(i.Id))
            .ToList();
        var remaining = m.Images.Except(removed).OrderBy(i => i.SortOrder).ToList();

        int totalImages = remaining.Count + (vm.Images?.Count ?? 0);

        if (totalImages > 20)
            ModelState.AddModelError("Images", "Maximum 20 images.");

        if (vm.Images is { Count: > 0 })
        {
            if (vm.MainImageIndex < -1 || vm.MainImageIndex >= totalImages)
                ModelState.AddModelError("MainImageIndex", "Invalid main image selection.");

            foreach (var f in vm.Images)
            {
                var err = hp.ValidatePhoto(f);  // only validate new image, skip old/existed image
                if (!string.IsNullOrEmpty(err))
                {
                    ModelState.AddModelError("Images", err);
                }
            }
        }

        if (ModelState.IsValid)
        {
            m.Name = vm.Name;
            m.Description = vm.Description;
            m.Director = vm.Director;
            m.ReleaseAt = vm.ReleaseAt;
            m.Duration = vm.Duration;
            m.TrailerPath = vm.TrailerPath;
            m.BasePrice = vm.BasePrice;
            m.Status = vm.Status;
            m.RunEndAt = vm.RunEndAt;
            m.CreatedAt = DateTime.Now;
            m.UpdatedAt = DateTime.Now;
            m.UpdatedByUserId = GetAdminId();
            m.Types = GetTypesSelected(vm.TypeIds);
            m.Rating = vm.Rating;

            // Remove Movie Images
            db.MovieImages.RemoveRange(removed);

            var saved = new List<string>();
            string idStr = vm.Id.ToString();
            var dir = Path.Combine("images", "movies", idStr);

            var physicalDir = Path.Combine(env.WebRootPath, dir);   // or Path.Combine("wwwroot", dir)
            Directory.CreateDirectory(physicalDir);

            try
            {
                int nextOrder = remaining.Count > 0
                    ? remaining.Max(i => i.SortOrder) + 1
                    : 0;

                // Update existing images
                for (int i = 0; i < remaining.Count; i++)
                    remaining[i].IsMain = i == vm.MainImageIndex;

                // Insert new images
                for (int i = 0; i < (vm.Images?.Count ?? 0); i++)
                {
                    var f = hp.SavePhoto(vm.Images![i], dir, skipResize: true);
                    saved.Add(f);

                    db.MovieImages.Add(new MovieImage
                    {
                        MovieId = m.Id,
                        FilePath = $"images/movies/{idStr}/{f}",
                        Name = f,
                        IsMain = (remaining.Count + i) == vm.MainImageIndex,
                        SortOrder = nextOrder++
                    });
                }

                await db.SaveChangesAsync();

                foreach (var img in removed)
                    hp.DeletePhoto(img.Name, $"images/movies/{idStr}");

                return Json(new
                {
                    success = true,
                    message = "Movies updated successfully!",
                    search = vm.TbParameter?.Search,
                    sort = vm.TbParameter?.Sort,
                    dir = vm.TbParameter?.Dir,
                    page = vm.TbParameter?.Page
                });
            }
            catch
            {
                // delete the saved file in case failed to insert to database record
                foreach (var f in saved)
                {
                    hp.DeletePhoto(f, $"images/movies/{idStr}");
                }

                throw;
            }

        }
        else
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors
                        .Select(e => e.ErrorMessage)
                        .ToArray()
                );

            return BadRequest(new
            {
                success = false,
                errors
            });
        }

    }


    [Authorize(Roles = "Admin")]
    public IActionResult Delete(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var m = db.Movies.Find(id);

        if (m == null)
            return NotFound(new { message = $"Movie not found, id: {id}" });

        var vm = new MovieDeleteVM
        {
            Id = m.Id,
            Name = m.Name,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_DeleteMovie", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(MovieDeleteVM vm)
    {
        var m = db.Movies.Find(vm.Id);
        if (m == null)
            return NotFound(new { message = $"Movie not found, id: {vm.Id}" });

        string id = m.Id.ToString();

        if (ModelState.IsValid)
        {
            db.Movies.Remove(m);

            try
            {
                await db.SaveChangesAsync();
                DeleteMovieFolder(id);
            }
            catch (Exception)
            {
                return NotFound(new { message = "Failed to delete movie. Please try again." });
            }
        }

        return RedirectToAction(nameof(Index), new
        {
            name = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }

    [Authorize(Roles = "Admin")]
    public bool CheckStatusEnum(MovieStatus status)
    {
        return Enum.IsDefined(status);
    }
    [Authorize(Roles = "Admin")]
    public bool CheckRatingEnum(MovieRating rating)
    {
        return Enum.IsDefined(rating);
    }
    [Authorize(Roles = "Admin")]
    public bool CheckStatus(string s)
    {
        return string.IsNullOrEmpty(s) || Enum.GetNames<MovieStatus>().Contains(s, StringComparer.Ordinal);
    }
    [Authorize(Roles = "Admin")]
    public bool CheckRating(string s)
    {
        return string.IsNullOrEmpty(s) || Enum.GetNames<MovieRating>().Contains(s, StringComparer.Ordinal);
    }
    [Authorize(Roles = "Admin")]
    public bool CheckType(Guid id)
    {
        return !db.MovieTypes.Any(t => t.Id == id);
    }
    [Authorize(Roles = "Admin")]
    public bool CheckUrl(string? str)
    {
        var s = str?.ToString();
        if (string.IsNullOrWhiteSpace(s)) return true;

        return Uri.TryCreate(s, UriKind.Absolute, out var uri)
               && uri.Scheme == Uri.UriSchemeHttps;
    }
    [Authorize(Roles = "Admin")]
    public bool CheckDuration(int dur, Guid id, bool isEdit)
    {
        if (!isEdit) return true;
        return ValidateMovieSchedule(id, dur) != null;
    }

    private List<MovieType> GetTypesSelected(List<Guid> ids)
    {
        if (ids.Count == 0) return [];

        return db.MovieTypes
                 .Where(t => ids.Contains(t.Id))
                 .ToList();
    }

    private List<Guid> GetTypeIds(List<MovieType> types)
    {
        if (types == null || types.Count == 0)
            return [];

        return types
            .Select(t => t.Id)
            .ToList();
    }

    private void PopulateDropdowns()
    {
        ViewBag.MovieTypes = new MultiSelectList(
            db.MovieTypes.OrderBy(t => t.Name).ToList(),
            "Id", "Name");
        ViewBag.MovieStatuses = new SelectList(Enum.GetValues(typeof(MovieStatus)));
        ViewBag.MovieRatings = new SelectList(Enum.GetValues(typeof(MovieRating)));

    }

    private void DeleteMovieFolder(string movieId)
    {
        var folder = Path.Combine(
            env.WebRootPath,
            "images",
            "movies",
            movieId
        );

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private async Task<string?> ValidateMovieSchedule(Guid movieId, int newDuration)
    {
        const int cleaningMinutes = 15;

        // Get all schedules belonging to this movie.
        var affectedSchedules = await db.Schedules
            .Include(s => s.Hall)
            .Where(s => s.MovieId == movieId)
            .ToListAsync();

        if (affectedSchedules.Count == 0)
            return null;

        var hallIds = affectedSchedules
            .Select(s => s.HallId)
            .Distinct()     // remove duplicate hall id
            .ToList();

        // Get schedules belonging to other movies in the same halls.
        var otherSchedules = await db.Schedules
            .Where(s => hallIds.Contains(s.HallId) && s.MovieId != movieId)
            .ToListAsync();

        // Calculate proposed time intervals.
        foreach (var current in affectedSchedules)
        {
            var newEndTime = current.Showtime.AddMinutes(newDuration);
            var occupiedUntil = newEndTime.AddMinutes(cleaningMinutes);

            // Check against schedules of other movies.
            foreach (var other in otherSchedules.Where(s => s.HallId == current.HallId))
            {
                var otherOccupiedUntil = other.EndTime.AddMinutes(cleaningMinutes);

                bool conflict = current.Showtime < otherOccupiedUntil && other.Showtime < occupiedUntil;

                if (conflict)
                {
                    return $"Changing the movie duration will cause a schedule conflict in hall {current.Hall.Name}.";
                }
            }
        }

        // Also check schedules of the same movie against each other.
        for (int i = 0; i < affectedSchedules.Count; i++)
        {
            for (int j = i + 1; j < affectedSchedules.Count; j++)
            {
                var first = affectedSchedules[i];
                var second = affectedSchedules[j];

                if (first.HallId != second.HallId)
                    continue;

                var firstEnd = first.Showtime.AddMinutes(newDuration).AddMinutes(cleaningMinutes);

                var secondEnd = second.Showtime.AddMinutes(newDuration).AddMinutes(cleaningMinutes);

                bool conflict = first.Showtime < secondEnd && second.Showtime < firstEnd;

                if (conflict)
                {
                    return "Changing the movie duration will cause overlapping schedules in the same hall.";
                }
            }
        }

        return null;
    }

    // ----- MOVIE TYPE -------------------------------------------------------------
    [Authorize(Roles = "Admin")]
    public IActionResult MovieType(string? search, string? sort, string? dir, int page = 1)
    {
        // Search
        ViewBag.Search = search = search?.Trim() ?? "";
        var searched = db.MovieTypes.Include(m => m.Movies).Where(m => m.Name.Contains(search));

        // Sort
        ViewBag.Sort = sort;
        ViewBag.Dir = dir;

        Func<MovieType, object> fn = sort switch
        {
            "Id" => m => m.Id,
            "Name" => m => m.Name,
            "Description" => m => m.Description ?? "",
            "CreatedAt" => m => m.CreatedAt,
            "Movie" => m => m.Movies?.Count ?? 0,
            _ => m => m.Name,
        };

        var sorted = dir == "des" ?
                     searched.OrderByDescending(fn) :
                     searched.OrderBy(fn);

        // Paging
        if (page < 1)
        {
            return RedirectToAction(null, new { search, sort, dir, page = 1 });
        }

        var vm = sorted.Select(m => new MovieTypeVM
        {
            Id = m.Id,
            Name = m.Name,
            Description = m.Description,
            CreatedAt = m.CreatedAt,
            Movies = m.Movies.ToList()
        })
        .ToPagedList(page, 10);

        if (page > vm.PageCount && vm.PageCount > 0)
        {
            return RedirectToAction(null, new { search, sort, dir, page = vm.PageCount });
        }

        if (Request.IsAjax())
        {
            return PartialView("_MovieTypeTable", vm);
        }

        return View(vm);
    }


    [Authorize(Roles = "Admin")]
    public IActionResult CreateMovieType(string? search, string? sort, string? dir, int page = 1)
    {
        var vm = new MovieTypeFormVM
        {
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };
        return PartialView("_MovieTypeForm", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateMovieType(MovieTypeFormVM vm)
    {
        vm.Id = Guid.NewGuid();
        vm.Name = vm.Name.Trim();
        vm.Description = vm.Description.Trim();


        if (ModelState.IsValid)
        {
            db.MovieTypes.Add(new()
            {
                Id = vm.Id,
                Name = vm.Name,
                Description = vm.Description,
                CreatedAt = DateTime.Now
            });

            await db.SaveChangesAsync();

            return Json(new
            {
                success = true,
                message = "Movie type added successfully!",
                search = vm.TbParameter?.Search,
                sort = vm.TbParameter?.Sort,
                dir = vm.TbParameter?.Dir,
                page = vm.TbParameter?.Page
            });
        }
        else
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors
                        .Select(e => e.ErrorMessage)
                        .ToArray()
                );

            return BadRequest(new
            {
                success = false,
                errors
            });
        }
    }

    [Authorize(Roles = "Admin")]
    public IActionResult EditMovieType(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var m = db.MovieTypes.Find(id);

        if (m == null)
            return NotFound(new { message = $"Movie Type not found, id: {id}" });

        var vm = new MovieTypeFormVM
        {
            Id = m.Id,
            Name = m.Name,
            Description = m.Description,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_MovieTypeForm", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> EditMovieType(MovieTypeFormVM vm)
    {
        vm.Name = vm.Name.Trim();
        vm.Description = vm.Description.Trim();

        var m = db.MovieTypes.Find(vm.Id);
        if (m == null)
            return NotFound(new { message = $"Movie type not found, id: {vm.Id}" });

        if (ModelState.IsValid)
        {
            m.Name = vm.Name;
            m.Description = vm.Description;

            await db.SaveChangesAsync();

            return Json(new
            {
                success = true,
                message = "Movie type updated successfully!",
                search = vm.TbParameter?.Search,
                sort = vm.TbParameter?.Sort,
                dir = vm.TbParameter?.Dir,
                page = vm.TbParameter?.Page
            });
        }
        else
        {
            var errors = ModelState
                .Where(x => x.Value!.Errors.Count > 0)
                .ToDictionary(
                    x => x.Key,
                    x => x.Value!.Errors
                        .Select(e => e.ErrorMessage)
                        .ToArray()
                );

            return BadRequest(new
            {
                success = false,
                errors
            });
        }

    }

    [Authorize(Roles = "Admin")]
    public IActionResult DeleteMovieType(Guid id, string? search, string? sort, string? dir, int page = 1)
    {
        var m = db.MovieTypes.Find(id);

        if (m == null)
            return NotFound(new { message = $"Movie Type not found, id: {id}" });

        var vm = new MovieTypeDeleteVM
        {
            Id = m.Id,
            Name = m.Name,
            TbParameter = new TableParameterVM
            {
                Search = search,
                Sort = sort,
                Dir = dir,
                Page = page
            }
        };

        return PartialView("_DeleteMovieType", vm);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMovieType(MovieTypeDeleteVM vm)
    {
        var m = db.MovieTypes.Find(vm.Id);
        if (m == null)
            return NotFound(new { message = $"Movie type not found, id: {vm.Id}" });

        if (ModelState.IsValid)
        {
            db.MovieTypes.Remove(m);
            await db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(MovieType), new
        {
            name = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }

}