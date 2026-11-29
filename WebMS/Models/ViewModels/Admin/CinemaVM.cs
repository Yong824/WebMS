using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Places;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class CinemaVM
{
    public Guid Id { get; set; }

    public string DisplayId => $"{Id.ToString("N")[..3]}...{Id.ToString("N")[^3..]}";

    [StringLength(255)]
    public string Name { get; set; }

    [StringLength(20)]
    [DisplayName("Phone Number")]
    public string PhoneNumber { get; set; }

    [StringLength(255)]
    [EmailAddress]
    public string Email { get; set; }

    [StringLength(255)]
    public string Address { get; set; }

    [StringLength(255)]
    public string? MerchantName { get; set; }

    public DateTime CreatedAt { get; set; }

    [StringLength(100)]
    public string? CreatedByUser{ get; set; }

    public List<Hall> Halls { get; set; } = [];
    public List<CinemaImage> Images { get; set; } = [];
    public CinemaImage? MainImage => Images?.FirstOrDefault(i => i.IsMain) ?? Images?.FirstOrDefault();

    public int HallCount => Halls.Count;
    public int ImageCount => Images.Count;
}


public class CinemaFormVM
{
    public Guid Id { get; set; }

    public bool IsEdit => Id != Guid.Empty;

    [StringLength(255)]
    public string Name { get; set; }

    [DisplayName("Phone Number")]
    [StringLength(12)]
    [RegularExpression(@"03-\d{8}|01\d-\d{7,8}", ErrorMessage = "Invalid {0} format.")]
    public string PhoneNumber { get; set; }

    [StringLength(255)]
    [EmailAddress]
    [RegularExpression(@"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", ErrorMessage = "Invalid {0} format.")]
    public string Email { get; set; }

    [StringLength(255)]
    public string Address { get; set; }

    public List<IFormFile> Images { get; set; } = [];
    public int MainImageIndex { get; set; } = -1;

    public List<CinemaImageVM> ExistingImages { get; set; } = [];
    public List<Guid> RemoveImageIds { get; set; } = [];   // ids the user marked for removal
}

public class CinemaImageVM
{
    public Guid Id { get; set; }
    public string FilePath { get; set; } = "";
    public bool IsMain { get; set; }
    public int SortOrder { get; set; }
}

public class CinemaDeleteVM
{
    public Guid Id { get; set; }
    public string Name { get; set; }

    public string? SearchName { get; set; }
    public string? Sort { get; set; }
    public string? Dir { get; set; }
    public int Page { get; set; } = 1;
}