using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Data;
using VTS.Models;
using VTS.ViewModels.Admin;

namespace VTS.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;

    public AdminController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            ClinicCount = await _context.Clinics.CountAsync(),
            ServiceCount = await _context.VetServices.CountAsync(),
            VeterinarianCount = await _context.Veterinarians.CountAsync(),
            PetCount = await _context.Pets.CountAsync(),
            PendingAppointmentCount = await _context.Appointments
                .CountAsync(a => a.Status == AppointmentStatus.Pending),
            TotalUserCount = await _context.Users.CountAsync()
        };

        return View(model);
    }

    public async Task<IActionResult> Reports()
    {
        ViewBag.Clinics = new SelectList(
            await _context.Clinics.OrderBy(c => c.Name).ToListAsync(),
            "Id",
            "Name");

        ViewBag.Services = new SelectList(
            await _context.VetServices.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(),
            "Id",
            "Name");

        return View();
    }
}
