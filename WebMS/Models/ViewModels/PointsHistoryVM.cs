namespace WebMS.Models.ViewModels;

public class PointsHistoryPageVM
{
    public int LoyaltyPoints { get; set; }
    public List<PointsHistoryItemVM> Items { get; set; } = [];
}

public class PointsHistoryItemVM
{
    public bool IsEarned { get; set; }
    public int Points { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime Date { get; set; }
}