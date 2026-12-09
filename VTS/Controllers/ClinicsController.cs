using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Models;

namespace VTS.Controllers;

public class ClinicsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ClinicsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var clinics = await _context.Clinics
            .Include(c => c.Services)
            .Include(c => c.Veterinarians)
            .OrderBy(c => c.Name)
            .ToListAsync();

        return View(clinics);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var clinic = await _context.Clinics
            .Include(c => c.Services.OrderBy(s => s.Name))
            .Include(c => c.Veterinarians.OrderBy(v => v.FullName))
            .FirstOrDefaultAsync(c => c.Id == id);

        if (clinic is null)
        {
            return NotFound();
        }

        return View(clinic);
    }

    [Authorize(Roles = AppRoles.Admin)]
    public IActionResult Create()
    {
        return View(new Clinic());
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Address,Phone,OpeningTime,ClosingTime,WorkingDays")] Clinic clinic)
    {
        ValidateWorkingHours(clinic);

        if (!ModelState.IsValid)
        {
            return View(clinic);
        }

        _context.Clinics.Add(clinic);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{clinic.Name}\" kliniği başarıyla eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var clinic = await _context.Clinics.FindAsync(id);
        if (clinic is null)
        {
            return NotFound();
        }

        return View(clinic);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Address,Phone,OpeningTime,ClosingTime,WorkingDays")] Clinic clinic)
    {
        if (id != clinic.Id)
        {
            return NotFound();
        }

        ValidateWorkingHours(clinic);

        if (!ModelState.IsValid)
        {
            return View(clinic);
        }

        var existing = await _context.Clinics.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        existing.Name = clinic.Name.Trim();
        existing.Address = clinic.Address.Trim();
        existing.Phone = clinic.Phone.Trim();
        existing.OpeningTime = clinic.OpeningTime;
        existing.ClosingTime = clinic.ClosingTime;
        existing.WorkingDays = clinic.WorkingDays.Trim();

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{existing.Name}\" kliniği güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var clinic = await _context.Clinics
            .Include(c => c.Services)
            .Include(c => c.Veterinarians)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (clinic is null)
        {
            return NotFound();
        }

        return View(clinic);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var clinic = await _context.Clinics.FindAsync(id);
        if (clinic is null)
        {
            return NotFound();
        }

        var hasRelatedRecords = await _context.VetServices.AnyAsync(s => s.ClinicId == id)
            || await _context.Veterinarians.AnyAsync(v => v.ClinicId == id);

        if (hasRelatedRecords)
        {
            TempData["ErrorMessage"] = "Bu kliniğe bağlı hizmet veya veteriner hekim kayıtları bulunduğu için silinemez.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        _context.Clinics.Remove(clinic);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{clinic.Name}\" kliniği silindi.";
        return RedirectToAction(nameof(Index));
    }

    private void ValidateWorkingHours(Clinic clinic)
    {
        if (clinic.ClosingTime <= clinic.OpeningTime)
        {
            ModelState.AddModelError(nameof(Clinic.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");
        }
    }
}
