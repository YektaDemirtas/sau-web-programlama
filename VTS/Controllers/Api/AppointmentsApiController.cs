using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VTS.Constants;
using VTS.DTOs;
using VTS.Helpers;
using VTS.Models;
using VTS.Services;

namespace VTS.Controllers.Api;

[ApiController]
[Route("api/appointments")]
[Authorize]
public class AppointmentsApiController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAppointmentService _appointmentService;

    public AppointmentsApiController(
        UserManager<ApplicationUser> userManager,
        IAppointmentService appointmentService)
    {
        _userManager = userManager;
        _appointmentService = appointmentService;
    }

    // GET /api/appointments?status=Pending&date=2026-12-15
    [HttpGet]
    public async Task<ActionResult<List<AppointmentResponseDto>>> GetAll(
        [FromQuery] AppointmentStatus? status = null,
        [FromQuery] DateOnly? date = null)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);
        var isVet = User.IsInRole(AppRoles.Veterinarian);

        var list = await _appointmentService.GetAppointmentsForUserAsync(
            currentUserId,
            isAdmin,
            isVet,
            status,
            date);

        return Ok(list.Select(MapToDto).ToList());
    }

    // GET /api/appointments/{id}
    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentResponseDto>> GetById(int id)
    {
        var appointment = await _appointmentService.GetAppointmentDetailsAsync(id);
        if (appointment is null)
        {
            return NotFound(new { message = "Randevu bulunamadı." });
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAuthorized = User.IsInRole(AppRoles.Admin)
            || appointment.Pet?.OwnerId == currentUserId
            || appointment.Veterinarian?.UserId == currentUserId;

        if (!isAuthorized)
        {
            return Forbid();
        }

        return Ok(MapToDto(appointment));
    }

    // POST /api/appointments
    [HttpPost]
    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    public async Task<ActionResult<AppointmentResponseDto>> Create([FromBody] CreateAppointmentApiRequest request)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var result = await _appointmentService.CreateAppointmentAsync(
            new CreateAppointmentRequest
            {
                PetId = request.PetId,
                VetServiceId = request.VetServiceId,
                VeterinarianId = request.VeterinarianId,
                AppointmentDate = request.AppointmentDate,
                StartTime = request.StartTime,
                OwnerNotes = request.OwnerNotes
            },
            currentUserId,
            isAdmin);

        if (result.IsForbidden)
        {
            return Forbid();
        }

        if (!result.Succeeded || result.Appointment is null)
        {
            return BadRequest(new { message = result.ErrorMessage ?? "Randevu oluşturulamadı." });
        }

        var dto = MapToDto(result.Appointment);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    private static AppointmentResponseDto MapToDto(Appointment a) => new()
    {
        Id = a.Id,
        PetId = a.PetId,
        PetName = a.Pet?.Name ?? string.Empty,
        VetServiceId = a.VetServiceId,
        ServiceName = a.VetService?.Name ?? string.Empty,
        VeterinarianId = a.VeterinarianId,
        VeterinarianName = a.Veterinarian?.FullName ?? string.Empty,
        AppointmentDate = a.AppointmentDate.ToString("yyyy-MM-dd"),
        StartTime = a.StartTime.ToString("HH:mm"),
        EndTime = a.EndTime.ToString("HH:mm"),
        DurationMinutes = a.DurationMinutes,
        Price = a.Price,
        Status = AppointmentStatusHelper.ToTurkishName(a.Status),
        OwnerNotes = a.OwnerNotes,
        ExaminationNotes = a.ExaminationNotes
    };
}
