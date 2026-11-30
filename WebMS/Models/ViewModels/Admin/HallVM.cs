using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Schedules;
using WebMS.Models.Entities.Seating;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class HallVM
{
    public Guid Id { get; set; }

    public string DisplayId => $"{Id.ToString("N")[..3]}...{Id.ToString("N")[^3..]}";

    [StringLength(255)]
    public string Name { get; set; }

    public DateTime CreatedAt { get; set; }

    [StringLength(100)]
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
