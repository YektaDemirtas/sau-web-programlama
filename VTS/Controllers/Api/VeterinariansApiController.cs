using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VTS.Data;
using VTS.DTOs;
using VTS.Helpers;
using VTS.Services;

namespace VTS.Controllers.Api;

[ApiController]
[Route("api/veterinarians")]
public class VeterinariansApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly IAppointmentService _appointmentService;

    public VeterinariansApiController(
        ApplicationDbContext context,
        IAppointmentService appointmentService)
    {
        _context = context;
        _appointmentService = appointmentService;
    }

    // GET /api/veterinarians?clinicId=1&serviceId=1&specialty=Cerrahi
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<List<VeterinarianSummaryDto>>> GetAll(
        [FromQuery] int? clinicId = null,
        [FromQuery] int? serviceId = null,
        [FromQuery] string? specialty = null,
        [FromQuery] bool onlyActive = true)
    {
        var query = _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .Include(v => v.Availabilities)
            .AsQueryable();

        if (onlyActive)
        {
            query = query.Where(v => v.IsActive);
        }

        if (clinicId.HasValue)
        {
            query = query.Where(v => v.ClinicId == clinicId.Value);
        }

        if (serviceId.HasValue)
        {
            query = query.Where(v => v.VeterinarianServices.Any(vs => vs.VetServiceId == serviceId.Value));
        }

        if (!string.IsNullOrWhiteSpace(specialty))
        {
            var term = specialty.Trim().ToLower();
            query = query.Where(v => v.Specialty.ToLower().Contains(term));
        }

        var vets = await query
            .OrderBy(v => v.FullName)
            .ToListAsync();

        var result = vets.Select(MapToSummaryDto).ToList();
        return Ok(result);
    }

    // GET /api/veterinarians/{id}
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<VeterinarianSummaryDto>> GetById(int id)
    {
        var vet = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (vet is null)
        {
            return NotFound(new { message = "Veteriner hekim bulunamadı." });
        }

        return Ok(MapToSummaryDto(vet));
    }

    // GET /api/veterinarians/available?serviceId=1&date=2026-12-15
    [HttpGet("available")]
    [AllowAnonymous]
    public async Task<ActionResult<ServiceAvailabilityResponseDto>> GetAvailable(
        [FromQuery] int serviceId,
        [FromQuery] DateOnly? date)
    {
        if (serviceId <= 0)
        {
            return BadRequest(new { message = "Geçerli bir hizmet ID (serviceId) belirtilmelidir." });
        }

        var targetDate = date ?? DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        var availability = await _appointmentService.GetAvailableSlotsAsync(serviceId, targetDate);

        if (!availability.Found)
        {
            return NotFound(new { message = availability.Message ?? "Hizmet bulunamadı." });
        }

        if (targetDate < DateOnly.FromDateTime(DateTime.Today))
        {
            return BadRequest(new { message = availability.Message });
        }

        var dto = new ServiceAvailabilityResponseDto
        {
            ServiceId = availability.ServiceId,
            ServiceName = availability.ServiceName,
            DurationMinutes = availability.DurationMinutes,
            Price = availability.Price,
            Date = availability.Date.ToString("yyyy-MM-dd"),
            Message = availability.Message,
            Veterinarians = availability.Veterinarians.Select(v => new AvailableVeterinarianSlotsDto
            {
                VeterinarianId = v.VeterinarianId,
                VeterinarianName = v.VeterinarianName,
                Specialty = v.Specialty,
                ClinicName = v.ClinicName,
                AvailableTimes = v.AvailableTimes.Select(t => t.ToString("HH:mm")).ToList()
            }).ToList()
        };

        return Ok(dto);
    }

    private static VeterinarianSummaryDto MapToSummaryDto(Models.Veterinarian vet) => new()
    {
        Id = vet.Id,
        FullName = vet.FullName,
        Specialty = vet.Specialty,
        Phone = vet.Phone,
        ClinicId = vet.ClinicId,
        ClinicName = vet.Clinic?.Name ?? string.Empty,
        IsActive = vet.IsActive,
        Services = vet.VeterinarianServices
            .Where(vs => vs.VetService != null)
            .Select(vs => vs.VetService!.Name)
            .OrderBy(name => name)
            .ToList(),
        WeeklyAvailabilities = vet.Availabilities
            .Where(a => a.IsActive)
            .OrderBy(a => DayOfWeekHelper.GetSortOrder(a.DayOfWeek))
            .ThenBy(a => a.StartTime)
            .Select(a => new AvailabilitySlotDto
            {
                Day = DayOfWeekHelper.ToTurkishName(a.DayOfWeek),
                StartTime = a.StartTime.ToString("HH:mm"),
                EndTime = a.EndTime.ToString("HH:mm")
            })
            .ToList()
    };
}
