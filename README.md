# Veteriner Takip Sistemi (VTS)

- **Öğrenci Numarası / Adı Soyadı:** B251210387 — Hasan Yekta Demirtaş
- **Ders:** Sakarya Üniversitesi Bilgisayar Mühendisliği — Web Programlama (2026-2027 Güz)
- **Ders Grubu:** 1/A
- **GitHub Deposu:** https://github.com/YektaDemirtas/sau-web-programlama

---

## Proje Hakkında

**Veteriner Takip Sistemi (VTS)**, ASP.NET Core MVC (.NET 10 LTS) kullanılarak geliştirilen bir **Veteriner Kliniği Randevu ve Hasta Takip Sistemi**dir.

Sistem kapsamında:
- Veteriner kliniklerinin çalışma saatleri, sunduğu hizmetler (muayene, aşı, kısırlaştırma, diş temizliği, bakım vb.), hizmet süreleri ve ücretleri yönetilir.
- Veteriner hekimlerin uzmanlık alanları, verebildiği hizmetler ve müsaitlik saatleri tanımlanır.
- Hayvan sahipleri sisteme üye olarak birden fazla evcil hayvan kaydedebilir; aşı takvimlerini ve geçmiş muayene notlarını takip edebilir.
- Çakışma kontrolü (hizmet süresi dâhil) ve onay mekanizması (`Bekliyor` / `Onaylandı` / `Reddedildi`) içeren randevu sistemi sunulur.
- LINQ tabanlı filtreleme ve DTO döndüren **REST API** uçları ile veritabanı raporlaması yapılır.
- **Model Context Protocol (MCP)** sunucusu aracılığıyla yapay zekâ asistanlarının (Claude Desktop, VS Code, MCP Inspector vb.) uygun randevu saatlerini sorgulayabilmesi, aşı takvimine erişebilmesi ve randevu oluşturabilmesi sağlanır.

## Kullanılan Teknolojiler

| Katman / Alan | Teknoloji |
|---|---|
| Framework | ASP.NET Core MVC (.NET 10 LTS) |
| Dil | C# |
| Veritabanı | PostgreSQL |
| ORM | Entity Framework Core (Code First, Migration) + `Npgsql` + LINQ |
| Kimlik Doğrulama & Yetkilendirme | ASP.NET Core Identity (`Admin`, `Veteriner`, `Üye`) |
| Yapay Zekâ Entegrasyonu | `ModelContextProtocol.AspNetCore` (MCP C# SDK) |
| Ön Yüz (Front-End) | Bootstrap 5, HTML5, CSS3, JavaScript, jQuery |

## Geliştirme Ortamı Kurulumu

### Gereksinimler
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [PostgreSQL 17+](https://www.postgresql.org/)
- `dotnet-ef` aracı (`dotnet tool install --global dotnet-ef --version 10.*`)

### Yerel Çalıştırma

1. Depoyu klonlayın:
   ```bash
   git clone https://github.com/YektaDemirtas/sau-web-programlama.git
   cd sau-web-programlama
   ```

2. PostgreSQL üzerinde `vts_db` veritabanını oluşturun:
   ```bash
   createdb vts_db
   ```

3. Bağlantı dizesini repoya yazmadan **User Secrets** ile tanımlayın:
   ```bash
   cd VTS
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=vts_db;Username=<KULLANICI>;Password=<PAROLA>"
   ```

4. Veritabanı tablolarını oluşturun:
   ```bash
   dotnet ef database update
   ```

5. Uygulamayı derleyin ve çalıştırın:
   ```bash
   dotnet build
   dotnet run
   ```

---

## Veritabanı Modeli (ER Diyagramı)

Uygulama, **Entity Framework Core (Code First)** ve **PostgreSQL** ile aşağıdaki ilişkisel veri modelini kullanır:

```mermaid
erDiagram
    ApplicationUser ||--o{ Pet : "sahiptir"
    ApplicationUser ||--o| Veterinarian : "hesap_eslesmesi"
    Clinic ||--o{ VetService : "sunar"
    Clinic ||--o{ Veterinarian : "calistirir"
    Veterinarian ||--o{ VeterinarianService : "verebilir"
    VetService ||--o{ VeterinarianService : "atanir"
    Veterinarian ||--o{ VeterinarianAvailability : "musaitlik"
    Pet ||--o{ VaccinationRecord : "asi_gecmisi"
    Veterinarian ||--o{ VaccinationRecord : "uygular"
    Pet ||--o{ Appointment : "randevu_alir"
    Veterinarian ||--o{ Appointment : "bakar"
    VetService ||--o{ Appointment : "hizmet_turu"

    Clinic {
        int Id PK
        string Name
        string Address
        string Phone
        time OpeningTime
        time ClosingTime
        string WorkingDays
    }
    VetService {
        int Id PK
        int ClinicId FK
        string Name
        int DurationMinutes
        decimal Price
        bool IsActive
    }
    Veterinarian {
        int Id PK
        int ClinicId FK
        string UserId FK
        string FullName
        string Specialty
        bool IsActive
    }
    VeterinarianAvailability {
        int Id PK
        int VeterinarianId FK
        int DayOfWeek
        time StartTime
        time EndTime
        bool IsActive
    }
    Pet {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        date BirthDate
        decimal WeightKg
        string PhotoUrl
    }
    VaccinationRecord {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        string VaccineName
        date AdministeredDate
        date NextDueDate
    }
    Appointment {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        int VetServiceId FK
        date AppointmentDate
        time StartTime
        time EndTime
        int DurationMinutes
        decimal Price
        int Status
        string ExaminationNotes
    }
```

## REST API Uçları

Tüm REST API uçları EF Core entity'leri yerine DTO döndürür, LINQ ile filtreleme/gruplama yapar ve uygun HTTP durum kodlarını (`200`, `201`, `400`, `401`, `403`, `404`) kullanır.

| Metot | Uç | Yetki | Açıklama |
|---|---|---|---|
| `GET` | `/api/veterinarians?clinicId=&serviceId=&specialty=` | Herkese açık | LINQ filtrelemeyle veteriner hekimleri, hizmetlerini ve müsaitliklerini listeler |
| `GET` | `/api/veterinarians/{id}` | Herkese açık | Belirli bir veteriner hekimin detay DTO'sunu döner |
| `GET` | `/api/veterinarians/available?serviceId=&date=` | Herkese açık | Belirli bir tarihte seçilen hizmet için uygun hekim ve boş saatleri döner |
| `GET` | `/api/pets/{id}/vaccinations` | Giriş gerekli (`Üye` kendi hayvanı, `Veteriner`/`Admin` tümü) | Evcil hayvanın aşı geçmişi, yaklaşan ve gecikmiş aşılarını döner |
| `GET` | `/api/appointments?status=&date=` | Giriş gerekli | Kullanıcının rolüne göre yetkili olduğu randevuları listeler |
| `POST` | `/api/appointments` | `Üye` / `Admin` | Çakışma ve müsaitlik kontrolü ile `Bekliyor` durumunda randevu oluşturur (`201 Created`) |
| `GET` | `/api/reports/service-revenue?from=&to=&clinicId=` | `Admin` | LINQ `GroupBy` ile hizmet türüne göre randevu sayısı ve ciro raporunu döner |

### Örnek REST API İsteği ve Cevabı

**İstek:**
```http
GET /api/veterinarians/available?serviceId=1&date=2026-12-15
Accept: application/json
```

**Cevap (`200 OK`):**
```json
{
  "serviceId": 1,
  "serviceName": "Genel Muayene",
  "durationMinutes": 30,
  "price": 600.00,
  "date": "2026-12-15",
  "message": null,
  "veterinarians": [
    {
      "veterinarianId": 1,
      "veterinarianName": "Dr. Ayşe Yılmaz",
      "specialty": "Küçük Hayvan, Cerrahi",
      "clinicName": "Sakarya Pati Veteriner Kliniği",
      "availableTimes": ["09:00", "09:30", "10:00", "10:30", "11:00"]
    }
  ]
}
```

## Yapay Zekâ Entegrasyonu — MCP (Model Context Protocol) Sunucusu

Uygulama, resmî `ModelContextProtocol.AspNetCore` paketi kullanılarak `/mcp` adresinde Streamable HTTP tabanlı bir MCP sunucusu barındırır.

- **Ortak Servis Katmanı:** Tüm MCP araçları, MVC sayfaları ve REST API ile aynı `IAppointmentService` ve `IVaccinationService` iş kurallarını kullanır.
- **Yetkilendirme ve Veri İzolasyonu:** `/mcp` ucu `McpPolicy` ile korunur. Kullanıcılar giriş yaptıktan sonra **MCP** (`/Account/McpToken`) sayfasından kendilerine özel bir `Bearer` erişim anahtarı oluşturabilir (veritabanında yalnızca SHA-256 özeti saklanır). Yetkisiz istekler `401 Unauthorized` döner ve her araç yalnızca oturum sahibinin yetkili olduğu verileri döndürür.

### Sunulan MCP Araçları

| Araç Adı | İşlem Türü | Parametreler | Açıklama |
|---|---|---|---|
| `hizmetler_ve_hayvanlar` | Okuma | — | Oturum sahibinin evcil hayvanlarını ve aktif hizmetleri ID bilgileriyle listeler |
| `uygun_saatler` | Okuma | `hizmetId`, `tarih` (`YYYY-AA-GG`) | Seçilen hizmet ve gün için boş hekimleri ve uygun saatleri döner |
| `asi_takvimi` | Okuma | `hayvanAdi` | Kullanıcının ilgili evcil hayvanının geçmiş, yaklaşan ve gecikmiş aşılarını döner |
| `randevu_olustur` | Yazma | `hayvanId`, `hizmetId`, `veterinerId`, `tarih`, `saat`, `notlar?` | `Bekliyor` durumunda randevu oluşturur; çakışma veya müsaitlik sorunu varsa nedenini açıklar |

### MCP Inspector ile Test Etme

1. Uygulamayı başlatın (`dotnet run`) ve tarayıcıdan bir kullanıcı hesabıyla giriş yapıp `/Account/McpToken` sayfasından erişim anahtarı oluşturun.
2. MCP Inspector'ı çalıştırın:
   ```bash
   npx @modelcontextprotocol/inspector
   ```
3. **Transport Type:** `Streamable HTTP`, **URL:** `http://localhost:<PORT>/mcp` seçin ve **Custom Headers** kısmına `Authorization: Bearer <OLUSTURULAN_ANAHTAR>` ekleyin.
4. `Tools` sekmesinden `asi_takvimi`, `uygun_saatler` ve `randevu_olustur` araçlarını çağırabilirsiniz.

## Rapor Bölümleri (Son Gün Tamamlanacaktır)

- **Ekran Görüntüleri:** Uygulama arayüzü ve MCP Inspector test ekran görüntüleri son gün eklenecektir.
