using Microsoft.AspNetCore.Mvc;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using WebMS.Models.Entities.Commerce;
using WebMS.Models.Entities.Fnbs;

namespace WebMS.Models.ViewModels.Admin;

#nullable disable warnings

public class FnbIndexVM
{
    public List<FnbProduct> Items { get; set; } = [];
    public List<string> Categories { get; set; } = [];
    public string Search { get; set; } = "";
    public string SelectedCategory { get; set; } = "";
    public string SortBy { get; set; } = "name";
    public string SortDir { get; set; } = "asc";
    public int CurrentPage { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalCount { get; set; }
}