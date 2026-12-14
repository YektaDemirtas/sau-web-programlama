using VTS.DTOs;

namespace VTS.Services;

public interface IReportService
{
    Task<RevenueReportResponseDto> GetServiceRevenueReportAsync(
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        int? clinicId = null);
}
