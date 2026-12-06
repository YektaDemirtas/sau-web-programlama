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

4. Uygulamayı derleyin ve çalıştırın:
   ```bash
   dotnet build
   dotnet run
   ```

---

## Rapor Bölümleri (Geliştirme Sürecinde Doldurulacaktır)

- **Veritabanı Modeli (ER Diyagramı):** Varlıklar ve migration'lar oluşturulduğunda eklenecektir.
- **Ekran Görüntüleri:** Arayüz ve paneller tamamlandığında eklenecektir.
- **REST API Uçları ve Örnek İstek/Cevaplar:** API modülü geliştirildiğinde eklenecektir.
- **MCP Araçları ve İstemci Test Ekran Görüntüleri:** MCP sunucusu entegre edildiğinde eklenecektir.
