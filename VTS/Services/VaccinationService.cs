using Microsoft.EntityFrameworkCore;
using VTS.Data;
using VTS.Models;

namespace VTS.Services;

public class VaccinationService : IVaccinationService
{
    private readonly ApplicationDbContext _context;

    public VaccinationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<VaccinationRecord>> GetVaccinationsForUserAsync(
        string userId,
        bool isAdminOrVet,
        int? petId = null,
        string? statusFilter = null)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var upcomingCutoff = today.AddDays(30);

        var query = _context.VaccinationRecords
            .Include(v => v.Pet)
                .ThenInclude(p => p!.Owner)
            .Include(v => v.Veterinarian)
            .AsQueryable();

        if (!isAdminOrVet)
        {
            query = query.Where(v => v.Pet != null && v.Pet.OwnerId == userId);
        }

        if (petId.HasValue)
        {
            query = query.Where(v => v.PetId == petId.Value);
        }

        query = statusFilter?.ToLowerInvariant() switch
        {
            "upcoming" => query.Where(v =>
                v.NextDueDate.HasValue &&
                v.NextDueDate.Value >= today &&
                v.NextDueDate.Value <= upcomingCutoff),
            "overdue" => query.Where(v =>
                v.NextDueDate.HasValue &&
                v.NextDueDate.Value < today),
            "scheduled" => query.Where(v =>
                v.NextDueDate.HasValue &&
                v.NextDueDate.Value >= today),
            _ => query
        };

        return await query
            .OrderBy(v => v.NextDueDate == null)
            .ThenBy(v => v.NextDueDate)
            .ThenByDescending(v => v.AdministeredDate)
            .ToListAsync();
    }

    public async Task<PetVaccinationSummary?> GetPetVaccinationSummaryAsync(
        int petId,
        string userId,
        bool isAdminOrVet)
    {
        var query = _context.Pets
            .Include(p => p.Owner)
            .Include(p => p.Vaccinations)
                .ThenInclude(v => v.Veterinarian)
            .Where(p => p.Id == petId);

        if (!isAdminOrVet)
        {
            query = query.Where(p => p.OwnerId == userId);
        }

        var pet = await query.FirstOrDefaultAsync();
        return pet is null ? null : MapToSummary(pet);
    }

    public async Task<List<PetVaccinationSummary>> GetPetVaccinationSummariesByNameAsync(
        string petName,
        string userId,
        bool isAdminOrVet)
    {
        var term = petName.Trim().ToLowerInvariant();

        var query = _context.Pets
            .Include(p => p.Owner)
            .Include(p => p.Vaccinations)
                .ThenInclude(v => v.Veterinarian)
            .Where(p => p.Name.ToLower().Contains(term));

        if (!isAdminOrVet)
        {
            query = query.Where(p => p.OwnerId == userId);
        }

        var pets = await query
            .OrderBy(p => p.Name)
            .ToListAsync();

        return pets.Select(MapToSummary).ToList();
    }

    public string? ValidateDates(DateOnly administeredDate, DateOnly? nextDueDate)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        if (administeredDate > today)
        {
            return "Aşının yapıldığı tarih bugünden ileri bir tarih olamaz.";
        }

        if (nextDueDate.HasValue && nextDueDate.Value <= administeredDate)
        {
            return "Bir sonraki doz tarihi, aşının yapıldığı tarihten sonra olmalıdır.";
        }

        return null;
    }

    public string ComputeStatus(DateOnly? nextDueDate, DateOnly? referenceDate = null)
    {
        if (!nextDueDate.HasValue)
        {
            return "Tek Doz";
        }

        var today = referenceDate ?? DateOnly.FromDateTime(DateTime.Today);
        if (nextDueDate.Value < today)
        {
            return "Gecikmiş";
        }

        if (nextDueDate.Value <= today.AddDays(30))
        {
            return "Yaklaşıyor";
        }

        return "Planlandı";
    }

    private PetVaccinationSummary MapToSummary(Pet pet)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        var items = pet.Vaccinations
            .OrderByDescending(v => v.AdministeredDate)
            .Select(v => new VaccinationScheduleItem
            {
                Id = v.Id,
                PetId = pet.Id,
                PetName = pet.Name,
                Species = pet.Species,
                OwnerName = pet.Owner?.FullName ?? string.Empty,
                VaccineName = v.VaccineName,
                AdministeredDate = v.AdministeredDate,
                NextDueDate = v.NextDueDate,
                VeterinarianId = v.VeterinarianId,
                VeterinarianName = v.Veterinarian?.FullName,
                Notes = v.Notes,
                Status = ComputeStatus(v.NextDueDate, today)
            })
            .ToList();

        return new PetVaccinationSummary
        {
            PetId = pet.Id,
            PetName = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            AllVaccinations = items,
            UpcomingVaccinations = items
                .Where(i => i.NextDueDate.HasValue && i.NextDueDate.Value >= today)
                .OrderBy(i => i.NextDueDate)
                .ToList(),
            OverdueVaccinations = items
                .Where(i => i.NextDueDate.HasValue && i.NextDueDate.Value < today)
                .OrderBy(i => i.NextDueDate)
                .ToList()
        };
    }
}
