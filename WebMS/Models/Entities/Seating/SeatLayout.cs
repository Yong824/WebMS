using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Net.NetworkInformation;
using WebMS.Models.Entities.Places;
using WebMS.Models.Enums;
using WebMS.Models.ViewModels.Admin;

#nullable disable warnings

namespace WebMS.Models.Entities.Seating;

public class SeatLayout
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(255)]
    public string Name { get; set; } 

    public int TotalRow { get; set; }

    public int TotalColumn { get; set; }

    public bool IsTemplate { get; set; } // if true means it is reusable template; false means the real seat layout of a hall

    public List<SeatSection> Sections { get; set; } = [];
    public List<Seat> Seats { get; set; } = [];

}

