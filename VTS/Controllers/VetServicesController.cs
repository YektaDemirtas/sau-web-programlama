using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Models;

namespace VTS.Controllers;

public class VetServicesController : Controller
{
    private readonly ApplicationDbContext _context;

    public VetServicesController(ApplicationDbContext context)
    {
        _context = context;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index(int? clinicId = null)
    {
        var query = _context.VetServices
            .Include(s => s.Clinic)
            .AsQueryable();

        if (clinicId.HasValue)
        {
            query = query.Where(s => s.ClinicId == clinicId.Value);
        }

        var services = await query
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Name)
            .ToListAsync();

        ViewBag.Clinics = new SelectList(
            await _context.Clinics.OrderBy(c => c.Name).ToListAsync(),
            "Id",
            "Name",
            clinicId);
        ViewBag.SelectedClinicId = clinicId;

        return View(services);
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var service = await _context.VetServices
            .Include(s => s.Clinic)
            .Include(s => s.VeterinarianServices)
                .ThenInclude(vs => vs.Veterinarian)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (service is null)
        {
            return NotFound();
        }

        return View(service);
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Create(int? clinicId = null)
    {
        await PopulateClinicsDropdownAsync(clinicId);
        return View(new VetService { ClinicId = clinicId ?? 0 });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ClinicId,Name,Description,DurationMinutes,Price,IsActive")] VetService service)
    {
        if (!await _context.Clinics.AnyAsync(c => c.Id == service.ClinicId))
        {
            ModelState.AddModelError(nameof(VetService.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateClinicsDropdownAsync(service.ClinicId);
            return View(service);
        }

        service.Name = service.Name.Trim();
        service.Description = service.Description?.Trim();

        _context.VetServices.Add(service);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{service.Name}\" hizmeti başarıyla eklendi.";
        return RedirectToAction(nameof(Index), new { clinicId = service.ClinicId });
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var service = await _context.VetServices.FindAsync(id);
        if (service is null)
        {
            return NotFound();
        }

        await PopulateClinicsDropdownAsync(service.ClinicId);
        return View(service);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,ClinicId,Name,Description,DurationMinutes,Price,IsActive")] VetService service)
    {
        if (id != service.Id)
        {
            return NotFound();
        }

        if (!await _context.Clinics.AnyAsync(c => c.Id == service.ClinicId))
        {
            ModelState.AddModelError(nameof(VetService.ClinicId), "Geçerli bir klinik seçiniz.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateClinicsDropdownAsync(service.ClinicId);
            return View(service);
        }

        var existing = await _context.VetServices.FindAsync(id);
        if (existing is null)
        {
            return NotFound();
        }

        existing.ClinicId = service.ClinicId;
        existing.Name = service.Name.Trim();
        existing.Description = service.Description?.Trim();
        existing.DurationMinutes = service.DurationMinutes;
        existing.Price = service.Price;
        existing.IsActive = service.IsActive;

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{existing.Name}\" hizmeti güncellendi.";
        return RedirectToAction(nameof(Index), new { clinicId = existing.ClinicId });
    }

    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var service = await _context.VetServices
            .Include(s => s.Clinic)
            .Include(s => s.Appointments)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (service is null)
        {
            return NotFound();
        }

        return View(service);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var service = await _context.VetServices.FindAsync(id);
        if (service is null)
        {
            return NotFound();
        }

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.VetServiceId == id);
        if (hasAppointments)
        {
            TempData["ErrorMessage"] = "Bu hizmete ait randevu kayıtları bulunduğu için silinemez. Bunun yerine hizmeti pasif yapabilirsiniz.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        _context.VetServices.Remove(service);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"\"{service.Name}\" hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateClinicsDropdownAsync(int? selectedClinicId = null)
    {
        var clinics = await _context.Clinics
            .OrderBy(c => c.Name)
            .ToListAsync();

        ViewBag.ClinicId = new SelectList(clinics, "Id", "Name", selectedClinicId);
    }
}
