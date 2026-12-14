namespace VTS.DTOs;

public class ServiceRevenueItemDto
{
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;
    public int TotalAppointments { get; set; }
    public int PendingCount { get; set; }
    public int ApprovedCount { get; set; }
    public int CompletedCount { get; set; }
    public decimal RealizedRevenue { get; set; }
    public decimal ProjectedRevenue { get; set; }
}

public class RevenueReportResponseDto
{
    public string? FromDate { get; set; }
    public string? ToDate { get; set; }
    public int? ClinicId { get; set; }
    public int TotalAppointments { get; set; }
    public decimal TotalRealizedRevenue { get; set; }
    public decimal TotalProjectedRevenue { get; set; }
    public List<ServiceRevenueItemDto> Items { get; set; } = new();
}
