using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Schedules;
using WebMS.Models.Entities.Seating;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class SeatLayoutVM
{
    public Guid Id { get; set; }
    public string DisplayId => $"{Id.ToString("N")[..3]}...{Id.ToString("N")[^3..]}";
    
    public string Name { get; set; }

    public int TotalRow { get; set; }

    public int TotalColumn { get; set; }

    public bool IsTemplate { get; set; } // if true means it is reusable template; false means the real seat layout of a hall

    public List<SeatSection> Sections { get; set; } = [];
    public List<Seat> Seats { get; set; } = [];

}

public class SeatLayoutDeleteVM
{
    public Guid Id { get; set; }
    public string? Name { get; set; }

    public TableParameterVM? TbParameter { get; set; }
}

public class LayoutFormVM
{
    // TODO: Validation
    public Guid? Id { get; set; }

    public Guid? HallId { get; set; }

    [StringLength(255)]
    public string Name { get; set; } = "New Layout";

    [StringLength(255)]
    public string? ReturnUrl { get; set; }

    public int TotalRow { get; set; }

    public int TotalColumn { get; set; }

    public bool IsTemplate { get; set; }

    public bool IsOngoing { get; set; }

    public bool IsNew => Id == Guid.Empty;

    public List<LayoutSectionVM> Sections { get; set; } = new();

    public List<LayoutCellVM> Cells { get; set; } = new();
}

public class LayoutSectionVM
{
    // TODO: Validation
    public Guid? Id { get; set; }

    [StringLength(255)]
    [Remote("CheckSection", "AdminSeatLayout", ErrorMessage = "Invalid {0}.")]
    public string LevelName { get; set; } // "Orchestra", "Mezzanine", etc.

    public decimal PriceModifier { get; set; }

    [StringLength(255)]
    public string Color { get; set; }

    public int DisplayOrder { get; set; }
}

public class LayoutCellVM
{
    // TODO: Validation
    public Guid? Id { get; set; }

    public int Row { get; set; }

    public int Col { get; set; }

    [StringLength(255)]
    [Remote("CheckSeat", "AdminSeatLayout", ErrorMessage = "Invalid {0}.")]
    public string Type { get; set; }       // "Seat", "Screen", "Aisle", etc.

    [StringLength(255)]
    [Remote("CheckCategory", "AdminSeatLayout", ErrorMessage = "Invalid {0}.")]
    public string? Category { get; set; }            // "Standard", "VIP", "OKU" (null if not a seat)

    [StringLength(255)]
    [Remote("CheckSection", "AdminSeatLayout", ErrorMessage = "Invalid {0}.")]
    public string? SectionLevel { get; set; }        // "Orchestra", "Mezzanine", etc. (null if not a seat)

    [StringLength(255)]
    public string? Label { get; set; }               // "A1", "Screen", "Exit 1"

    public bool IsBroken { get; set; }
}