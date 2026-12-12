using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Models;
using VTS.ViewModels.Pets;

namespace VTS.Controllers;

[Authorize]
public class PetsController : Controller
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaxPhotoBytes = 2 * 1024 * 1024; // 2 MB

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _environment;

    public PetsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment environment)
    {
        _context = context;
        _userManager = userManager;
        _environment = environment;
    }

    public async Task<IActionResult> Index(string? search = null)
    {
        var currentUserId = _userManager.GetUserId(User);
        var isAdminOrVet = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Veterinarian);

        var query = _context.Pets
            .Include(p => p.Owner)
            .Include(p => p.Vaccinations)
            .AsQueryable();

        // Üye yalnızca kendi evcil hayvanlarını görür
        if (!isAdminOrVet)
        {
            query = query.Where(p => p.OwnerId == currentUserId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.Species.ToLower().Contains(term) ||
                p.Breed.ToLower().Contains(term) ||
                (p.Owner != null && p.Owner.FullName.ToLower().Contains(term)));
        }

        var pets = await query
            .OrderBy(p => p.Name)
            .ToListAsync();

        ViewBag.Search = search;
        ViewBag.IsAdminOrVet = isAdminOrVet;
        return View(pets);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var pet = await _context.Pets
            .Include(p => p.Owner)
            .Include(p => p.Vaccinations.OrderByDescending(v => v.AdministeredDate))
                .ThenInclude(v => v.Veterinarian)
            .Include(p => p.Appointments.OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.StartTime))
                .ThenInclude(a => a.Veterinarian)
            .Include(p => p.Appointments)
                .ThenInclude(a => a.VetService)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (pet is null)
        {
            return NotFound();
        }

        if (!CanViewPet(pet))
        {
            return Forbid();
        }

        ViewBag.CanModify = CanModifyPet(pet);
        return View(pet);
    }

    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    public async Task<IActionResult> Create()
    {
        var model = new PetFormViewModel();
        if (User.IsInRole(AppRoles.Admin))
        {
            await PopulateOwnersDropdownAsync(model);
        }

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetFormViewModel model)
    {
        ValidateBirthDate(model.BirthDate);
        ValidatePhoto(model.PhotoFile);

        var ownerId = await ResolveOwnerIdForCreateAsync(model);
        if (string.IsNullOrEmpty(ownerId))
        {
            ModelState.AddModelError(nameof(model.OwnerId), "Geçerli bir hayvan sahibi seçiniz.");
        }

        if (!ModelState.IsValid)
        {
            if (User.IsInRole(AppRoles.Admin))
            {
                await PopulateOwnersDropdownAsync(model);
            }
            return View(model);
        }

        string? photoUrl = null;
        if (model.PhotoFile is not null)
        {
            photoUrl = await SavePhotoAsync(model.PhotoFile);
        }

        var pet = new Pet
        {
            OwnerId = ownerId!,
            Name = model.Name.Trim(),
            Species = model.Species.Trim(),
            Breed = model.Breed.Trim(),
            BirthDate = model.BirthDate,
            WeightKg = model.WeightKg,
            Notes = model.Notes?.Trim(),
            PhotoUrl = photoUrl
        };

        _context.Pets.Add(pet);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{pet.Name}\" başarıyla kaydedildi.";
        return RedirectToAction(nameof(Details), new { id = pet.Id });
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var pet = await _context.Pets.FindAsync(id);
        if (pet is null)
        {
            return NotFound();
        }

        if (!CanModifyPet(pet))
        {
            return Forbid();
        }

        var model = new PetFormViewModel
        {
            Id = pet.Id,
            OwnerId = pet.OwnerId,
            Name = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            BirthDate = pet.BirthDate,
            WeightKg = pet.WeightKg,
            Notes = pet.Notes,
            ExistingPhotoUrl = pet.PhotoUrl
        };

        if (User.IsInRole(AppRoles.Admin))
        {
            await PopulateOwnersDropdownAsync(model);
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        var existing = await _context.Pets.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        if (!CanModifyPet(existing))
        {
            return Forbid();
        }

        ValidateBirthDate(model.BirthDate);
        ValidatePhoto(model.PhotoFile);

        if (User.IsInRole(AppRoles.Admin) && !string.IsNullOrWhiteSpace(model.OwnerId))
        {
            var ownerExists = await _context.Users.AnyAsync(u => u.Id == model.OwnerId);
            if (!ownerExists)
            {
                ModelState.AddModelError(nameof(model.OwnerId), "Geçerli bir hayvan sahibi seçiniz.");
            }
        }

        if (!ModelState.IsValid)
        {
            model.ExistingPhotoUrl = existing.PhotoUrl;
            if (User.IsInRole(AppRoles.Admin))
            {
                await PopulateOwnersDropdownAsync(model);
            }
            return View(model);
        }

        existing.Name = model.Name.Trim();
        existing.Species = model.Species.Trim();
        existing.Breed = model.Breed.Trim();
        existing.BirthDate = model.BirthDate;
        existing.WeightKg = model.WeightKg;
        existing.Notes = model.Notes?.Trim();

        if (User.IsInRole(AppRoles.Admin) && !string.IsNullOrWhiteSpace(model.OwnerId))
        {
            existing.OwnerId = model.OwnerId;
        }

        if (model.PhotoFile is not null)
        {
            DeletePhotoFile(existing.PhotoUrl);
            existing.PhotoUrl = await SavePhotoAsync(model.PhotoFile);
        }
        else if (model.RemovePhoto)
        {
            DeletePhotoFile(existing.PhotoUrl);
            existing.PhotoUrl = null;
        }

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{existing.Name}\" bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id = existing.Id });
    }

    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var pet = await _context.Pets
            .Include(p => p.Owner)
            .Include(p => p.Vaccinations)
            .Include(p => p.Appointments)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (pet is null)
        {
            return NotFound();
        }

        if (!CanModifyPet(pet))
        {
            return Forbid();
        }

        return View(pet);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var pet = await _context.Pets.FindAsync(id);
        if (pet is null)
        {
            return NotFound();
        }

        if (!CanModifyPet(pet))
        {
            return Forbid();
        }

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.PetId == id);
        if (hasAppointments)
        {
            TempData["ErrorMessage"] = "Bu evcil hayvana ait randevu kayıtları bulunduğu için silinemez.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        DeletePhotoFile(pet.PhotoUrl);
        _context.Pets.Remove(pet);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{pet.Name}\" kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private bool CanViewPet(Pet pet)
    {
        if (User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Veterinarian))
        {
            return true;
        }

        var currentUserId = _userManager.GetUserId(User);
        return !string.IsNullOrEmpty(currentUserId) && pet.OwnerId == currentUserId;
    }

    private bool CanModifyPet(Pet pet)
    {
        if (User.IsInRole(AppRoles.Admin))
        {
            return true;
        }

        var currentUserId = _userManager.GetUserId(User);
        return !string.IsNullOrEmpty(currentUserId) && pet.OwnerId == currentUserId;
    }

    private async Task<string?> ResolveOwnerIdForCreateAsync(PetFormViewModel model)
    {
        if (User.IsInRole(AppRoles.Admin) && !string.IsNullOrWhiteSpace(model.OwnerId))
        {
            var exists = await _context.Users.AnyAsync(u => u.Id == model.OwnerId);
            return exists ? model.OwnerId : null;
        }

        // Üye her zaman kendi adına hayvan ekler; formdan gelen OwnerId dikkate alınmaz
        return _userManager.GetUserId(User);
    }

    private void ValidateBirthDate(DateOnly birthDate)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (birthDate > today)
        {
            ModelState.AddModelError(nameof(PetFormViewModel.BirthDate), "Doğum tarihi bugünden ileri bir tarih olamaz.");
        }
        else if (birthDate < today.AddYears(-50))
        {
            ModelState.AddModelError(nameof(PetFormViewModel.BirthDate), "Geçerli bir doğum tarihi giriniz.");
        }
    }

    private void ValidatePhoto(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return;
        }

        if (file.Length > MaxPhotoBytes)
        {
            ModelState.AddModelError(nameof(PetFormViewModel.PhotoFile), "Fotoğraf boyutu en fazla 2 MB olabilir.");
            return;
        }

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
        {
            ModelState.AddModelError(nameof(PetFormViewModel.PhotoFile), "Yalnızca JPG, PNG veya WEBP formatında fotoğraf yüklenebilir.");
        }
    }

    private async Task<string> SavePhotoAsync(IFormFile file)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "pets");
        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(uploadsFolder, fileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return $"/uploads/pets/{fileName}";
    }

    private void DeletePhotoFile(string? photoUrl)
    {
        if (string.IsNullOrWhiteSpace(photoUrl) || !photoUrl.StartsWith("/uploads/pets/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var fileName = Path.GetFileName(photoUrl);
        if (string.IsNullOrEmpty(fileName))
        {
            return;
        }

        var fullPath = Path.Combine(_environment.WebRootPath, "uploads", "pets", fileName);
        if (System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }
    }

    private async Task PopulateOwnersDropdownAsync(PetFormViewModel model)
    {
        var users = await _context.Users
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, Display = $"{u.FullName} ({u.Email})" })
            .ToListAsync();

        model.Owners = new SelectList(users, "Id", "Display", model.OwnerId ?? _userManager.GetUserId(User));
    }
}
