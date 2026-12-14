using Microsoft.EntityFrameworkCore;
using VTS.Data;
using VTS.DTOs;
using VTS.Models;

namespace VTS.Services;

public class ReportService : IReportService
{
    private readonly ApplicationDbContext _context;

    public ReportService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<RevenueReportResponseDto> GetServiceRevenueReportAsync(
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        int? clinicId = null)
    {
        var query = _context.Appointments
            .Include(a => a.VetService)
                .ThenInclude(s => s!.Clinic)
            .AsQueryable();

        if (fromDate.HasValue)
        {
            query = query.Where(a => a.AppointmentDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(a => a.AppointmentDate <= toDate.Value);
        }

        if (clinicId.HasValue)
        {
            query = query.Where(a => a.VetService != null && a.VetService.ClinicId == clinicId.Value);
        }

        var items = await query
            .GroupBy(a => new
            {
                a.VetServiceId,
                ServiceName = a.VetService!.Name,
                ClinicName = a.VetService.Clinic!.Name
            })
            .Select(g => new ServiceRevenueItemDto
            {
                ServiceId = g.Key.VetServiceId,
                ServiceName = g.Key.ServiceName,
                ClinicName = g.Key.ClinicName,
                TotalAppointments = g.Count(),
                PendingCount = g.Count(a => a.Status == AppointmentStatus.Pending),
                ApprovedCount = g.Count(a => a.Status == AppointmentStatus.Approved),
                CompletedCount = g.Count(a => a.Status == AppointmentStatus.Completed),
                RealizedRevenue = g
                    .Where(a => a.Status == AppointmentStatus.Completed)
                    .Sum(a => a.Price),
                ProjectedRevenue = g
                    .Where(a => a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Completed)
                    .Sum(a => a.Price)
            })
            .OrderByDescending(x => x.ProjectedRevenue)
            .ThenByDescending(x => x.TotalAppointments)
            .ToListAsync();

        return new RevenueReportResponseDto
        {
            FromDate = fromDate?.ToString("yyyy-MM-dd"),
            ToDate = toDate?.ToString("yyyy-MM-dd"),
            ClinicId = clinicId,
            TotalAppointments = items.Sum(x => x.TotalAppointments),
            TotalRealizedRevenue = items.Sum(x => x.RealizedRevenue),
            TotalProjectedRevenue = items.Sum(x => x.ProjectedRevenue),
            Items = items
        };
    }
}
