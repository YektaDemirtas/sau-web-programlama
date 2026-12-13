using VTS.Models;

namespace VTS.Services;

public class VeterinarianAvailableSlots
{
    public int VeterinarianId { get; set; }
    public string VeterinarianName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;
    public List<TimeOnly> AvailableTimes { get; set; } = new();
}

public class ServiceAvailabilityResult
{
    public bool Found { get; set; }
    public string? Message { get; set; }
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public DateOnly Date { get; set; }
    public List<VeterinarianAvailableSlots> Veterinarians { get; set; } = new();
}

public class CreateAppointmentRequest
{
    public int PetId { get; set; }
    public int VetServiceId { get; set; }
    public int VeterinarianId { get; set; }
    public DateOnly AppointmentDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public string? OwnerNotes { get; set; }
}

public class AppointmentOperationResult
{
    public bool Succeeded { get; set; }
    public bool IsForbidden { get; set; }
    public bool IsNotFound { get; set; }
    public string? ErrorMessage { get; set; }
    public Appointment? Appointment { get; set; }

    public static AppointmentOperationResult Success(Appointment? appointment = null) =>
        new() { Succeeded = true, Appointment = appointment };

    public static AppointmentOperationResult Fail(string error) =>
        new() { Succeeded = false, ErrorMessage = error };

    public static AppointmentOperationResult Forbidden(string? error = null) =>
        new() { Succeeded = false, IsForbidden = true, ErrorMessage = error ?? "Bu işlem için yetkiniz bulunmuyor." };

    public static AppointmentOperationResult NotFound(string? error = null) =>
        new() { Succeeded = false, IsNotFound = true, ErrorMessage = error ?? "Randevu bulunamadı." };
}

public interface IAppointmentService
{
    Task<ServiceAvailabilityResult> GetAvailableSlotsAsync(int serviceId, DateOnly date);

    Task<List<Appointment>> GetAppointmentsForUserAsync(
        string userId,
        bool isAdmin,
        bool isVeterinarian,
        AppointmentStatus? status = null,
        DateOnly? date = null);

    Task<Appointment?> GetAppointmentDetailsAsync(int id);

    Task<AppointmentOperationResult> CreateAppointmentAsync(
        CreateAppointmentRequest request,
        string actingUserId,
        bool isAdmin);

    Task<AppointmentOperationResult> UpdateAppointmentAsync(
        int appointmentId,
        CreateAppointmentRequest request,
        string actingUserId,
        bool isAdmin);

    Task<AppointmentOperationResult> ApproveAsync(int appointmentId, string actingUserId, bool isAdmin);

    Task<AppointmentOperationResult> RejectAsync(int appointmentId, string? reason, string actingUserId, bool isAdmin);

    Task<AppointmentOperationResult> CompleteWithNotesAsync(int appointmentId, string examinationNotes, string actingUserId, bool isAdmin);

    Task<AppointmentOperationResult> CancelAsync(int appointmentId, string actingUserId, bool isAdmin);

    Task<AppointmentOperationResult> DeleteAsync(int appointmentId, string actingUserId, bool isAdmin);
}
