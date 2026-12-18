using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VTS.Constants;
using VTS.Models;

namespace VTS.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        await context.Database.MigrateAsync();

        // 1. Roller
        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Admin Hesabı (b251210387@sakarya.edu.tr / sau)
        var adminEmail = configuration["Seed:AdminEmail"] ?? "b251210387@sakarya.edu.tr";
        var adminPassword = configuration["Seed:AdminPassword"] ?? "sau";

        await EnsureUserAsync(
            userManager,
            adminEmail,
            "Hasan Yekta Demirtaş",
            adminPassword,
            AppRoles.Admin);

        // 3. Örnek Klinik, Hizmetler, Veterinerler ve Demo Üye (Yalnızca klinik boşsa)
        if (!await context.Clinics.AnyAsync())
        {
            await SeedInitialDomainDataAsync(context, userManager);
        }

        // 4. Örnek Randevular (Yalnızca randevu tablosu boşsa — rapor ve muayene notu demosu için)
        if (!await context.Appointments.AnyAsync())
        {
            await SeedSampleAppointmentsAsync(context);
        }
    }

    private static async Task SeedInitialDomainDataAsync(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {

        var clinic = new Clinic
        {
            Name = "Sakarya Pati Veteriner Kliniği",
            Address = "Kemalpaşa Mah. Üniversite Cad. No:42, Serdivan / Sakarya",
            Phone = "0264 555 01 42",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(18, 0),
            WorkingDays = "Pazartesi - Cumartesi"
        };
        context.Clinics.Add(clinic);
        await context.SaveChangesAsync();

        var services = new List<VetService>
        {
            new() { ClinicId = clinic.Id, Name = "Genel Muayene", Description = "Detaylı fiziksel muayene ve sağlık değerlendirmesi.", DurationMinutes = 30, Price = 600m },
            new() { ClinicId = clinic.Id, Name = "Karma Aşı", Description = "Rutin koruyucu karma aşı uygulaması.", DurationMinutes = 20, Price = 450m },
            new() { ClinicId = clinic.Id, Name = "Kuduz Aşısı", Description = "Yıllık zorunlu kuduz aşısı uygulaması.", DurationMinutes = 20, Price = 400m },
            new() { ClinicId = clinic.Id, Name = "Kısırlaştırma", Description = "Anestezi destekli kısırlaştırma operasyonu.", DurationMinutes = 90, Price = 3500m },
            new() { ClinicId = clinic.Id, Name = "Diş Temizliği", Description = "Ultrasonik diş taşı temizliği ve ağız bakımı.", DurationMinutes = 45, Price = 1500m },
            new() { ClinicId = clinic.Id, Name = "Tıraş ve Bakım", Description = "Tüy kesimi, tırnak ve kulak bakımı.", DurationMinutes = 60, Price = 800m }
        };
        context.VetServices.AddRange(services);
        await context.SaveChangesAsync();

        // Örnek Veteriner Kullanıcıları ve Profilleri
        var vetUser1 = await EnsureUserAsync(
            userManager,
            "vet.ayse@vts.local",
            "Dr. Ayşe Yılmaz",
            "Vet123!",
            AppRoles.Veterinarian);

        var vetUser2 = await EnsureUserAsync(
            userManager,
            "vet.mehmet@vts.local",
            "Dr. Mehmet Kaya",
            "Vet123!",
            AppRoles.Veterinarian);

        var vet1 = new Veterinarian
        {
            ClinicId = clinic.Id,
            UserId = vetUser1.Id,
            FullName = "Dr. Ayşe Yılmaz",
            Specialty = "Küçük Hayvan, Cerrahi",
            Bio = "10 yılı aşkın küçük hayvan iç hastalıkları ve cerrahi deneyimi.",
            Phone = "0532 555 01 01"
        };

        var vet2 = new Veterinarian
        {
            ClinicId = clinic.Id,
            UserId = vetUser2.Id,
            FullName = "Dr. Mehmet Kaya",
            Specialty = "Dermatoloji, Egzotik Hayvan, Aşılama",
            Bio = "Koruyucu hekimlik, dermatoloji ve egzotik hayvan bakımı uzmanı.",
            Phone = "0532 555 01 02"
        };

        context.Veterinarians.AddRange(vet1, vet2);
        await context.SaveChangesAsync();

        // Hekim - Hizmet eşleşmeleri
        var vetServices = new List<VeterinarianService>
        {
            new() { VeterinarianId = vet1.Id, VetServiceId = services[0].Id }, // Genel Muayene
            new() { VeterinarianId = vet1.Id, VetServiceId = services[1].Id }, // Karma Aşı
            new() { VeterinarianId = vet1.Id, VetServiceId = services[2].Id }, // Kuduz Aşısı
            new() { VeterinarianId = vet1.Id, VetServiceId = services[3].Id }, // Kısırlaştırma
            new() { VeterinarianId = vet1.Id, VetServiceId = services[4].Id }, // Diş Temizliği
            new() { VeterinarianId = vet2.Id, VetServiceId = services[0].Id }, // Genel Muayene
            new() { VeterinarianId = vet2.Id, VetServiceId = services[1].Id }, // Karma Aşı
            new() { VeterinarianId = vet2.Id, VetServiceId = services[2].Id }, // Kuduz Aşısı
            new() { VeterinarianId = vet2.Id, VetServiceId = services[5].Id }  // Tıraş ve Bakım
        };
        context.VeterinarianServices.AddRange(vetServices);

        // Hekim haftalık müsaitlikleri
        DayOfWeek[] vet1Days = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
        foreach (var day in vet1Days)
        {
            context.VeterinarianAvailabilities.Add(new VeterinarianAvailability
            {
                VeterinarianId = vet1.Id,
                DayOfWeek = day,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(17, 0)
            });
        }

        DayOfWeek[] vet2Days = [DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday];
        foreach (var day in vet2Days)
        {
            context.VeterinarianAvailabilities.Add(new VeterinarianAvailability
            {
                VeterinarianId = vet2.Id,
                DayOfWeek = day,
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(18, 0)
            });
        }

        // Demo Üye ve Evcil Hayvan + Aşı Kayıtları
        var demoMember = await EnsureUserAsync(
            userManager,
            "uye@vts.local",
            "Zeynep Demir",
            "Uye123!",
            AppRoles.Member);

        var pet = new Pet
        {
            OwnerId = demoMember.Id,
            Name = "Pamuk",
            Species = "Kedi",
            Breed = "British Shorthair",
            BirthDate = new DateOnly(2024, 5, 14),
            WeightKg = 4.20m,
            PhotoUrl = "/images/pamuk.jpg",
            Notes = "Sakin mizaçlı, rutin aşıları takip ediliyor."
        };
        context.Pets.Add(pet);
        await context.SaveChangesAsync();

        var today = DateOnly.FromDateTime(DateTime.Today);
        context.VaccinationRecords.AddRange(
            new VaccinationRecord
            {
                PetId = pet.Id,
                VeterinarianId = vet2.Id,
                VaccineName = "Karma Aşı",
                AdministeredDate = today.AddMonths(-11),
                NextDueDate = today.AddMonths(1),
                Notes = "Yıllık hatırlatma dozu."
            },
            new VaccinationRecord
            {
                PetId = pet.Id,
                VeterinarianId = vet1.Id,
                VaccineName = "Kuduz Aşısı",
                AdministeredDate = today.AddMonths(-6),
                NextDueDate = today.AddMonths(6),
                Notes = "Sorunsuz uygulandı."
            });

        await context.SaveChangesAsync();
    }

    private static async Task SeedSampleAppointmentsAsync(ApplicationDbContext context)
    {
        var pet = await context.Pets.OrderBy(p => p.Id).FirstOrDefaultAsync();
        var vet1 = await context.Veterinarians.OrderBy(v => v.Id).FirstOrDefaultAsync();
        var vet2 = await context.Veterinarians.OrderBy(v => v.Id).Skip(1).FirstOrDefaultAsync();
        var generalExam = await context.VetServices.FirstOrDefaultAsync(s => s.Name == "Genel Muayene");
        var vaccineService = await context.VetServices.FirstOrDefaultAsync(s => s.Name == "Karma Aşı");

        if (pet is null || vet1 is null || generalExam is null)
        {
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var nextWeekday = today.AddDays(1);
        while (nextWeekday.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            nextWeekday = nextWeekday.AddDays(1);
        }

        var appointments = new List<Appointment>
        {
            new()
            {
                PetId = pet.Id,
                VeterinarianId = vet1.Id,
                VetServiceId = generalExam.Id,
                AppointmentDate = today.AddDays(-7),
                StartTime = new TimeOnly(10, 0),
                EndTime = new TimeOnly(10, 0).AddMinutes(generalExam.DurationMinutes),
                DurationMinutes = generalExam.DurationMinutes,
                Price = generalExam.Price,
                Status = AppointmentStatus.Completed,
                OwnerNotes = "Yıllık rutin sağlık kontrolü.",
                ExaminationNotes = "Genel sağlık durumu iyi, ateş ve kilo normal aralıkta. Bir sonraki karma aşı tarihi takip edilmeli.",
                CreatedAt = DateTime.UtcNow.AddDays(-10)
            }
        };

        if (vet2 is not null && vaccineService is not null)
        {
            appointments.Add(new Appointment
            {
                PetId = pet.Id,
                VeterinarianId = vet2.Id,
                VetServiceId = vaccineService.Id,
                AppointmentDate = nextWeekday,
                StartTime = new TimeOnly(11, 0),
                EndTime = new TimeOnly(11, 0).AddMinutes(vaccineService.DurationMinutes),
                DurationMinutes = vaccineService.DurationMinutes,
                Price = vaccineService.Price,
                Status = AppointmentStatus.Pending,
                OwnerNotes = "Yaklaşan karma aşı randevu talebi.",
                CreatedAt = DateTime.UtcNow
            });
        }

        context.Appointments.AddRange(appointments);
        await context.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string password,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Kullanıcı oluşturulamadı ({email}): {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }
}
