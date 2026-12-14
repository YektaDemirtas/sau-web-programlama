using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.DTOs;
using VTS.Models;
using VTS.Services;

namespace VTS.Controllers.Api;

[ApiController]
[Route("api/pets")]
[Authorize]
public class PetsApiController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IVaccinationService _vaccinationService;

    public PetsApiController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IVaccinationService vaccinationService)
    {
        _context = context;
        _userManager = userManager;
        _vaccinationService = vaccinationService;
    }

    // GET /api/pets/{id}/vaccinations
    [HttpGet("{id:int}/vaccinations")]
    public async Task<ActionResult<PetVaccinationReportDto>> GetVaccinations(int id)
    {
        var petMeta = await _context.Pets
            .Where(p => p.Id == id)
            .Select(p => new { p.Id, p.OwnerId })
            .FirstOrDefaultAsync();

        if (petMeta is null)
        {
            return NotFound(new { message = "Evcil hayvan bulunamadı." });
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdminOrVet = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Veterinarian);

        if (!isAdminOrVet && petMeta.OwnerId != currentUserId)
        {
            return Forbid();
        }

        var summary = await _vaccinationService.GetPetVaccinationSummaryAsync(id, currentUserId, isAdminOrVet);
        if (summary is null)
        {
            return NotFound(new { message = "Evcil hayvan bulunamadı." });
        }

        var dto = new PetVaccinationReportDto
        {
            PetId = summary.PetId,
            PetName = summary.PetName,
            Species = summary.Species,
            Breed = summary.Breed,
            AllVaccinations = summary.AllVaccinations.Select(MapRecord).ToList(),
            UpcomingVaccinations = summary.UpcomingVaccinations.Select(MapRecord).ToList(),
            OverdueVaccinations = summary.OverdueVaccinations.Select(MapRecord).ToList()
        };

        return Ok(dto);
    }

    private static VaccinationRecordDto MapRecord(VaccinationScheduleItem item) => new()
    {
        Id = item.Id,
        VaccineName = item.VaccineName,
        AdministeredDate = item.AdministeredDate.ToString("yyyy-MM-dd"),
        NextDueDate = item.NextDueDate?.ToString("yyyy-MM-dd"),
        VeterinarianName = item.VeterinarianName,
        Notes = item.Notes,
        Status = item.Status
    };
}
