using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Models;
using VTS.Services;
using VTS.ViewModels.Appointments;

namespace VTS.Controllers;

[Authorize]
public class AppointmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAppointmentService _appointmentService;

    public AppointmentsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAppointmentService appointmentService)
    {
        _context = context;
        _userManager = userManager;
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index(AppointmentStatus? status = null, DateOnly? date = null)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);
        var isVet = User.IsInRole(AppRoles.Veterinarian);

        var appointments = await _appointmentService.GetAppointmentsForUserAsync(
            currentUserId,
            isAdmin,
            isVet,
            status,
            date);

        var allUserAppointments = await _appointmentService.GetAppointmentsForUserAsync(
            currentUserId,
            isAdmin,
            isVet,
            status: null,
            date: null);

        ViewBag.TotalCount = allUserAppointments.Count;
        ViewBag.PendingCount = allUserAppointments.Count(a => a.Status == AppointmentStatus.Pending);
        ViewBag.ApprovedCount = allUserAppointments.Count(a => a.Status == AppointmentStatus.Approved);
        ViewBag.CompletedCount = allUserAppointments.Count(a => a.Status == AppointmentStatus.Completed);
        ViewBag.SelectedStatus = status;
        ViewBag.SelectedDate = date;
        ViewBag.IsAdmin = isAdmin;
        ViewBag.IsVet = isVet;

        return View(appointments);
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var appointment = await _appointmentService.GetAppointmentDetailsAsync(id.Value);
        if (appointment is null)
        {
            return NotFound();
        }

        if (!CanViewAppointment(appointment))
        {
            return Forbid();
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);
        var isAssignedVet = appointment.Veterinarian?.UserId == currentUserId;
        var isOwner = appointment.Pet?.OwnerId == currentUserId;

        ViewBag.CanApproveOrReject = (isAdmin || isAssignedVet) && appointment.Status == AppointmentStatus.Pending;
        ViewBag.CanEnterExaminationNotes = (isAdmin || isAssignedVet) &&
            (appointment.Status == AppointmentStatus.Approved || appointment.Status == AppointmentStatus.Completed);
        ViewBag.CanCancel = (isAdmin || isOwner) &&
            (appointment.Status == AppointmentStatus.Pending || appointment.Status == AppointmentStatus.Approved);
        ViewBag.CanEdit = isAdmin || (isOwner && appointment.Status == AppointmentStatus.Pending);
        ViewBag.CanDelete = isAdmin || (isOwner &&
            (appointment.Status == AppointmentStatus.Pending ||
             appointment.Status == AppointmentStatus.Cancelled ||
             appointment.Status == AppointmentStatus.Rejected));

        return View(appointment);
    }

    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    public async Task<IActionResult> Create(int? petId = null, int? serviceId = null, int? vetId = null)
    {
        var model = new AppointmentFormViewModel
        {
            PetId = petId ?? 0,
            VetServiceId = serviceId ?? 0,
            VeterinarianId = vetId ?? 0,
            AppointmentDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };

        await PopulateDropdownsAsync(model);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AppointmentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model);
            return View(model);
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var result = await _appointmentService.CreateAppointmentAsync(
            new CreateAppointmentRequest
            {
                PetId = model.PetId,
                VetServiceId = model.VetServiceId,
                VeterinarianId = model.VeterinarianId,
                AppointmentDate = model.AppointmentDate,
                StartTime = model.StartTime,
                OwnerNotes = model.OwnerNotes
            },
            currentUserId,
            isAdmin);

        if (result.IsForbidden)
        {
            return Forbid();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Randevu oluşturulamadı.");
            await PopulateDropdownsAsync(model);
            return View(model);
        }

        TempData["SuccessMessage"] = "Randevu talebiniz \"Bekliyor\" durumunda oluşturuldu. Veteriner veya yönetici onayından sonra kesinleşecektir.";
        return RedirectToAction(nameof(Details), new { id = result.Appointment!.Id });
    }

    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var appointment = await _appointmentService.GetAppointmentDetailsAsync(id.Value);
        if (appointment is null)
        {
            return NotFound();
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        if (!isAdmin && appointment.Pet?.OwnerId != currentUserId)
        {
            return Forbid();
        }

        if (!isAdmin && appointment.Status != AppointmentStatus.Pending)
        {
            TempData["ErrorMessage"] = "Yalnızca \"Bekliyor\" durumundaki randevular düzenlenebilir.";
            return RedirectToAction(nameof(Details), new { id = appointment.Id });
        }

        var model = new AppointmentFormViewModel
        {
            Id = appointment.Id,
            PetId = appointment.PetId,
            VetServiceId = appointment.VetServiceId,
            VeterinarianId = appointment.VeterinarianId,
            AppointmentDate = appointment.AppointmentDate,
            StartTime = appointment.StartTime,
            OwnerNotes = appointment.OwnerNotes
        };

        await PopulateDropdownsAsync(model);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AppointmentFormViewModel model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model);
            return View(model);
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var result = await _appointmentService.UpdateAppointmentAsync(
            id,
            new CreateAppointmentRequest
            {
                PetId = model.PetId,
                VetServiceId = model.VetServiceId,
                VeterinarianId = model.VeterinarianId,
                AppointmentDate = model.AppointmentDate,
                StartTime = model.StartTime,
                OwnerNotes = model.OwnerNotes
            },
            currentUserId,
            isAdmin);

        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.IsForbidden)
        {
            return Forbid();
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Randevu güncellenemedi.");
            await PopulateDropdownsAsync(model);
            return View(model);
        }

        TempData["SuccessMessage"] = "Randevu bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null)
        {
            return NotFound();
        }

        var appointment = await _appointmentService.GetAppointmentDetailsAsync(id.Value);
        if (appointment is null)
        {
            return NotFound();
        }

        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);
        if (!isAdmin && appointment.Pet?.OwnerId != currentUserId)
        {
            return Forbid();
        }

        return View(appointment);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var result = await _appointmentService.DeleteAsync(id, currentUserId, isAdmin);
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.IsForbidden)
        {
            return Forbid();
        }

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Veterinarian)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var result = await _appointmentService.ApproveAsync(id, currentUserId, User.IsInRole(AppRoles.Admin));

        if (result.IsNotFound) return NotFound();
        if (result.IsForbidden) return Forbid();

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
        }
        else
        {
            TempData["SuccessMessage"] = "Randevu onaylandı.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Veterinarian)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? rejectionReason)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var result = await _appointmentService.RejectAsync(id, rejectionReason, currentUserId, User.IsInRole(AppRoles.Admin));

        if (result.IsNotFound) return NotFound();
        if (result.IsForbidden) return Forbid();

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
        }
        else
        {
            TempData["SuccessMessage"] = "Randevu reddedildi.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin + "," + AppRoles.Veterinarian)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id, string examinationNotes)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var result = await _appointmentService.CompleteWithNotesAsync(id, examinationNotes, currentUserId, User.IsInRole(AppRoles.Admin));

        if (result.IsNotFound) return NotFound();
        if (result.IsForbidden) return Forbid();

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
        }
        else
        {
            TempData["SuccessMessage"] = "Muayene notu kaydedildi ve randevu tamamlandı olarak işaretlendi.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Member + "," + AppRoles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var result = await _appointmentService.CancelAsync(id, currentUserId, User.IsInRole(AppRoles.Admin));

        if (result.IsNotFound) return NotFound();
        if (result.IsForbidden) return Forbid();

        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = result.ErrorMessage;
        }
        else
        {
            TempData["SuccessMessage"] = "Randevu iptal edildi.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> AvailableSlots(int serviceId, DateOnly date)
    {
        var availability = await _appointmentService.GetAvailableSlotsAsync(serviceId, date);
        return Json(new
        {
            availability.Found,
            availability.Message,
            availability.ServiceName,
            availability.DurationMinutes,
            availability.Price,
            Date = availability.Date.ToString("yyyy-MM-dd"),
            Veterinarians = availability.Veterinarians.Select(v => new
            {
                v.VeterinarianId,
                v.VeterinarianName,
                v.Specialty,
                v.ClinicName,
                AvailableTimes = v.AvailableTimes.Select(t => t.ToString("HH:mm")).ToList()
            })
        });
    }

    private bool CanViewAppointment(Appointment appointment)
    {
        if (User.IsInRole(AppRoles.Admin))
        {
            return true;
        }

        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(currentUserId))
        {
            return false;
        }

        return appointment.Pet?.OwnerId == currentUserId
            || appointment.Veterinarian?.UserId == currentUserId;
    }

    private async Task PopulateDropdownsAsync(AppointmentFormViewModel model)
    {
        var currentUserId = _userManager.GetUserId(User) ?? string.Empty;
        var isAdmin = User.IsInRole(AppRoles.Admin);

        var petQuery = _context.Pets.Include(p => p.Owner).AsQueryable();
        if (!isAdmin)
        {
            petQuery = petQuery.Where(p => p.OwnerId == currentUserId);
        }

        var pets = await petQuery
            .OrderBy(p => p.Name)
            .Select(p => new
            {
                p.Id,
                Label = isAdmin && p.Owner != null
                    ? $"{p.Name} ({p.Species} - {p.Owner.FullName})"
                    : $"{p.Name} ({p.Species})"
            })
            .ToListAsync();
        model.Pets = new SelectList(pets, "Id", "Label", model.PetId);

        var services = await _context.VetServices
            .Include(s => s.Clinic)
            .Where(s => s.IsActive)
            .OrderBy(s => s.Clinic!.Name)
            .ThenBy(s => s.Name)
            .Select(s => new
            {
                s.Id,
                Label = $"{s.Name} ({s.DurationMinutes} dk - {s.Price:N0} ₺) — {s.Clinic!.Name}"
            })
            .ToListAsync();
        model.Services = new SelectList(services, "Id", "Label", model.VetServiceId);

        var vets = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Where(v => v.IsActive)
            .OrderBy(v => v.FullName)
            .Select(v => new
            {
                v.Id,
                Label = $"{v.FullName} ({v.Specialty})"
            })
            .ToListAsync();
        model.Veterinarians = new SelectList(vets, "Id", "Label", model.VeterinarianId);
    }
}
