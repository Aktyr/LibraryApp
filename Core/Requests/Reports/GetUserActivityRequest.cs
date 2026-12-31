namespace LibApp.Core.Requests.Reports;

public class GetUserActivityRequest : IGetRequest
{
    public bool OnlyWithOverdue { get; set; }  // Только должники
    public bool OnlyActive { get; set; }       // Только активные
    public DateTime? FromDate { get; set; }    // За период с
    public DateTime? ToDate { get; set; }      // За период по

    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; }
}
