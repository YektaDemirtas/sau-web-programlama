using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using VTS.Constants;
using VTS.Data;
using VTS.Helpers;
using VTS.Services;

namespace VTS.Mcp;

public class McpPetItem
{
    public int HayvanId { get; set; }
    public string Ad { get; set; } = string.Empty;
    public string Tur { get; set; } = string.Empty;
    public string Irk { get; set; } = string.Empty;
    public decimal KiloKg { get; set; }
}

public class McpServiceItem
{
    public int HizmetId { get; set; }
    public string Ad { get; set; } = string.Empty;
    public string Klinik { get; set; } = string.Empty;
    public int SureDakika { get; set; }
    public decimal UcretTl { get; set; }
}

public class ServicesAndPetsToolResult
{
    public bool Basarili { get; set; }
    public string Mesaj { get; set; } = string.Empty;
    public List<McpPetItem> EvcilHayvanlar { get; set; } = new();
    public List<McpServiceItem> AktifHizmetler { get; set; } = new();
}

public class McpAvailableVetItem
{
    public int VeterinerId { get; set; }
    public string HekimAdi { get; set; } = string.Empty;
    public string Uzmanlik { get; set; } = string.Empty;
    public string Klinik { get; set; } = string.Empty;
    public List<string> BosSaatler { get; set; } = new();
}

public class AvailableSlotsToolResult
{
    public bool Basarili { get; set; }
    public string Mesaj { get; set; } = string.Empty;
    public int HizmetId { get; set; }
    public string HizmetAdi { get; set; } = string.Empty;
    public int SureDakika { get; set; }
    public decimal UcretTl { get; set; }
    public string Tarih { get; set; } = string.Empty;
    public List<McpAvailableVetItem> UygunHekimler { get; set; } = new();
}

public class McpVaccineItem
{
    public string AsiAdi { get; set; } = string.Empty;
    public string YapildigiTarih { get; set; } = string.Empty;
    public string SonrakiDozTarihi { get; set; } = string.Empty;
    public string Hekim { get; set; } = string.Empty;
    public string Durum { get; set; } = string.Empty;
    public string Notlar { get; set; } = string.Empty;
}

public class McpPetVaccinationItem
{
    public int HayvanId { get; set; }
    public string Ad { get; set; } = string.Empty;
    public string Tur { get; set; } = string.Empty;
    public string Irk { get; set; } = string.Empty;
    public List<McpVaccineItem> YaklasanAsilar { get; set; } = new();
    public List<McpVaccineItem> GecikmisAsilar { get; set; } = new();
    public List<McpVaccineItem> TumAsilar { get; set; } = new();
}

public class VaccinationScheduleToolResult
{
    public bool Basarili { get; set; }
    public string Mesaj { get; set; } = string.Empty;
    public List<McpPetVaccinationItem> Hayvanlar { get; set; } = new();
}

public class McpAppointmentSummary
{
    public int RandevuId { get; set; }
    public string Hayvan { get; set; } = string.Empty;
    public string Hizmet { get; set; } = string.Empty;
    public string Hekim { get; set; } = string.Empty;
    public string Tarih { get; set; } = string.Empty;
    public string SaatAraligi { get; set; } = string.Empty;
    public int SureDakika { get; set; }
    public decimal UcretTl { get; set; }
    public string Durum { get; set; } = string.Empty;
}

public class CreateAppointmentToolResult
{
    public bool Basarili { get; set; }
    public bool YetkiHatasi { get; set; }
    public string Mesaj { get; set; } = string.Empty;
    public McpAppointmentSummary Randevu { get; set; } = new();
}

[McpServerToolType]
public class VtsMcpTools
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IAppointmentService _appointmentService;
    private readonly IVaccinationService _vaccinationService;
    private readonly ApplicationDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public VtsMcpTools(
        IAppointmentService appointmentService,
        IVaccinationService vaccinationService,
        ApplicationDbContext context,
        IHttpContextAccessor httpContextAccessor)
    {
        _appointmentService = appointmentService;
        _vaccinationService = vaccinationService;
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    [McpServerTool(
        Name = "hizmetler_ve_hayvanlar",
        ReadOnly = true,
        UseStructuredContent = true,
        OutputSchemaType = typeof(ServicesAndPetsToolResult))]
    [Description("Oturum açmış kullanıcının kendi evcil hayvanlarını ve klinikte sunulan aktif hizmetleri ID bilgileriyle listeler.")]
    public async Task<CallToolResult> ListServicesAndPetsAsync()
    {
        var (userId, isAdmin, isVet) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            var err = new ServicesAndPetsToolResult
            {
                Basarili = false,
                Mesaj = "Yetkilendirme bilgisi bulunamadı."
            };
            return BuildResult(err, err.Mesaj, isError: true);
        }

        var petsQuery = _context.Pets.AsQueryable();
        if (!isAdmin && !isVet)
        {
            petsQuery = petsQuery.Where(p => p.OwnerId == userId);
        }

        var pets = await petsQuery
            .OrderBy(p => p.Name)
            .Select(p => new McpPetItem
            {
                HayvanId = p.Id,
                Ad = p.Name,
                Tur = p.Species,
                Irk = p.Breed,
                KiloKg = p.WeightKg
            })
            .ToListAsync();

        var services = await _context.VetServices
            .Include(s => s.Clinic)
            .Where(s => s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new McpServiceItem
            {
                HizmetId = s.Id,
                Ad = s.Name,
                Klinik = s.Clinic != null ? s.Clinic.Name : string.Empty,
                SureDakika = s.DurationMinutes,
                UcretTl = s.Price
            })
            .ToListAsync();

        var payload = new ServicesAndPetsToolResult
        {
            Basarili = true,
            Mesaj = $"{pets.Count} evcil hayvan ve {services.Count} aktif hizmet listelendi.",
            EvcilHayvanlar = pets,
            AktifHizmetler = services
        };

        return BuildResult(payload, payload.Mesaj);
    }

    [McpServerTool(
        Name = "uygun_saatler",
        ReadOnly = true,
        UseStructuredContent = true,
        OutputSchemaType = typeof(AvailableSlotsToolResult))]
    [Description("Seçilen hizmet ve tarih (YYYY-AA-GG) için o gün boş olan veteriner hekimleri ve uygun randevu saatlerini listeler.")]
    public async Task<CallToolResult> GetAvailableSlotsAsync(
        [Description("Hizmet ID değeri (ör. 1: Genel Muayene, 2: Karma Aşı)")] int hizmetId,
        [Description("Sorgulanacak tarih, YYYY-AA-GG formatında (ör. 2026-12-22)")] string tarih)
    {
        var (userId, _, _) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            var err = new AvailableSlotsToolResult
            {
                Basarili = false,
                Mesaj = "Yetkilendirme bilgisi bulunamadı."
            };
            return BuildResult(err, err.Mesaj, isError: true);
        }

        if (!DateOnly.TryParseExact(tarih.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            var err = new AvailableSlotsToolResult
            {
                Basarili = false,
                Mesaj = "Tarih formatı geçersiz. YYYY-AA-GG (ör. 2026-12-22) şeklinde giriniz."
            };
            return BuildResult(err, err.Mesaj);
        }

        var availability = await _appointmentService.GetAvailableSlotsAsync(hizmetId, parsedDate);
        if (!availability.Found)
        {
            var err = new AvailableSlotsToolResult
            {
                Basarili = false,
                Mesaj = availability.Message ?? "Hizmet bulunamadı."
            };
            return BuildResult(err, err.Mesaj);
        }

        var payload = new AvailableSlotsToolResult
        {
            Basarili = true,
            Mesaj = availability.Message ?? $"{availability.Date:dd.MM.yyyy} tarihinde {availability.ServiceName} için {availability.Veterinarians.Count} uygun hekim bulundu.",
            HizmetId = availability.ServiceId,
            HizmetAdi = availability.ServiceName,
            SureDakika = availability.DurationMinutes,
            UcretTl = availability.Price,
            Tarih = availability.Date.ToString("yyyy-MM-dd"),
            UygunHekimler = availability.Veterinarians.Select(v => new McpAvailableVetItem
            {
                VeterinerId = v.VeterinarianId,
                HekimAdi = v.VeterinarianName,
                Uzmanlik = v.Specialty,
                Klinik = v.ClinicName,
                BosSaatler = v.AvailableTimes.Select(t => t.ToString("HH:mm")).ToList()
            }).ToList()
        };

        return BuildResult(payload, payload.Mesaj);
    }

    [McpServerTool(
        Name = "asi_takvimi",
        ReadOnly = true,
        UseStructuredContent = true,
        OutputSchemaType = typeof(VaccinationScheduleToolResult))]
    [Description("Oturum açmış kullanıcıya ait evcil hayvanın geçmiş, yaklaşan ve gecikmiş aşı kayıtlarını döner.")]
    public async Task<CallToolResult> GetVaccinationScheduleAsync(
        [Description("Evcil hayvanın adı (ör. Pamuk)")] string hayvanAdi)
    {
        var (userId, isAdmin, isVet) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            var err = new VaccinationScheduleToolResult
            {
                Basarili = false,
                Mesaj = "Yetkilendirme bilgisi bulunamadı."
            };
            return BuildResult(err, err.Mesaj, isError: true);
        }

        if (string.IsNullOrWhiteSpace(hayvanAdi))
        {
            var err = new VaccinationScheduleToolResult
            {
                Basarili = false,
                Mesaj = "Lütfen bir evcil hayvan adı belirtiniz."
            };
            return BuildResult(err, err.Mesaj);
        }

        var summaries = await _vaccinationService.GetPetVaccinationSummariesByNameAsync(
            hayvanAdi,
            userId,
            isAdmin || isVet);

        if (!summaries.Any())
        {
            var err = new VaccinationScheduleToolResult
            {
                Basarili = false,
                Mesaj = $"Hesabınıza kayıtlı \"{hayvanAdi}\" adında bir evcil hayvan bulunamadı."
            };
            return BuildResult(err, err.Mesaj);
        }

        var payload = new VaccinationScheduleToolResult
        {
            Basarili = true,
            Mesaj = $"{summaries.Count} evcil hayvan için aşı takvimi getirildi.",
            Hayvanlar = summaries.Select(s => new McpPetVaccinationItem
            {
                HayvanId = s.PetId,
                Ad = s.PetName,
                Tur = s.Species,
                Irk = s.Breed,
                YaklasanAsilar = s.UpcomingVaccinations.Select(MapVaccine).ToList(),
                GecikmisAsilar = s.OverdueVaccinations.Select(MapVaccine).ToList(),
                TumAsilar = s.AllVaccinations.Select(MapVaccine).ToList()
            }).ToList()
        };

        return BuildResult(payload, payload.Mesaj);
    }

    [McpServerTool(
        Name = "randevu_olustur",
        Destructive = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(CreateAppointmentToolResult))]
    [Description("Oturum açmış kullanıcının evcil hayvanı için 'Bekliyor' durumunda yeni randevu oluşturur; saat uygun değilse veya çakışma varsa nedenini açıklar.")]
    public async Task<CallToolResult> CreateAppointmentAsync(
        [Description("Randevu alınacak evcil hayvanın ID değeri")] int hayvanId,
        [Description("Alınacak hizmetin ID değeri")] int hizmetId,
        [Description("Seçilen veteriner hekimin ID değeri")] int veterinerId,
        [Description("Randevu tarihi, YYYY-AA-GG formatında (ör. 2026-12-22)")] string tarih,
        [Description("Başlangıç saati, SS:DD formatında (ör. 10:30)")] string saat,
        [Description("Opsiyonel şikayet veya not")] string notlar = "")
    {
        var (userId, isAdmin, _) = GetCurrentUserContext();
        if (string.IsNullOrEmpty(userId))
        {
            var err = new CreateAppointmentToolResult
            {
                Basarili = false,
                Mesaj = "Yetkilendirme bilgisi bulunamadı."
            };
            return BuildResult(err, err.Mesaj, isError: true);
        }

        if (!DateOnly.TryParseExact(tarih.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            var err = new CreateAppointmentToolResult
            {
                Basarili = false,
                Mesaj = "Tarih formatı geçersiz. YYYY-AA-GG (ör. 2026-12-22) şeklinde giriniz."
            };
            return BuildResult(err, err.Mesaj);
        }

        if (!TimeOnly.TryParseExact(saat.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedTime))
        {
            var err = new CreateAppointmentToolResult
            {
                Basarili = false,
                Mesaj = "Saat formatı geçersiz. SS:DD (ör. 10:30) şeklinde giriniz."
            };
            return BuildResult(err, err.Mesaj);
        }

        var result = await _appointmentService.CreateAppointmentAsync(
            new CreateAppointmentRequest
            {
                PetId = hayvanId,
                VetServiceId = hizmetId,
                VeterinarianId = veterinerId,
                AppointmentDate = parsedDate,
                StartTime = parsedTime,
                OwnerNotes = string.IsNullOrWhiteSpace(notlar) ? null : notlar
            },
            userId,
            isAdmin);

        if (!result.Succeeded || result.Appointment is null)
        {
            var err = new CreateAppointmentToolResult
            {
                Basarili = false,
                YetkiHatasi = result.IsForbidden,
                Mesaj = result.ErrorMessage ?? "Randevu oluşturulamadı."
            };
            return BuildResult(err, err.Mesaj);
        }

        var appt = result.Appointment;
        var payload = new CreateAppointmentToolResult
        {
            Basarili = true,
            Mesaj = $"{appt.Pet?.Name} için {appt.AppointmentDate:dd.MM.yyyy} {appt.StartTime:HH:mm}-{appt.EndTime:HH:mm} saatine 'Bekliyor' durumunda randevu oluşturuldu.",
            Randevu = new McpAppointmentSummary
            {
                RandevuId = appt.Id,
                Hayvan = appt.Pet?.Name ?? string.Empty,
                Hizmet = appt.VetService?.Name ?? string.Empty,
                Hekim = appt.Veterinarian?.FullName ?? string.Empty,
                Tarih = appt.AppointmentDate.ToString("yyyy-MM-dd"),
                SaatAraligi = $"{appt.StartTime:HH:mm} - {appt.EndTime:HH:mm}",
                SureDakika = appt.DurationMinutes,
                UcretTl = appt.Price,
                Durum = AppointmentStatusHelper.ToTurkishName(appt.Status)
            }
        };

        return BuildResult(payload, payload.Mesaj);
    }

    private static CallToolResult BuildResult<T>(T payload, string summaryText, bool isError = false)
    {
        return new CallToolResult
        {
            IsError = isError,
            Content = [new TextContentBlock { Text = summaryText }],
            StructuredContent = JsonSerializer.SerializeToElement(payload, JsonOptions)
        };
    }

    private (string? UserId, bool IsAdmin, bool IsVet) GetCurrentUserContext()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return (null, false, false);
        }

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var isAdmin = user.IsInRole(AppRoles.Admin);
        var isVet = user.IsInRole(AppRoles.Veterinarian);
        return (userId, isAdmin, isVet);
    }

    private static McpVaccineItem MapVaccine(VaccinationScheduleItem v) => new()
    {
        AsiAdi = v.VaccineName,
        YapildigiTarih = v.AdministeredDate.ToString("yyyy-MM-dd"),
        SonrakiDozTarihi = v.NextDueDate?.ToString("yyyy-MM-dd") ?? string.Empty,
        Hekim = v.VeterinarianName ?? string.Empty,
        Durum = v.Status,
        Notlar = v.Notes ?? string.Empty
    };
}
