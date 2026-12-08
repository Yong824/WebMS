using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using WebMS.Models.Entities;
using WebMS.Models.Entities.Seating;
using WebMS.Models.Entities.Places;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;

namespace WebMS.Services;

public class SeatLayoutService (DB db)
{

    public LayoutFormVM CreateNewLayout(bool isTemplate, Guid? hallId, string? returnUrl = "/AdminSeatLayout")
    {
        string defaultName = isTemplate ? "New Template" : "New Hall Layout";
        if (hallId.HasValue && hallId != Guid.Empty)
        {

            var h = db.Halls.Find(hallId);

            if (h != null)
                defaultName = h.Name + "Layout";
        }

        var vm = new LayoutFormVM
        {
            IsTemplate = isTemplate,
            HallId = hallId,
            Name = defaultName,
            TotalRow = 8,
            TotalColumn = 10,
            ReturnUrl = returnUrl
        };

        // get all seat section as a list
        vm.Sections = Enum.GetValues<SeatSectionLevel>()
            .Select(level => new LayoutSectionVM
            {
                LevelName = level.ToString(),
                PriceModifier = level.GetDefaultModifier(),
                Color = level.GetDefaultColor(),
                DisplayOrder = level.GetDefaultDisplayOrder()
            })
            .OrderBy(s => s.DisplayOrder)
            .ToList();

        // Default cells: row 0 = Screen, rest = Seats in Orchestra
        for (int r = 0; r < 8; r++)
        {
            for (int c = 0; c < 10; c++)
            {
                if (r == 0)
                {
                    vm.Cells.Add(new LayoutCellVM
                    {
                        Row = r,
                        Col = c,
                        Type = "Screen",
                        Label = "SCREEN",
                        IsBroken = false
                    });
                }
                else
                {
                    var label = $"{ToRowLabel(r)}{c + 1}";
                    vm.Cells.Add(new LayoutCellVM
                    {
                        Row = r,
                        Col = c,
                        Type = "Seat",
                        Category = "Standard",
                        SectionLevel = "Orchestra",
                        Label = label,
                        IsBroken = false
                    });
                }
            }
        }

        return vm;
    }
    
    public LayoutFormVM CloneTemplate(SeatLayout l, Guid hallId, string returnUrl = "/AdminSeatLayout")
    {
        if (l == null || hallId == Guid.Empty) 
            return null!;

        var h = db.Halls.Find(hallId);

        if (h == null)
            return null!;

        Console.WriteLine("Id: " + l.Id);

        return new LayoutFormVM
        {
            Name = h.Name + " Layout",
            TotalRow = l.TotalRow,
            TotalColumn = l.TotalColumn,
            IsTemplate = false,
            IsOngoing = false,
            ReturnUrl = returnUrl,
            HallId = hallId,
            Sections = l.Sections
                .OrderBy(s => s.Name)
                .Select(s => new LayoutSectionVM
                {
                    LevelName = s.Name.ToString(),
                    PriceModifier = s.PriceModifier,
                    Color = s.Color,
                    DisplayOrder = s.DisplayOrder
                }).ToList(),
            Cells = l.Seats.Select(s => new LayoutCellVM
            {
                Row = s.RowNum,
                Col = s.ColNum,
                Type = s.Type.ToString(),
                Category = s.Category?.ToString(),
                SectionLevel = s.Section?.Name.ToString(),
                Label = s.Label,
                IsBroken = s.IsBroken
            }).ToList()
        };

    }

    public async Task<LayoutFormVM?> EditCurrLayout(SeatLayout l, string returnUrl = "/AdminSeatLayout")    // TODO: Pass in object directly
    {
        if (l == null) return null;

        var isOngoing = await db.Schedules
            .AnyAsync(s =>
                s.Hall.SeatLayoutId == l.Id &&
                s.EndTime > DateTime.Now);

        var hall = await db.Halls.FirstOrDefaultAsync(h => h.SeatLayoutId == l.Id);

        Console.WriteLine("Id: " + l.Id);

        return new LayoutFormVM
        {
            Id = l.Id,
            IsOngoing = isOngoing,
            Name = l.Name,
            TotalRow = l.TotalRow,
            TotalColumn = l.TotalColumn,
            IsTemplate = l.IsTemplate,
            ReturnUrl = returnUrl,
            HallId = hall?.Id,
            Sections = l.Sections
                .OrderBy(s => s.Name)
                .Select(s => new LayoutSectionVM
                {
                    Id = s.Id,
                    LevelName = s.Name.ToString(),
                    PriceModifier = s.PriceModifier,
                    Color = s.Color,
                    DisplayOrder = s.DisplayOrder
                }).ToList(),
            Cells = l.Seats.Select(s => new LayoutCellVM
            {
                Id = s.Id,
                Row = s.RowNum,
                Col = s.ColNum,
                Type = s.Type.ToString(),
                Category = s.Category?.ToString(),
                SectionLevel = s.Section?.Name.ToString(),
                Label = s.Label,
                IsBroken = s.IsBroken
            }).ToList()
        };
    }

    public async Task<Guid> SaveLayout(LayoutFormVM vm, Guid userId)
    {
        if (vm.TotalRow <= 0 || vm.TotalColumn <= 0)
            throw new InvalidOperationException("Grid must be at least 1×1.");

        using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            SeatLayout layout;

            if (vm.Id.HasValue)
            {
                // ─── UPDATE: delete existing children, replace ───
                layout = await db.SeatLayouts
                    .Include(l => l.Sections)
                    .Include(l => l.Seats)
                    .FirstOrDefaultAsync(l => l.Id == vm.Id.Value)
                    ?? throw new InvalidOperationException("Layout not found.");
            }
            else
            {
                // ─── CREATE ───
                layout = new SeatLayout { Id = Guid.NewGuid() };
                db.SeatLayouts.Add(layout);
            }

            layout.Name = vm.Name;
            layout.TotalRow = vm.TotalRow;
            layout.TotalColumn = vm.TotalColumn;
            layout.IsTemplate = vm.IsTemplate;

            // Save sections, keep a map so seats can reference them
            var sectionMap = new Dictionary<SeatSectionLevel, SeatSection>();
            foreach (var s in vm.Sections)
            {
                if (!Enum.TryParse<SeatSectionLevel>( s.LevelName, true, out var level) || !Enum.IsDefined(level))
                {
                    throw new InvalidOperationException(
                        $"Invalid section level: {s.LevelName}");
                }

                var section = layout.Sections.FirstOrDefault(x => x.Name == level);
                if (section == null)
                {
                    // Create new section
                    section = new SeatSection
                    {
                        Id = Guid.NewGuid(),
                        Name = level,
                        LayoutId = layout.Id
                    };

                    db.SeatSections.Add(section);
                }

                section.PriceModifier = s.PriceModifier;
                section.Color = s.Color;
                section.DisplayOrder = s.DisplayOrder;

                sectionMap[level] = section;
            }

            var originalSeats = layout.Seats.ToList();
            var retainedSeatIds = new HashSet<Guid>();  // Faster than list

            // Save seats (skip empty cells — no row needed)
            foreach (var c in vm.Cells)
            {
                Seat? seat = null;

                // 1. Find by ID if supplied
                if (c.Id.HasValue && c.Id.Value != Guid.Empty)
                {
                    seat = layout.Seats.Find(s => s.Id == c.Id.Value);

                    if (seat == null)
                        throw new InvalidOperationException(
                            "Invalid seat ID or seat does not belong to this layout.");
                }
                else
                {
                    // 2. Find by row and col if no ID
                    seat = layout.Seats.FirstOrDefault(s => s.RowNum == c.Row && s.ColNum == c.Col);
                }

                if (seat == null)
                {
                    seat = new Seat
                    {
                        Id = Guid.NewGuid(),
                        LayoutId = layout.Id
                    };

                    db.Seats.Add(seat);
                }

                retainedSeatIds.Add(seat.Id);

                seat.RowNum = c.Row;
                seat.ColNum = c.Col;
                seat.Type = Enum.Parse<SeatType>(c.Type);
                seat.Category = string.IsNullOrEmpty(c.Category) ? null : Enum.Parse<SeatCategory>(c.Category);
                seat.SectionId = string.IsNullOrEmpty(c.SectionLevel) ? null : sectionMap[Enum.Parse<SeatSectionLevel>(c.SectionLevel)].Id;
                seat.Label = c.Label ?? "Empty";
                seat.IsBroken = c.IsBroken;

                // 5. Reactivate existing inactive seat
                seat.IsActive = true;

            }

            foreach (var oldSeat in originalSeats)
            {
                if (!retainedSeatIds.Contains(oldSeat.Id))
                {
                    // Keep the record for historical references
                    oldSeat.IsActive = false;
                }
            }

            // If this is a hall layout, ensure Hall.SeatLayoutId is set
            if (vm.HallId.HasValue)
            {
                var hall = await db.Halls.FindAsync(vm.HallId.Value);
                if (hall != null && hall.SeatLayoutId != layout.Id)
                {
                    hall.SeatLayoutId = layout.Id;
                }
            }

            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return layout.Id;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public static string ToRowLabel(int r)
    {
        if (r < 1)
            throw new ArgumentOutOfRangeException(nameof(r));

        string result = "";

        while (r > 0)
        {
            r--;
            result = (char)('A' + r % 26) + result;
            r /= 26;
        }

        return result;
    }

}