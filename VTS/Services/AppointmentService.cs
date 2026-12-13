using Microsoft.EntityFrameworkCore;
using VTS.Data;
using VTS.Helpers;
using VTS.Models;

namespace VTS.Services;

public class AppointmentService : IAppointmentService
{
    private const int SlotStepMinutes = 30;
    private readonly ApplicationDbContext _context;

    public AppointmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ServiceAvailabilityResult> GetAvailableSlotsAsync(int serviceId, DateOnly date)
    {
        var service = await _context.VetServices
            .Include(s => s.Clinic)
            .FirstOrDefaultAsync(s => s.Id == serviceId && s.IsActive);

        if (service is null)
        {
            return new ServiceAvailabilityResult
            {
                Found = false,
                Date = date,
                Message = "Seçilen hizmet bulunamadı veya aktif değil."
            };
        }

        var result = new ServiceAvailabilityResult
        {
            Found = true,
            ServiceId = service.Id,
            ServiceName = service.Name,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            Date = date
        };

        var today = DateOnly.FromDateTime(DateTime.Today);
        if (date < today)
        {
            result.Message = "Geçmiş bir tarih için uygun randevu saati sorgulanamaz.";
            return result;
        }

        var dayOfWeek = date.DayOfWeek;
        var vets = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities.Where(a => a.IsActive && a.DayOfWeek == dayOfWeek))
            .Where(v =>
                v.IsActive &&
                v.VeterinarianServices.Any(vs => vs.VetServiceId == serviceId) &&
                v.Availabilities.Any(a => a.IsActive && a.DayOfWeek == dayOfWeek))
            .OrderBy(v => v.FullName)
            .ToListAsync();

        if (!vets.Any())
        {
            result.Message = $"{date:dd.MM.yyyy} ({DayOfWeekHelper.ToTurkishName(dayOfWeek)}) tarihinde \"{service.Name}\" hizmeti için müsait veteriner hekim bulunmuyor.";
            return result;
        }

        var vetIds = vets.Select(v => v.Id).ToList();
        var activeAppointments = await _context.Appointments
            .Where(a =>
                vetIds.Contains(a.VeterinarianId) &&
                a.AppointmentDate == date &&
                (a.Status == AppointmentStatus.Pending ||
                 a.Status == AppointmentStatus.Approved ||
                 a.Status == AppointmentStatus.Completed))
            .Select(a => new { a.VeterinarianId, a.StartTime, a.EndTime })
            .ToListAsync();

        var nowTime = TimeOnly.FromDateTime(DateTime.Now);

        foreach (var vet in vets)
        {
            var vetAppointments = activeAppointments
                .Where(a => a.VeterinarianId == vet.Id)
                .ToList();

            var slots = new List<TimeOnly>();
            foreach (var avail in vet.Availabilities.OrderBy(a => a.StartTime))
            {
                var cursor = avail.StartTime;
                while (TryAddMinutesWithinDay(cursor, service.DurationMinutes, out var slotEnd) && slotEnd <= avail.EndTime)
                {
                    var isInPast = date == today && cursor <= nowTime;
                    if (!isInPast)
                    {
                        var hasConflict = vetAppointments.Any(a => a.StartTime < slotEnd && a.EndTime > cursor);
                        if (!hasConflict && !slots.Contains(cursor))
                        {
                            slots.Add(cursor);
                        }
                    }

                    if (!TryAddMinutesWithinDay(cursor, SlotStepMinutes, out var nextCursor))
                    {
                        break;
                    }
                    cursor = nextCursor;
                }
            }

            if (slots.Any())
            {
                result.Veterinarians.Add(new VeterinarianAvailableSlots
                {
                    VeterinarianId = vet.Id,
                    VeterinarianName = vet.FullName,
                    Specialty = vet.Specialty,
                    ClinicName = vet.Clinic?.Name ?? string.Empty,
                    AvailableTimes = slots
                });
            }
        }

        if (!result.Veterinarians.Any())
        {
            result.Message = $"{date:dd.MM.yyyy} tarihinde \"{service.Name}\" hizmeti için boş saat kalmamıştır.";
        }

        return result;
    }

    public async Task<List<Appointment>> GetAppointmentsForUserAsync(
        string userId,
        bool isAdmin,
        bool isVeterinarian,
        AppointmentStatus? status = null,
        DateOnly? date = null)
    {
        var query = _context.Appointments
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
                .ThenInclude(v => v!.Clinic)
            .Include(a => a.VetService)
            .AsQueryable();

        if (!isAdmin)
        {
            if (isVeterinarian)
            {
                query = query.Where(a => a.Veterinarian != null && a.Veterinarian.UserId == userId);
            }
            else
            {
                query = query.Where(a => a.Pet != null && a.Pet.OwnerId == userId);
            }
        }

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        if (date.HasValue)
        {
            query = query.Where(a => a.AppointmentDate == date.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDate)
            .ThenBy(a => a.StartTime)
            .ToListAsync();
    }

    public async Task<Appointment?> GetAppointmentDetailsAsync(int id)
    {
        return await _context.Appointments
            .Include(a => a.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(a => a.Veterinarian)
                .ThenInclude(v => v!.Clinic)
            .Include(a => a.VetService)
            .FirstOrDefaultAsync(a => a.Id == id);
    }

    public async Task<AppointmentOperationResult> CreateAppointmentAsync(
        CreateAppointmentRequest request,
        string actingUserId,
        bool isAdmin)
    {
        var validation = await ValidateBookingAsync(request, actingUserId, isAdmin, excludeAppointmentId: null);
        if (!validation.Succeeded)
        {
            return validation.Result!;
        }

        var appointment = new Appointment
        {
            PetId = request.PetId,
            VeterinarianId = request.VeterinarianId,
            VetServiceId = request.VetServiceId,
            AppointmentDate = request.AppointmentDate,
            StartTime = request.StartTime,
            EndTime = validation.EndTime,
            DurationMinutes = validation.Service!.DurationMinutes,
            Price = validation.Service.Price,
            Status = AppointmentStatus.Pending,
            OwnerNotes = request.OwnerNotes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        var created = await GetAppointmentDetailsAsync(appointment.Id);
        return AppointmentOperationResult.Success(created ?? appointment);
    }

    public async Task<AppointmentOperationResult> UpdateAppointmentAsync(
        int appointmentId,
        CreateAppointmentRequest request,
        string actingUserId,
        bool isAdmin)
    {
        var existing = await _context.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (existing is null)
        {
            return AppointmentOperationResult.NotFound();
        }

        if (!isAdmin && existing.Pet?.OwnerId != actingUserId)
        {
            return AppointmentOperationResult.Forbidden();
        }

        if (!isAdmin && existing.Status != AppointmentStatus.Pending)
        {
            return AppointmentOperationResult.Fail("Yalnızca \"Bekliyor\" durumundaki randevular düzenlenebilir.");
        }

        var validation = await ValidateBookingAsync(request, actingUserId, isAdmin, excludeAppointmentId: appointmentId);
        if (!validation.Succeeded)
        {
            return validation.Result!;
        }

        existing.PetId = request.PetId;
        existing.VeterinarianId = request.VeterinarianId;
        existing.VetServiceId = request.VetServiceId;
        existing.AppointmentDate = request.AppointmentDate;
        existing.StartTime = request.StartTime;
        existing.EndTime = validation.EndTime;
        existing.DurationMinutes = validation.Service!.DurationMinutes;
        existing.Price = validation.Service.Price;
        existing.OwnerNotes = request.OwnerNotes?.Trim();

        await _context.SaveChangesAsync();
        return AppointmentOperationResult.Success(existing);
    }

    public async Task<AppointmentOperationResult> ApproveAsync(int appointmentId, string actingUserId, bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
        {
            return AppointmentOperationResult.NotFound();
        }

        if (!CanManageClinicalStatus(appointment, actingUserId, isAdmin))
        {
            return AppointmentOperationResult.Forbidden();
        }

        if (appointment.Status != AppointmentStatus.Pending)
        {
            return AppointmentOperationResult.Fail("Yalnızca \"Bekliyor\" durumundaki randevular onaylanabilir.");
        }

        appointment.Status = AppointmentStatus.Approved;
        appointment.RejectionReason = null;
        await _context.SaveChangesAsync();

        return AppointmentOperationResult.Success(appointment);
    }

    public async Task<AppointmentOperationResult> RejectAsync(
        int appointmentId,
        string? reason,
        string actingUserId,
        bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
        {
            return AppointmentOperationResult.NotFound();
        }

        if (!CanManageClinicalStatus(appointment, actingUserId, isAdmin))
        {
            return AppointmentOperationResult.Forbidden();
        }

        if (appointment.Status != AppointmentStatus.Pending)
        {
            return AppointmentOperationResult.Fail("Yalnızca \"Bekliyor\" durumundaki randevular reddedilebilir.");
        }

        appointment.Status = AppointmentStatus.Rejected;
        appointment.RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        await _context.SaveChangesAsync();

        return AppointmentOperationResult.Success(appointment);
    }

    public async Task<AppointmentOperationResult> CompleteWithNotesAsync(
        int appointmentId,
        string examinationNotes,
        string actingUserId,
        bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
        {
            return AppointmentOperationResult.NotFound();
        }

        if (!CanManageClinicalStatus(appointment, actingUserId, isAdmin))
        {
            return AppointmentOperationResult.Forbidden();
        }

        if (appointment.Status != AppointmentStatus.Approved && appointment.Status != AppointmentStatus.Completed)
        {
            return AppointmentOperationResult.Fail("Muayene notu yalnızca onaylanmış veya tamamlanmış randevular için girilebilir.");
        }

        if (string.IsNullOrWhiteSpace(examinationNotes))
        {
            return AppointmentOperationResult.Fail("Muayene notu boş bırakılamaz.");
        }

        appointment.ExaminationNotes = examinationNotes.Trim();
        appointment.Status = AppointmentStatus.Completed;
        await _context.SaveChangesAsync();

        return AppointmentOperationResult.Success(appointment);
    }

    public async Task<AppointmentOperationResult> CancelAsync(int appointmentId, string actingUserId, bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
        {
            return AppointmentOperationResult.NotFound();
        }

        if (!isAdmin && appointment.Pet?.OwnerId != actingUserId)
        {
            return AppointmentOperationResult.Forbidden();
        }

        if (appointment.Status != AppointmentStatus.Pending && appointment.Status != AppointmentStatus.Approved)
        {
            return AppointmentOperationResult.Fail("Bu durumdaki bir randevu iptal edilemez.");
        }

        appointment.Status = AppointmentStatus.Cancelled;
        await _context.SaveChangesAsync();

        return AppointmentOperationResult.Success(appointment);
    }

    public async Task<AppointmentOperationResult> DeleteAsync(int appointmentId, string actingUserId, bool isAdmin)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment is null)
        {
            return AppointmentOperationResult.NotFound();
        }

        if (!isAdmin && appointment.Pet?.OwnerId != actingUserId)
        {
            return AppointmentOperationResult.Forbidden();
        }

        if (!isAdmin &&
            appointment.Status != AppointmentStatus.Pending &&
            appointment.Status != AppointmentStatus.Cancelled &&
            appointment.Status != AppointmentStatus.Rejected)
        {
            return AppointmentOperationResult.Fail("Onaylanmış veya tamamlanmış randevular silinemez.");
        }

        _context.Appointments.Remove(appointment);
        await _context.SaveChangesAsync();

        return AppointmentOperationResult.Success();
    }

    private async Task<(bool Succeeded, VetService? Service, TimeOnly EndTime, AppointmentOperationResult? Result)>
        ValidateBookingAsync(
            CreateAppointmentRequest request,
            string actingUserId,
            bool isAdmin,
            int? excludeAppointmentId)
    {
        var pet = await _context.Pets.FindAsync(request.PetId);
        if (pet is null)
        {
            return (false, null, default, AppointmentOperationResult.Fail("Seçilen evcil hayvan bulunamadı."));
        }

        if (!isAdmin && pet.OwnerId != actingUserId)
        {
            return (false, null, default, AppointmentOperationResult.Forbidden("Yalnızca kendi evcil hayvanınız için randevu alabilirsiniz."));
        }

        var service = await _context.VetServices.FirstOrDefaultAsync(s => s.Id == request.VetServiceId && s.IsActive);
        if (service is null)
        {
            return (false, null, default, AppointmentOperationResult.Fail("Seçilen hizmet bulunamadı veya aktif değil."));
        }

        var vet = await _context.Veterinarians
            .Include(v => v.VeterinarianServices)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == request.VeterinarianId && v.IsActive);

        if (vet is null)
        {
            return (false, null, default, AppointmentOperationResult.Fail("Seçilen veteriner hekim bulunamadı veya aktif değil."));
        }

        if (!vet.VeterinarianServices.Any(vs => vs.VetServiceId == service.Id))
        {
            return (false, null, default, AppointmentOperationResult.Fail($"{vet.FullName}, \"{service.Name}\" hizmetini vermemektedir."));
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var nowTime = TimeOnly.FromDateTime(DateTime.Now);
        if (request.AppointmentDate < today || (request.AppointmentDate == today && request.StartTime <= nowTime))
        {
            return (false, null, default, AppointmentOperationResult.Fail("Geçmiş bir tarih veya saate randevu oluşturulamaz."));
        }

        if (!TryAddMinutesWithinDay(request.StartTime, service.DurationMinutes, out var endTime))
        {
            return (false, null, default, AppointmentOperationResult.Fail("Randevu bitiş saati gün sonunu aşamaz."));
        }

        // 1. Hekimin ilgili gündeki müsaitlik aralığı kontrolü
        var dayOfWeek = request.AppointmentDate.DayOfWeek;
        var dayAvailabilities = vet.Availabilities
            .Where(a => a.IsActive && a.DayOfWeek == dayOfWeek)
            .OrderBy(a => a.StartTime)
            .ToList();

        if (!dayAvailabilities.Any())
        {
            return (false, null, default, AppointmentOperationResult.Fail(
                $"{vet.FullName}, {DayOfWeekHelper.ToTurkishName(dayOfWeek)} günü çalışmamaktadır."));
        }

        var fitsAvailability = dayAvailabilities.Any(a =>
            request.StartTime >= a.StartTime && endTime <= a.EndTime);

        if (!fitsAvailability)
        {
            var ranges = string.Join(", ", dayAvailabilities.Select(a => $"{a.StartTime:HH:mm}-{a.EndTime:HH:mm}"));
            return (false, null, default, AppointmentOperationResult.Fail(
                $"Seçilen saat ({request.StartTime:HH:mm} - {endTime:HH:mm}, {service.DurationMinutes} dk) {vet.FullName} için {DayOfWeekHelper.ToTurkishName(dayOfWeek)} müsaitlik saatleri ({ranges}) dışındadır."));
        }

        // 2. Hekimin mevcut randevularıyla hizmet süresi dâhil çakışma kontrolü
        var conflictingVetAppointment = await _context.Appointments
            .Where(a =>
                a.VeterinarianId == vet.Id &&
                a.AppointmentDate == request.AppointmentDate &&
                (excludeAppointmentId == null || a.Id != excludeAppointmentId.Value) &&
                (a.Status == AppointmentStatus.Pending ||
                 a.Status == AppointmentStatus.Approved ||
                 a.Status == AppointmentStatus.Completed) &&
                a.StartTime < endTime &&
                a.EndTime > request.StartTime)
            .OrderBy(a => a.StartTime)
            .FirstOrDefaultAsync();

        if (conflictingVetAppointment is not null)
        {
            return (false, null, default, AppointmentOperationResult.Fail(
                $"Seçilen saat ({request.StartTime:HH:mm} - {endTime:HH:mm}), {vet.FullName} hekiminin {conflictingVetAppointment.StartTime:HH:mm} - {conflictingVetAppointment.EndTime:HH:mm} arasındaki başka bir randevusuyla çakışıyor."));
        }

        // 3. Aynı evcil hayvanın aynı saatte başka randevusu olmasını engelle
        var conflictingPetAppointment = await _context.Appointments
            .Where(a =>
                a.PetId == pet.Id &&
                a.AppointmentDate == request.AppointmentDate &&
                (excludeAppointmentId == null || a.Id != excludeAppointmentId.Value) &&
                (a.Status == AppointmentStatus.Pending ||
                 a.Status == AppointmentStatus.Approved ||
                 a.Status == AppointmentStatus.Completed) &&
                a.StartTime < endTime &&
                a.EndTime > request.StartTime)
            .FirstOrDefaultAsync();

        if (conflictingPetAppointment is not null)
        {
            return (false, null, default, AppointmentOperationResult.Fail(
                $"{pet.Name} için {conflictingPetAppointment.StartTime:HH:mm} - {conflictingPetAppointment.EndTime:HH:mm} saatleri arasında zaten aktif bir randevu bulunmaktadır."));
        }

        return (true, service, endTime, null);
    }

    private static bool CanManageClinicalStatus(Appointment appointment, string actingUserId, bool isAdmin)
    {
        if (isAdmin)
        {
            return true;
        }

        return appointment.Veterinarian is not null && appointment.Veterinarian.UserId == actingUserId;
    }

    private static bool TryAddMinutesWithinDay(TimeOnly start, int minutes, out TimeOnly result)
    {
        var totalMinutes = start.Hour * 60 + start.Minute + minutes;
        if (totalMinutes >= 24 * 60)
        {
            result = default;
            return false;
        }

        result = new TimeOnly(totalMinutes / 60, totalMinutes % 60);
        return true;
    }
}
