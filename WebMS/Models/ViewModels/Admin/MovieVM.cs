using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using WebMS.Models.Entities.Movies;
using WebMS.Models.Entities.Places;
using WebMS.Models.Entities.Users;
using WebMS.Models.Enums;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

// TODO: Movie
public class MovieVM
{
    public Guid Id { get; set; }
    public string DisplayId => $"{Id.ToString("N")[..3]}...{Id.ToString("N")[^3..]}";

    public string Name { get; set; }
    public string Description { get; set; }
    public string Director { get; set; }

    public DateOnly ReleaseAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public User? UpdatedByUser { get; set; }


    public int Duration { get; set; }
    public string? TrailerPath { get; set; }
    public decimal BasePrice { get; set; }

    public MovieStatus Status { get; set; }
    public MovieRating Rating { get; set; }

    public List<MovieImage> Images { get; set; } = [];
    public MovieImage? MainImage => Images?.FirstOrDefault(i => i.IsMain) ?? Images?.FirstOrDefault();

    public List<MovieType> Types { get; set; } = [];

    public List<FavoriteMovie> FavoriteMovies { get; set; } = [];
    public int FavoriteBy => FavoriteMovies.Count;

}

public class MovieFormVM
{
    public Guid Id { get; set; }

    public bool IsEdit => Id != Guid.Empty;

    [StringLength(255)]
    public string Name { get; set; }

    [StringLength(1000)]
    public string Description { get; set; }

    [StringLength(255)]
    public string Director { get; set; }

    [DataType(DataType.Date)]
    [DisplayName("Release Date")]
    public DateOnly ReleaseAt { get; set; } = DateTime.Now.ToDateOnly();

    [DisplayName("Run End Date")]
    public DateTime? RunEndAt { get; set; } = DateTime.Now.Date;

    [DisplayName("Duration (minutes)")]
    [Range(30, 14440, ErrorMessage = "Invalid {0}.")]
    [Remote("CheckDuration", "AdminMovie", AdditionalFields = nameof(Id) + "," + nameof(IsEdit), ErrorMessage = "Invalid {0}.")]
    public int Duration { get; set; }

    [MaxLength(500)]
    [DisplayName("Trailer URL (optional)")]
    [Remote("CheckUrl", "AdminMovie", ErrorMessage = "Invalid {0}.")]
    [Url(ErrorMessage = "Please enter a valid video URL.")]
    public string? TrailerPath { get; set; }

    [Range(typeof(decimal), "0.00", "9999.99", ErrorMessage = "Invalid {0}.")]
    [Column(TypeName = "decimal(6,2)")]
    public decimal BasePrice { get; set; }

    [Remote("CheckStatus", "AdminMovie", ErrorMessage = "Invalid {0}.")]
    public MovieStatus Status { get; set; }

    [Remote("CheckRating", "AdminMovie", ErrorMessage = "Invalid {0}.")]
    public MovieRating Rating { get; set; }

    public List<IFormFile> Images { get; set; } = [];
    public int MainImageIndex { get; set; } = -1;

    public List<MovieImageVM> ExistingImages { get; set; } = [];
    public List<Guid> RemoveImageIds { get; set; } = [];   // ids the user marked for removal

    [Display(Name = "Movie Types")]
    [MinLength(1, ErrorMessage = "Select at least one movie type.")]
    public List<Guid> TypeIds { get; set; } = [];

    public TableParameterVM? TbParameter { get; set; }

}

public class MovieImageVM
{
    public Guid Id { get; set; }
    public string FilePath { get; set; } = "";
    public bool IsMain { get; set; }
    public int SortOrder { get; set; }
}

public class MovieDeleteVM
{
    public Guid Id { get; set; }

    public string? Name { get; set; }

    public TableParameterVM? TbParameter { get; set; }
}

public class MovieTypeVM
{
    public Guid Id { get; set; }
    public string DisplayId => $"{Id.ToString("N")[..3]}...{Id.ToString("N")[^3..]}";

    public string Name { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<Movie> Movies { get; set; } = [];
    public int MovieCount => Movies.Count;

}


public class MovieTypeFormVM
{
    public Guid Id { get; set; }

    public bool IsEdit => Id != Guid.Empty;

    [StringLength(255)]
    public string Name { get; set; }

    [StringLength(1000)]
    public string Description { get; set; }

    public TableParameterVM? TbParameter { get; set; }
}

public class MovieTypeDeleteVM
{
    public Guid Id { get; set; }

    public string? Name { get; set; }

    public TableParameterVM? TbParameter { get; set; }
}