using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Models;
using VTS.Services;
using VTS.ViewModels.Vaccinations;

namespace VTS.Controllers;

[Authorize]
public class VaccinationsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IVaccinationService _vaccinationService;

    public VaccinationsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IVaccinationService vaccinationService)
    {
        _context = context;
        _userManager = userManager;
        _vaccinationService = vaccinationService;
    }

    public async Task<IActionResult> Index(int? petId = null, string? status = null)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdminOrVet = IsAdminOrVet();

        if (petId.HasValue && !isAdminOrVet)
        {
            var ownsPet = await _context.Pets.AnyAsync(p => p.Id == petId.Value && p.OwnerId == currentUserId);
            if (!ownsPet)
            {
                return Forbid();
            }
        }

        var records = await _vaccinationService.GetVaccinationsForUserAsync(
            currentUserId,
            isAdminOrVet,
            petId,
            status);

        // Özet sayaçları (kullanıcının yetkili olduğu tüm aşılar üzerinden)
        var allAccessible = await _vaccinationService.GetVaccinationsForUserAsync(
            currentUserId,
            isAdminOrVet,
            petId,
            statusFilter: null);

        var today = DateOnly.FromDateTime(DateTime.Today);
        ViewBag.TotalCount = allAccessible.Count;
        ViewBag.UpcomingCount = allAccessible.Count(v =>
            v.NextDueDate.HasValue && v.NextDueDate.Value >= today && v.NextDueDate.Value <= today.AddDays(30));
        ViewBag.OverdueCount = allAccessible.Count(v =>
            v.NextDueDate.HasValue && v.NextDueDate.Value < today);

        var petQuery = _context.Pets.AsQueryable();
        if (!isAdminOrVet)
        {
            petQuery = petQuery.Where(p => p.OwnerId == currentUserId);
        }

        var pets = await petQuery
            .Include(p => p.Owner)
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                Label = isAdminOrVet && p.Owner != null
                    ? $"{p.Name} ({p.Owner.FullName})"
                    : $"{p.Name} ({p.Species})"
            })
            .ToListAsync();

        ViewBag.Pets = new SelectList(pets, "Id", "Label", petId);
        ViewBag.SelectedPetId = petId;
        ViewBag.SelectedStatus = status;
        ViewBag.IsAdminOrVet = isAdminOrVet;

        return View(records);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var record = await _context.VaccinationRecords
            .Include(v => v.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(v => v.Veterinarian)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (record is null)
        {
            return NotFound();
        }

        if (!CanAccessRecord(record))
        {
            return Forbid();
        }

        ViewBag.StatusLabel = _vaccinationService.ComputeStatus(record.NextDueDate);
        return View(record);
    }

    public async Task<IActionResult> Create(int? petId = null)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdminOrVet = IsAdminOrVet();

        if (petId.HasValue && !isAdminOrVet)
        {
            var ownsPet = await _context.Pets.AnyAsync(p => p.Id == petId.Value && p.OwnerId == currentUserId);
            if (!ownsPet)
            {
                return Forbid();
            }
        }

        int? defaultVetId = null;
        if (User.IsInRole(AppRoles.Veterinarian))
        {
            defaultVetId = await _context.Veterinarians
                .Where(v => v.UserId == currentUserId)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
        }

        var model = new VaccinationFormViewModel
        {
            PetId = petId ?? 0,
            VeterinarianId = defaultVetId
        };

        await PopulateDropdownsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VaccinationFormViewModel model)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdminOrVet = IsAdminOrVet();

        var pet = await _context.Pets.FindAsync(model.PetId);
        if (pet is null)
        {
            ModelState.AddModelError(nameof(model.PetId), "Geçerli bir evcil hayvan seçiniz.");
        }
        else if (!isAdminOrVet && pet.OwnerId != currentUserId)
        {
            return Forbid();
        }

        var dateError = _vaccinationService.ValidateDates(model.AdministeredDate, model.NextDueDate);
        if (dateError is not null)
        {
            ModelState.AddModelError(string.Empty, dateError);
        }

        if (model.VeterinarianId.HasValue && !await _context.Veterinarians.AnyAsync(v => v.Id == model.VeterinarianId.Value))
        {
            ModelState.AddModelError(nameof(model.VeterinarianId), "Geçerli bir veteriner hekim seçiniz.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model);
            return View(model);
        }

        var record = new VaccinationRecord
        {
            PetId = model.PetId,
            VaccineName = model.VaccineName.Trim(),
            AdministeredDate = model.AdministeredDate,
            NextDueDate = model.NextDueDate,
            VeterinarianId = model.VeterinarianId,
            Notes = model.Notes?.Trim()
        };

        _context.VaccinationRecords.Add(record);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{record.VaccineName}\" aşı kaydı eklendi.";
        return RedirectToAction("Details", "Pets", new { id = record.PetId });
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var record = await _context.VaccinationRecords
            .Include(v => v.Pet)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (record is null)
        {
            return NotFound();
        }

        if (!CanAccessRecord(record))
        {
            return Forbid();
        }

        var model = new VaccinationFormViewModel
        {
            Id = record.Id,
            PetId = record.PetId,
            VaccineName = record.VaccineName,
            AdministeredDate = record.AdministeredDate,
            NextDueDate = record.NextDueDate,
            VeterinarianId = record.VeterinarianId,
            Notes = record.Notes
        };

        await PopulateDropdownsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VaccinationFormViewModel model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        var existing = await _context.VaccinationRecords
            .Include(v => v.Pet)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (existing is null)
        {
            return NotFound();
        }

        if (!CanAccessRecord(existing))
        {
            return Forbid();
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdminOrVet = IsAdminOrVet();

        var targetPet = await _context.Pets.FindAsync(model.PetId);
        if (targetPet is null)
        {
            ModelState.AddModelError(nameof(model.PetId), "Geçerli bir evcil hayvan seçiniz.");
        }
        else if (!isAdminOrVet && targetPet.OwnerId != currentUserId)
        {
            return Forbid();
        }

        var dateError = _vaccinationService.ValidateDates(model.AdministeredDate, model.NextDueDate);
        if (dateError is not null)
        {
            ModelState.AddModelError(string.Empty, dateError);
        }

        if (model.VeterinarianId.HasValue && !await _context.Veterinarians.AnyAsync(v => v.Id == model.VeterinarianId.Value))
        {
            ModelState.AddModelError(nameof(model.VeterinarianId), "Geçerli bir veteriner hekim seçiniz.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model);
            return View(model);
        }

        existing.PetId = model.PetId;
        existing.VaccineName = model.VaccineName.Trim();
        existing.AdministeredDate = model.AdministeredDate;
        existing.NextDueDate = model.NextDueDate;
        existing.VeterinarianId = model.VeterinarianId;
        existing.Notes = model.Notes?.Trim();

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{existing.VaccineName}\" aşı kaydı güncellendi.";
        return RedirectToAction(nameof(Details), new { id = existing.Id });
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var record = await _context.VaccinationRecords
            .Include(v => v.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(v => v.Veterinarian)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (record is null)
        {
            return NotFound();
        }

        if (!CanAccessRecord(record))
        {
            return Forbid();
        }

        return View(record);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var record = await _context.VaccinationRecords
            .Include(v => v.Pet)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (record is null)
        {
            return NotFound();
        }

        if (!CanAccessRecord(record))
        {
            return Forbid();
        }

        var petId = record.PetId;
        _context.VaccinationRecords.Remove(record);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{record.VaccineName}\" aşı kaydı silindi.";
        return RedirectToAction("Details", "Pets", new { id = petId });
    }

    private bool IsAdminOrVet() =>
        User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Veterinarian);

    private bool CanAccessRecord(VaccinationRecord record)
    {
        if (IsAdminOrVet())
        {
            return true;
        }

        var currentUserId = _userManager.GetUserId(User);
        return !string.IsNullOrEmpty(currentUserId)
            && record.Pet is not null
            && record.Pet.OwnerId == currentUserId;
    }

    private async Task PopulateDropdownsAsync(VaccinationFormViewModel model)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdminOrVet = IsAdminOrVet();

        var petQuery = _context.Pets.Include(p => p.Owner).AsQueryable();
        if (!isAdminOrVet)
        {
            petQuery = petQuery.Where(p => p.OwnerId == currentUserId);
        }

        var pets = await petQuery
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                Label = isAdminOrVet && p.Owner != null
                    ? $"{p.Name} ({p.Species} - {p.Owner.FullName})"
                    : $"{p.Name} ({p.Species})"
            })
            .ToListAsync();

        model.Pets = new SelectList(pets, "Id", "Label", model.PetId);

        var vets = await _context.Veterinarians
            .Where(v => v.IsActive)
            .OrderBy(v => v.FullName)
            .ToListAsync();

        model.Veterinarians = new SelectList(vets, "Id", "FullName", model.VeterinarianId);
    }
}
