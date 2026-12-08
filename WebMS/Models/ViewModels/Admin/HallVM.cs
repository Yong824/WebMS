using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Schedules;
using WebMS.Models.Entities.Seating;
using WebMS.Models.Enums;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class HallVM
{
    public Guid Id { get; set; }
    public string DisplayId => $"{Id.ToString("N")[..3]}...{Id.ToString("N")[^3..]}";
    
    public string Name { get; set; }

    public DateTime CreatedAt { get; set; }
    public string? CreatedByUser{ get; set; }

    public string Cinema { get; set; }
    public HallSeatLayoutVM? SeatLayout { get; set; }

    public int PendingSchedules { get; set; }
}


public class HallSeatLayoutVM
{
    public Guid Id { get; set; }
    public string Name { get; set; }
}

public class HallFormVM
{
    public Guid Id { get; set; }

    public bool IsEdit => Id != Guid.Empty;

    [StringLength(255)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a cinema.")]
    public Guid CinemaId { get; set; }

    public HallLayoutAction? LayoutAction { get; set; }

    public Guid? LayoutId { get; set; }

    public TableParameterVM? TbParameter { get; set; }
}

public class HallDeleteVM
{
    public Guid Id { get; set; }
    public string? Name { get; set; }

    public TableParameterVM? TbParameter { get; set; }
}
