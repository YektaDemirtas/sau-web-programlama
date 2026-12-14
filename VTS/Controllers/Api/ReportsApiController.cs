using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VTS.Constants;
using VTS.DTOs;
using VTS.Services;

namespace VTS.Controllers.Api;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = AppRoles.Admin)]
public class ReportsApiController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsApiController(IReportService reportService)
    {
        _reportService = reportService;
    }

    // GET /api/reports/service-revenue?from=2026-01-01&to=2026-12-31&clinicId=1
    [HttpGet("service-revenue")]
    public async Task<ActionResult<RevenueReportResponseDto>> GetServiceRevenue(
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] int? clinicId = null)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
        {
            return BadRequest(new { message = "Başlangıç tarihi bitiş tarihinden büyük olamaz." });
        }

        var report = await _reportService.GetServiceRevenueReportAsync(from, to, clinicId);
        return Ok(report);
    }
}
