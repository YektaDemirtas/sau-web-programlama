using VTS.Models;

namespace VTS.Services;

public class VaccinationScheduleItem
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string VaccineName { get; set; } = string.Empty;
    public DateOnly AdministeredDate { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public int? VeterinarianId { get; set; }
    public string? VeterinarianName { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class PetVaccinationSummary
{
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public List<VaccinationScheduleItem> AllVaccinations { get; set; } = new();
    public List<VaccinationScheduleItem> UpcomingVaccinations { get; set; } = new();
    public List<VaccinationScheduleItem> OverdueVaccinations { get; set; } = new();
}

public interface IVaccinationService
{
    Task<List<VaccinationRecord>> GetVaccinationsForUserAsync(
        string userId,
        bool isAdminOrVet,
        int? petId = null,
        string? statusFilter = null);

    Task<PetVaccinationSummary?> GetPetVaccinationSummaryAsync(
        int petId,
        string userId,
        bool isAdminOrVet);

    Task<List<PetVaccinationSummary>> GetPetVaccinationSummariesByNameAsync(
        string petName,
        string userId,
        bool isAdminOrVet);

    string? ValidateDates(DateOnly administeredDate, DateOnly? nextDueDate);
    string ComputeStatus(DateOnly? nextDueDate, DateOnly? referenceDate = null);
}
