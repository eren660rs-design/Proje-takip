# Proje Takip

Projeleri, ilerleme durumlarını ve teslim tarihlerini takip etmek için masaüstü uygulaması (Avalonia / .NET 10).

## Özellikler
- Proje ekleme, düzenleme, silme
- İlerleme yüzdesi ve durum (Planlandı / Devam Ediyor / Tamamlandı)
- Başlangıç ve teslim tarihi, geciken projelerin uyarısı
- Takvim görünümü
- Notlar

## Çalıştırma
```bash
dotnet run
```

## macOS uygulaması oluşturma
```bash
./build-mac.sh            # Apple Silicon
./build-mac.sh osx-x64    # Intel Mac
```
Çıktı: `dist/Proje Takip.app`. Uygulamalar klasörüne sürükleyip çift tıklayarak açabilirsiniz.

## Windows
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Veriler
Kayıtlar kullanıcının bilgisayarında tutulur, depoya gönderilmez:
- macOS: `~/Library/Application Support/ProjeTakip/projeler.json`
- Windows: `%APPDATA%\ProjeTakip\projeler.json`
