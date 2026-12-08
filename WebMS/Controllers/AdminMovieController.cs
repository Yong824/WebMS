using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities.Movies;
using WebMS.Models.Entities.Places;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;
using X.PagedList.Extensions;

namespace WebMS.Controllers;

public class AdminMovieController (DB db, IWebHostEnvironment env) : Controller
{

    // Allowed image extensions
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

    public async Task<IActionResult> Index(string? search, string? sort, string? dir, int page = 1)
    {
        // Search
        ViewBag.Search = search = search?.Trim() ?? "";
        var searched = db.Movies.Where(m => m.Name.Contains(search));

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


    ////TODO: [Authorize]
    //public IActionResult Create(string? search, string? sort, string? dir, int page = 1)
    //{
    //    var vm = new CinemaFormVM
    //    {
    //        TbParameter = new TableParameterVM
    //        {
    //            Search = search,
    //            Sort = sort,
    //            Dir = dir,
    //            Page = page
    //        }
    //    };
    //    return PartialView("_CinemaForm", vm);
    //}

    ////TODO: [Authorize]
    //[HttpPost]
    //public async Task<IActionResult> Create(CinemaFormVM vm)
    //{
    //    vm.Id = Guid.NewGuid();
    //    vm.Name = vm.Name.Trim();
    //    vm.Address = vm.Address.Trim();
    //    vm.Email = hp.GetMail(vm.Email);                // validation
    //    vm.PhoneNumber = hp.GetPhone(vm.PhoneNumber);   // validation

    //    if (string.IsNullOrEmpty(vm.Email))
    //    {
    //        ModelState.AddModelError("Email", "Invalid email address.");
    //    }

    //    if (string.IsNullOrEmpty(vm.PhoneNumber))
    //    {
    //        ModelState.AddModelError("PhoneNumber", "Invalid phone number.");
    //    }

    //    if (vm.Images is { Count: > 0 })
    //    {
    //        if (vm.MainImageIndex < -1 || vm.MainImageIndex >= vm.Images.Count)
    //            ModelState.AddModelError("MainImageIndex", "Invalid main image selection.");

    //        foreach (var f in vm.Images)
    //        {
    //            var err = hp.ValidatePhoto(f);
    //            if (!string.IsNullOrEmpty(err))
    //            {
    //                ModelState.AddModelError("Images", err);
    //            }
    //        }
    //    }

    //    if (ModelState.IsValid)
    //    {
    //        db.Cinemas.Add(new()
    //        {
    //            Id = vm.Id,
    //            Name = vm.Name,
    //            PhoneNumber = vm.PhoneNumber,
    //            Email = vm.Email,
    //            Address = vm.Address,
    //            CreatedAt = DateTime.Now
    //            // TODO: created by
    //        });

    //        var saved = new List<string>();
    //        try
    //        {
    //            int nextOrder = vm.MainImageIndex == 0 ? 1 : 0;

    //            for (int i = 0; i < vm.Images?.Count; i++)
    //            {
    //                if (i > 20) break;
    //                var f = hp.SavePhoto(vm.Images[i], "images/cinemas");
    //                saved.Add(f);

    //                bool isMain = (i == vm.MainImageIndex);

    //                db.CinemaImages.Add(new CinemaImage
    //                {
    //                    CinemaId = vm.Id,
    //                    FilePath = $"images/cinemas/{f}",
    //                    Name = f,
    //                    IsMain = isMain,
    //                    SortOrder = isMain ? 0 : nextOrder++
    //                });
    //            }

    //            await db.SaveChangesAsync();

    //            return Json(new
    //            {
    //                success = true,
    //                message = "Cinema added successfully!",
    //                search = vm.TbParameter?.Search,
    //                sort = vm.TbParameter?.Sort,
    //                dir = vm.TbParameter?.Dir,
    //                page = vm.TbParameter?.Page
    //            });
    //        }
    //        catch
    //        {
    //            // delete the saved file in case failed to insert to database record
    //            foreach (var f in saved)
    //            {
    //                hp.DeletePhoto(f, "images/cinemas");
    //            }

    //            throw;
    //        }

    //    }
    //    else
    //    {
    //        var errors = ModelState
    //            .Where(x => x.Value!.Errors.Count > 0)
    //            .ToDictionary(
    //                x => x.Key,
    //                x => x.Value!.Errors
    //                    .Select(e => e.ErrorMessage)
    //                    .ToArray()
    //            );

    //        return BadRequest(new
    //        {
    //            success = false,
    //            errors
    //        });
    //    }

    //}

    ////TODO: [Authorize]
    //public IActionResult Edit(Guid id, string? search, string? sort, string? dir, int page = 1)
    //{
    //    var cinema = db.Cinemas.Include(c => c.Images).FirstOrDefault(c => c.Id == id);

    //    if (cinema == null)
    //        return NotFound(new { message = $"Cinema not found, id: {id}" });

    //    var vm = new CinemaFormVM
    //    {
    //        Id = cinema.Id,
    //        Name = cinema.Name,
    //        PhoneNumber = cinema.PhoneNumber,
    //        Email = cinema.Email,
    //        Address = cinema.Address,
    //        ExistingImages = cinema.Images
    //            .OrderBy(i => i.SortOrder)
    //            .Select(i => new CinemaImageVM
    //            {
    //                Id = i.Id,
    //                FilePath = i.FilePath,
    //                IsMain = i.IsMain,
    //                SortOrder = i.SortOrder,
    //            })
    //            .ToList(),
    //        TbParameter = new TableParameterVM
    //        {
    //            Search = search,
    //            Sort = sort,
    //            Dir = dir,
    //            Page = page
    //        }
    //    };

    //    return PartialView("_CinemaForm", vm);
    //}

    ////TODO: [Authorize]
    //[HttpPost]
    //public async Task<IActionResult> Edit(CinemaFormVM vm)
    //{
    //    vm.Name = vm.Name.Trim();
    //    vm.Address = vm.Address.Trim();
    //    vm.Email = hp.GetMail(vm.Email);
    //    vm.PhoneNumber = hp.GetPhone(vm.PhoneNumber);

    //    if (string.IsNullOrEmpty(vm.Email))
    //    {
    //        ModelState.AddModelError("Email", "Invalid email address.");
    //    }

    //    if (string.IsNullOrEmpty(vm.PhoneNumber))
    //    {
    //        ModelState.AddModelError("PhoneNumber", "Invalid phone number.");
    //    }

    //    var cinema = db.Cinemas.Include(c => c.Images).FirstOrDefault(c => c.Id == vm.Id);
    //    if (cinema == null)
    //        return NotFound(new { message = $"Cinema not found, id: {vm.Id}" });

    //    // Find images belonging to this cinema only
    //    var removed = cinema.Images
    //        .Where(i => vm.RemoveImageIds.Contains(i.Id))
    //        .ToList();
    //    var remaining = cinema.Images.Except(removed).ToList();

    //    int totalImages = remaining.Count + (vm.Images?.Count ?? 0);

    //    if (totalImages > 20)
    //        ModelState.AddModelError("Images", "Maximum 20 images.");

    //    if (vm.Images is { Count: > 0 })
    //    {
    //        if (vm.MainImageIndex < -1 || vm.MainImageIndex >= totalImages)
    //            ModelState.AddModelError("MainImageIndex", "Invalid main image selection.");

    //        foreach (var f in vm.Images)
    //        {
    //            var err = hp.ValidatePhoto(f);  // only validate new image, skip old/existed image
    //            if (!string.IsNullOrEmpty(err))
    //            {
    //                ModelState.AddModelError("Images", err);
    //            }
    //        }
    //    }

    //    if (ModelState.IsValid)
    //    {
    //        cinema.Name = vm.Name;
    //        cinema.PhoneNumber = vm.PhoneNumber;
    //        cinema.Email = vm.Email;
    //        cinema.Address = vm.Address;

    //        // Remove Cinema Image
    //        db.CinemaImages.RemoveRange(removed);

    //        var saved = new List<string>();

    //        try
    //        {
    //            int nextOrder = remaining.Count > 0
    //                ? remaining.Max(i => i.SortOrder) + 1
    //                : 0;

    //            // Update existing images
    //            for (int i = 0; i < remaining.Count; i++)
    //                remaining[i].IsMain = i == vm.MainImageIndex;

    //            // Insert new images
    //            for (int i = 0; i < (vm.Images?.Count ?? 0); i++)
    //            {
    //                var f = hp.SavePhoto(vm.Images![i], "images/cinemas");
    //                saved.Add(f);

    //                db.CinemaImages.Add(new CinemaImage
    //                {
    //                    CinemaId = cinema.Id,
    //                    FilePath = $"images/cinemas/{f}",
    //                    Name = f,
    //                    IsMain = (remaining.Count + i) == vm.MainImageIndex,
    //                    SortOrder = nextOrder++
    //                });
    //            }

    //            await db.SaveChangesAsync();

    //            foreach (var img in removed)
    //                hp.DeletePhoto(img.Name, "images/cinemas");

    //            return Json(new
    //            {
    //                success = true,
    //                message = "Cinema updated successfully!",
    //                search = vm.TbParameter?.Search,
    //                sort = vm.TbParameter?.Sort,
    //                dir = vm.TbParameter?.Dir,
    //                page = vm.TbParameter?.Page
    //            });
    //        }
    //        catch
    //        {
    //            // delete the saved file in case failed to insert to database record
    //            foreach (var f in saved)
    //            {
    //                hp.DeletePhoto(f, "images/cinemas");
    //            }

    //            throw;
    //        }

    //    }
    //    else
    //    {
    //        var errors = ModelState
    //            .Where(x => x.Value!.Errors.Count > 0)
    //            .ToDictionary(
    //                x => x.Key,
    //                x => x.Value!.Errors
    //                    .Select(e => e.ErrorMessage)
    //                    .ToArray()
    //            );

    //        return BadRequest(new
    //        {
    //            success = false,
    //            errors
    //        });
    //    }

    //}



    /*
        public IActionResult Create()
        {
            PopulateDropdowns();
            return View(new CreateMovieVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateMovieVM model)
        {
            if (!ModelState.IsValid)
            {
                PopulateDropdowns();
                return View(model);
            }

            var movie = new Movie
            {
                Id = Guid.NewGuid(),
                Name = model.Name,
                Description = model.Description,
                Director = model.Director,
                ReleaseAt = model.ReleaseAt,
                Duration = model.Duration,
                TrailerPath = model.TrailerPath,
                TypeId = model.MovieTypeId, // TODO: model.MovieTypeId change to model.TypeId (align with model)
                Rating = model.Rating,
                BasePrice = model.BasePrice,
                CreatedAt = DateTime.UtcNow
            };

            // ─── Handle image uploads ───
            if (model.Images != null && model.Images.Count > 0)
            {
                // Each movie gets its own folder: /uploads/movies/{movieId}/
                var relativeDir = Path.Combine("images", "movies", movie.Id.ToString());
                var absoluteDir = Path.Combine(env.WebRootPath, relativeDir);
                Directory.CreateDirectory(absoluteDir);

                var sortOrder = 0;  // TODO: movie image ordering
                foreach (var file in model.Images)
                {
                    if (file == null || file.Length == 0) continue;

                    // Validate extension
                    var ext = Path.GetExtension(file.FileName);
                    if (!AllowedExtensions.Contains(ext)) continue;

                    // Optional: size limit (5 MB)
                    if (file.Length > 5 * 1024 * 1024) continue;

                    // Unique filename to prevent overwrites and path traversal
                    var uniqueName = $"{Guid.NewGuid()}{ext.ToLowerInvariant()}";
                    var absolutePath = Path.Combine(absoluteDir, uniqueName);

                    using (var stream = System.IO.File.Create(absolutePath))
                    {
                        await file.CopyToAsync(stream);
                    }

                    movie.Images.Add(new MovieImage
                    {
                        Id = Guid.NewGuid(),
                        MovieId = movie.Id,
                        Name = Path.GetFileName(file.FileName),  // original name for display
                        FilePath = $"/images/movies/{movie.Id}/{uniqueName}",   // file path of image
                        SortOrder = sortOrder,
                        IsPrimary = sortOrder == 0  // first uploaded = cover
                    });
                    sortOrder++;
                }
            }

            db.Movies.Add(movie);
            await db.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

    */



    //TODO: [Authorize]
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

    //TODO: [Authorize]
    [HttpPost]
    public async Task<IActionResult> Delete(MovieDeleteVM vm)
    {
        var m = db.Movies.Find(vm.Id);
        if (m == null)
            return NotFound(new { message = $"Movie not found, id: {vm.Id}" });

        var hasActiveSchedule = await db.Schedules.AnyAsync(s =>
            s.MovieId == vm.Id &&
            s.EndTime > DateTime.Now
        );

        if (hasActiveSchedule)
        {
            return BadRequest(new
            {
                success = false,
                message = "Cannot delete this movie because it has ongoing or upcoming schedules."
            });
        }

        if (ModelState.IsValid)
        {
            db.Movies.Remove(m);
            await db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index), new
        {
            name = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }


    public bool CheckStatus(MovieStatus status)
    {
        return Enum.IsDefined(status);
    }
    public bool CheckRating(MovieRating rating)
    {
        return Enum.IsDefined(rating);
    }

    public bool CheckRating(string s)
    {
        return string.IsNullOrEmpty(s) || Enum.GetNames<SeatType>().Contains(s, StringComparer.Ordinal);
    }

    public bool CheckCategory(string? s)
    {
        return string.IsNullOrEmpty(s) || Enum.GetNames<SeatCategory>().Contains(s, StringComparer.Ordinal);
    }

    private void PopulateDropdowns()
    {
        ViewBag.MovieTypes = new SelectList(
            db.MovieTypes.OrderBy(t => t.Name).ToList(),
            "Id", "Name");
    }

    // ----- MOVIE TYPE -------------------------------------------------------------
    public IActionResult MovieTypes(string? search, string? sort, string? dir, int page = 1)
    {
        // Search
        ViewBag.Search = search = search?.Trim() ?? "";
        var searched = db.MovieTypes.Where(m => m.Name.Contains(search));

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
            Movies = m.Movies,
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

    //TODO: [Authorize]
    [HttpPost]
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

    //TODO: [Authorize]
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

    //TODO: [Authorize]
    [HttpPost]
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

        return RedirectToAction(nameof(MovieTypes), new
        {
            name = vm.TbParameter?.Search,
            sort = vm.TbParameter?.Sort,
            dir = vm.TbParameter?.Dir,
            page = vm.TbParameter?.Page
        });
    }

}