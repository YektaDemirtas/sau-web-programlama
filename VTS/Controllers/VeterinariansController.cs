using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Helpers;
using VTS.Models;
using VTS.ViewModels.Veterinarians;

namespace VTS.Controllers;

public class VeterinariansController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinariansController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index(int? clinicId = null, int? serviceId = null)
    {
        var query = _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .Include(v => v.Availabilities)
            .AsQueryable();

        if (clinicId.HasValue)
        {
            query = query.Where(v => v.ClinicId == clinicId.Value);
        }

        if (serviceId.HasValue)
        {
            query = query.Where(v => v.VeterinarianServices.Any(vs => vs.VetServiceId == serviceId.Value));
        }

        var veterinarians = await query
            .OrderBy(v => v.Clinic!.Name)
            .ThenBy(v => v.FullName)
            .ToListAsync();

        ViewBag.Clinics = new SelectList(
            await _context.Clinics.OrderBy(c => c.Name).ToListAsync(),
            "Id",
            "Name",
            clinicId);

        ViewBag.Services = new SelectList(
            await _context.VetServices.OrderBy(s => s.Name).ToListAsync(),
            "Id",
            "Name",
            serviceId);

        ViewBag.SelectedClinicId = clinicId;
        ViewBag.SelectedServiceId = serviceId;

        return View(veterinarians);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var veterinarian = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.VeterinarianServices)
                .ThenInclude(vs => vs.VetService)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (veterinarian is null)
        {
            return NotFound();
        }

        ViewBag.CanManageAvailability = CanManageVeterinarian(veterinarian);
        return View(veterinarian);
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Create(int? clinicId = null)
    {
        var model = new VeterinarianFormViewModel
        {
            ClinicId = clinicId ?? 0,
            IsActive = true
        };

        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianFormViewModel model)
    {
        var clinicExists = await _context.Clinics.AnyAsync(c => c.Id == model.ClinicId);
        if (!clinicExists)
        {
            ModelState.AddModelError(nameof(model.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        var hasEmail = !string.IsNullOrWhiteSpace(model.AccountEmail);
        var hasPassword = !string.IsNullOrWhiteSpace(model.AccountPassword);
        if (hasEmail != hasPassword)
        {
            ModelState.AddModelError(
                hasEmail ? nameof(model.AccountPassword) : nameof(model.AccountEmail),
                "Veteriner giriş hesabı açmak için e-posta ve şifre birlikte girilmelidir.");
        }

        if (hasEmail && await _userManager.FindByEmailAsync(model.AccountEmail!.Trim()) is not null)
        {
            ModelState.AddModelError(nameof(model.AccountEmail), "Bu e-posta adresi zaten sistemde kayıtlı.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateFormOptionsAsync(model);
            return View(model);
        }

        string? userId = null;
        if (hasEmail && hasPassword)
        {
            var email = model.AccountEmail!.Trim();
            var vetUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = model.FullName.Trim(),
                PhoneNumber = model.Phone?.Trim(),
                EmailConfirmed = true
            };

            var createUserResult = await _userManager.CreateAsync(vetUser, model.AccountPassword!);
            if (!createUserResult.Succeeded)
            {
                foreach (var error in createUserResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                await PopulateFormOptionsAsync(model);
                return View(model);
            }

            await _userManager.AddToRoleAsync(vetUser, AppRoles.Veterinarian);
            userId = vetUser.Id;
        }

        var veterinarian = new Veterinarian
        {
            ClinicId = model.ClinicId,
            UserId = userId,
            FullName = model.FullName.Trim(),
            Specialty = model.Specialty.Trim(),
            Bio = model.Bio?.Trim(),
            Phone = model.Phone?.Trim(),
            IsActive = model.IsActive
        };

        // Yalnızca seçilen kliniğe ait geçerli hizmetleri ata
        var validServiceIds = await _context.VetServices
            .Where(s => s.ClinicId == model.ClinicId && model.SelectedServiceIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToListAsync();

        foreach (var serviceId in validServiceIds)
        {
            veterinarian.VeterinarianServices.Add(new VeterinarianService
            {
                VetServiceId = serviceId
            });
        }

        _context.Veterinarians.Add(veterinarian);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{veterinarian.FullName}\" başarıyla eklendi. Şimdi haftalık müsaitlik saatlerini tanımlayabilirsiniz.";
        return RedirectToAction(nameof(Availabilities), new { id = veterinarian.Id });
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var veterinarian = await _context.Veterinarians
            .Include(v => v.User)
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (veterinarian is null)
        {
            return NotFound();
        }

        var model = new VeterinarianFormViewModel
        {
            Id = veterinarian.Id,
            ClinicId = veterinarian.ClinicId,
            FullName = veterinarian.FullName,
            Specialty = veterinarian.Specialty,
            Bio = veterinarian.Bio,
            Phone = veterinarian.Phone,
            IsActive = veterinarian.IsActive,
            LinkedAccountEmail = veterinarian.User?.Email,
            SelectedServiceIds = veterinarian.VeterinarianServices
                .Select(vs => vs.VetServiceId)
                .ToList()
        };

        await PopulateFormOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinarianFormViewModel model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        if (!await _context.Clinics.AnyAsync(c => c.Id == model.ClinicId))
        {
            ModelState.AddModelError(nameof(model.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        var existing = await _context.Veterinarians
            .Include(v => v.User)
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (existing is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            model.LinkedAccountEmail = existing.User?.Email;
            await PopulateFormOptionsAsync(model);
            return View(model);
        }

        existing.ClinicId = model.ClinicId;
        existing.FullName = model.FullName.Trim();
        existing.Specialty = model.Specialty.Trim();
        existing.Bio = model.Bio?.Trim();
        existing.Phone = model.Phone?.Trim();
        existing.IsActive = model.IsActive;

        // Hizmet eşleşmelerini güncelle (yalnızca seçili kliniğin hizmetleri)
        var validServiceIds = await _context.VetServices
            .Where(s => s.ClinicId == model.ClinicId && model.SelectedServiceIds.Contains(s.Id))
            .Select(s => s.Id)
            .ToHashSetAsync();

        var toRemove = existing.VeterinarianServices
            .Where(vs => !validServiceIds.Contains(vs.VetServiceId))
            .ToList();

        foreach (var item in toRemove)
        {
            existing.VeterinarianServices.Remove(item);
        }

        var existingServiceIds = existing.VeterinarianServices
            .Select(vs => vs.VetServiceId)
            .ToHashSet();

        foreach (var serviceId in validServiceIds.Where(sid => !existingServiceIds.Contains(sid)))
        {
            existing.VeterinarianServices.Add(new VeterinarianService
            {
                VeterinarianId = existing.Id,
                VetServiceId = serviceId
            });
        }

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{existing.FullName}\" bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id = existing.Id });
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var veterinarian = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.Appointments)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (veterinarian is null)
        {
            return NotFound();
        }

        return View(veterinarian);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var veterinarian = await _context.Veterinarians.FindAsync(id);
        if (veterinarian is null)
        {
            return NotFound();
        }

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.VeterinarianId == id);
        if (hasAppointments)
        {
            TempData["ErrorMessage"] = "Bu hekime ait randevu kayıtları bulunduğu için silinemez. Bunun yerine hekimi pasif duruma getirebilirsiniz.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        _context.Veterinarians.Remove(veterinarian);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{veterinarian.FullName}\" kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Veterinarian)]
    public async Task<IActionResult> Availabilities(int? id)
    {
        Veterinarian? veterinarian;

        if (id is null)
        {
            var currentUserId = _userManager.GetUserId(User);
            veterinarian = await _context.Veterinarians
                .Include(v => v.Clinic)
                .Include(v => v.Availabilities)
                .FirstOrDefaultAsync(v => v.UserId == currentUserId);
        }
        else
        {
            veterinarian = await _context.Veterinarians
                .Include(v => v.Clinic)
                .Include(v => v.Availabilities)
                .FirstOrDefaultAsync(v => v.Id == id);
        }

        if (veterinarian is null)
        {
            return NotFound();
        }

        if (!CanManageVeterinarian(veterinarian))
        {
            return Forbid();
        }

        var model = BuildAvailabilityViewModel(veterinarian);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Veterinarian)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAvailability(AvailabilityManageViewModel model)
    {
        var veterinarian = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == model.VeterinarianId);

        if (veterinarian is null)
        {
            return NotFound();
        }

        if (!CanManageVeterinarian(veterinarian))
        {
            return Forbid();
        }

        if (model.EndTime <= model.StartTime)
        {
            ModelState.AddModelError(nameof(model.EndTime), "Bitiş saati başlangıç saatinden sonra olmalıdır.");
        }

        if (veterinarian.Clinic is not null &&
            (model.StartTime < veterinarian.Clinic.OpeningTime || model.EndTime > veterinarian.Clinic.ClosingTime))
        {
            ModelState.AddModelError(
                string.Empty,
                $"Müsaitlik saatleri kliniğin çalışma saatleri ({veterinarian.Clinic.OpeningTime:HH:mm} - {veterinarian.Clinic.ClosingTime:HH:mm}) içinde olmalıdır.");
        }

        var hasOverlap = veterinarian.Availabilities.Any(a =>
            a.IsActive &&
            a.DayOfWeek == model.DayOfWeek &&
            model.StartTime < a.EndTime &&
            model.EndTime > a.StartTime);

        if (hasOverlap)
        {
            ModelState.AddModelError(
                string.Empty,
                $"{DayOfWeekHelper.ToTurkishName(model.DayOfWeek)} günü için girilen saat aralığı mevcut bir müsaitlik kaydıyla çakışıyor.");
        }

        if (!ModelState.IsValid)
        {
            var viewModel = BuildAvailabilityViewModel(veterinarian);
            viewModel.DayOfWeek = model.DayOfWeek;
            viewModel.StartTime = model.StartTime;
            viewModel.EndTime = model.EndTime;
            return View("Availabilities", viewModel);
        }

        var availability = new VeterinarianAvailability
        {
            VeterinarianId = veterinarian.Id,
            DayOfWeek = model.DayOfWeek,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            IsActive = true
        };

        _context.VeterinarianAvailabilities.Add(availability);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{DayOfWeekHelper.ToTurkishName(model.DayOfWeek)} ({model.StartTime:HH:mm} - {model.EndTime:HH:mm}) müsaitlik kaydı eklendi.";
        return RedirectToAction(nameof(Availabilities), new { id = veterinarian.Id });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Veterinarian)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAvailability(int availabilityId)
    {
        var availability = await _context.VeterinarianAvailabilities
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == availabilityId);

        if (availability is null || availability.Veterinarian is null)
        {
            return NotFound();
        }

        if (!CanManageVeterinarian(availability.Veterinarian))
        {
            return Forbid();
        }

        var vetId = availability.VeterinarianId;
        _context.VeterinarianAvailabilities.Remove(availability);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Müsaitlik kaydı silindi.";
        return RedirectToAction(nameof(Availabilities), new { id = vetId });
    }

    private bool CanManageVeterinarian(Veterinarian veterinarian)
    {
        if (User.IsInRole(AppRoles.Admin))
        {
            return true;
        }

        var currentUserId = _userManager.GetUserId(User);
        return User.IsInRole(AppRoles.Veterinarian)
            && !string.IsNullOrEmpty(currentUserId)
            && veterinarian.UserId == currentUserId;
    }

    private async Task PopulateFormOptionsAsync(VeterinarianFormViewModel model)
    {
        var clinics = await _context.Clinics
            .OrderBy(c => c.Name)
            .ToListAsync();

        model.Clinics = new SelectList(clinics, "Id", "Name", model.ClinicId);

        model.AvailableServices = await _context.VetServices
            .Include(s => s.Clinic)
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Name)
            .Select(s => new ServiceOptionViewModel
            {
                Id = s.Id,
                ClinicId = s.ClinicId,
                Name = s.Name,
                ClinicName = s.Clinic != null ? s.Clinic.Name : string.Empty,
                DurationMinutes = s.DurationMinutes,
                Price = s.Price
            })
            .ToListAsync();
    }

    private static AvailabilityManageViewModel BuildAvailabilityViewModel(Veterinarian veterinarian)
    {
        var opening = veterinarian.Clinic?.OpeningTime ?? new TimeOnly(9, 0);
        var closing = veterinarian.Clinic?.ClosingTime ?? new TimeOnly(18, 0);

        return new AvailabilityManageViewModel
        {
            VeterinarianId = veterinarian.Id,
            VeterinarianName = veterinarian.FullName,
            ClinicName = veterinarian.Clinic?.Name ?? string.Empty,
            ClinicOpeningTime = opening,
            ClinicClosingTime = closing,
            StartTime = opening,
            EndTime = closing,
            Availabilities = veterinarian.Availabilities
                .OrderBy(a => DayOfWeekHelper.GetSortOrder(a.DayOfWeek))
                .ThenBy(a => a.StartTime)
                .ToList()
        };
    }
}
