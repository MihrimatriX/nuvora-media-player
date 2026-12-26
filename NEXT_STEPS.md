# Proje Durumu (26.12.2026)

Son yayın v0.3.1 (08.12.2026). Kurulum Velopack `Setup.exe` + portable zip (`release.yml`), tanıtım sayfası GitHub Pages'te.
Testler `dotnet test` ile çalışır; libmpv gerektiren 3 test `lib/libmpv-2.dll` yoksa atlanır.

## 26.12.2026'da eklenenler
- **Paketler:** Avalonia 12.2, DependencyInjection 11, xUnit v3, Test SDK 18, coverlet 10, libmpv 26.12.2026, GitHub Actions'ın
  güncel ana sürümleri. `xunit.v3` 3.2.2'de kaldı: Avalonia.Headless.XUnit 12 henüz 4.x desteklemiyor.
- **Güvenlik:** altyazı indirmede klasör dışına yazma, sınırsız boyut ve yabancı adres kapatıldı; kurulum klasörü diğer hesaplara
  kapalı; DLL/`yt-dlp` videonun klasöründen yüklenmiyor; tek örnek kanalı yalnızca aynı kullanıcıyla konuşuyor. Ayrıntı: README → Güvenlik.
- **Gizlilik ve disk:** geçmişi temizlemek kayıtlı kareleri de siliyor, kullanılmayan kareler açılışta temizleniyor; `app.log` 4 MB'ta dönüyor.
- **Dil:** görev çubuğu düğmeleri, atlama listesi ve video yüzeyi hatası artık arayüz dilini izliyor.
- **Video dışa aktarma:** açık video ya da A–B aralığı MP4 olarak kaydediliyor (`VideoExporter`, libmpv kodlama kipi). Ayarlar → Dışa Aktar'daki
  donanım, kodlayıcı ve deinterlace seçenekleri artık çalışıyor. Ayrıntı: README → Video dışa aktarma.
- **OpenSubtitles:** Ayarlar → Altyazı'ya API anahtarı eklendi; girilirse güncel API kullanılıyor.
- **Araçlar:** `get-libmpv.ps1` Windows PowerShell 5.1 ile de çalışıyor; Release akışı `0.4` girişini `0.4.0` sayıyor.

## 22.10.2026'da eklenenler
- **Katman 1 – sürücü VSR:** RTX VSR / Intel VSR (`vf=d3d11vpp=…:scaling-mode=nvidia|intel`, `hwdec=d3d11va`).
  Video büyütülürken shader katmanından önce denenir; mpv filtreyi reddederse shader katmanına düşer ve OSD'de
  gösterilir. Ayarlar → Video'dan kapatılabilir. Aynı ön ayara tekrar tıklamak yeniden dener.
- **RTX Video HDR anahtarı** artık çalışıyor (`nvidia-true-hdr` + `target-colorspace-hint`). İşlemci üzerinde
  çalışan 60/90/120 FPS filtresiyle birlikte kullanılamaz; anahtar kilitlenir ve tooltip nedenini söyler.
- **Kullanıcı ön ayarları:** Görüntü & Ses panelindeki profil menüsünden kaydet / uygula / yeniden adlandır / sil.
  Taban ön ayar, renk/keskinlik kaydırıcıları ve FPS hedefi saklanır (`settings.json` → `UserPresets`).
- **Genişletme noktaları:** `IFrameInterpolator` (SVP/RIFE), `IOfflineRemaster` + `RemasterKey` (TODO, UI yok).

## 24.10.2026'da eklenenler
- **Ses ve düğmeler:** ses kaydırıcısı sürüklenirken mpv'nin gecikmeli onayları kaydırıcıyı geri çekmiyor; sessizdeyken
  sesi değiştirmek sesi açıyor; tekerlek/touchpad küçük adımları biriktiriyor (touchpad'de ses artık zıplamıyor);
  hoparlör simgesi seviyeyi gösteriyor (0 / düşük / yüksek). Dosya sonunda Oynat baştan oynatıyor; ilk dosyada
  Önceki dosyayı başa sarıyor, son dosyada Sonraki "Listenin sonu" diyor. Tam ekran ve büyüt düğmeleri duruma göre simge
  değiştiriyor. Fare pencere dışında bırakılırsa ilerleme çubuğu donmuyor.
- **Renk ve sinema filtreleri** (`looks.glsl`, `ColorLooks`), V kısayolu, sağ tık menüsü, kullanıcı ön ayarlarında saklanır.
- **Performans:** time-pos güncellemeleri kısıldı (film başına ~4/sn, kısa kliplerde ≤30/sn; atlama ve duraklatma
  anında); istatistik kartı yalnızca açıkken hesaplanıyor; arabellek çubuğu bölüm işaretlerini her güncellemede yeniden
  kurmuyor; fare hareketi mpv'ye `sub-margin-y` yağdırmıyor; imleçler önbellekte; log yazımı arka plan iş parçacığında.
- **Windows Gezgini:** video küçük resim sağlayıcısı, `TypeOverlay` (köşede logo yok), PerceivedType, tür başına belge ikonu.

## Ayrı dal: Nöral Ultra (`ccr-c0f5c388-iejlqw-dlss5`)
- Deneysel "DLSS 5 tarzı, resmi değil" ön ayarı: CNN / sürücü VSR + `neural.glsl` yapı ve ton geçişi, iki kaydırıcı.
- Linux'ta gerçek mpv 0.37 + libplacebo 6.338 (Vulkan lavapipe) ile render edildi. Aynı sürümün OpenGL arka ucu
  ArtCNN'i derleyemiyor ("#extension directive ... in the middle of a shader"); Windows'taki sabitlenmiş libmpv'de denenmeli.
- Ad: arayüzde "Nöral Ultra" + "DLSS 5 tarzı · resmi değil" rozeti. "DLSS" NVIDIA'nın ticari markası; kart adını
  doğrudan "DLSS 5" yapmak hukuki risk taşır.

## Açık kalanlar
- **Avalonia 12 elle doğrulama:** çerçevesiz pencere (büyütme, tam ekran, kenardan boyutlandırma, farklı DPI'lı ikinci ekran),
  sürükle-bırak, menüler, panodan URL açma.
- **Dışa aktarmayı gerçek dosyalarla dene:** AMF ve QuickSync seçenekleri hiçbir kartta denenmedi; HDR10 ana ekran bilgileri (MaxCLL vb.) dosyaya yazılmıyor.
- **Kod imzalama yok:** SmartScreen uyarısı çıkar, güncellemelerin güvenliği yalnızca GitHub hesabına dayanır.
- **Lisans yok:** depo herkese açık ama kökte `LICENSE` dosyası bulunmuyor.
- **OpenSubtitles:** yeni API resmi belge açılamadığı için üçüncü taraf OpenAPI tanımına göre yazıldı ve gerçek anahtarla denenmedi. Anahtarsız arama hâlâ
  eski servisi `TemporaryUserAgent` kimliğiyle kullanıyor; o servis kapanırsa anahtar zorunlu olur.
- Filtreleri ve Gezgin küçük resimlerini Windows'ta elle doğrula: `looks.glsl` glslang ile derleniyor ama gerçek
  libplacebo + D3D11 üzerinde çalıştırılmadı; HDR (PQ) içerikte görünümler gama kodlu değerler üzerinde çalışır.
- Katman 1'i RTX 20+ veya Intel Arc olan bir makinede elle test et (Aktif katman = "Sürücü · RTX VSR", OSD fallback).
- Şartnamedeki örnek dosya seti (H.264, HEVC 10-bit, AV1, VP9, HDR10, çok parçalı MKV, ASS anime,
  AVI/WMV/MTS, bozuk dosya) ile elle oynatma turu.
- Linux/macOS: `MpvNative.cs` için libmpv adı çözücüsü.
