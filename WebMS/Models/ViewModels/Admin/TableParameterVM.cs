namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class TableParameterVM
{
    public string? Search { get; set; }
    public string? Sort { get; set; }
    public string? Dir { get; set; }
    public int Page { get; set; } = 1;
}
