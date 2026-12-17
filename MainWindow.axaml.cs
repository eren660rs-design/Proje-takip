using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using ProjeTakip.Models;
using ProjeTakip.Services;

namespace ProjeTakip;

public partial class MainWindow : Window
{
    private readonly JsonDepo _depo = new();
    private readonly List<Proje> _projeler;
    private Proje? _secili;
    private bool _listeYenileniyor;
    private DateTime _takvimAyi = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private static readonly CultureInfo Tr = new("tr-TR");

    private enum MesajTuru { Bilgi, Basari, Hata }

    public MainWindow()
    {
        InitializeComponent();

        // Açılışta kayıtları JSON'dan yükle.
        _projeler = _depo.Yukle(out var hata);

        EkleButonu.Click += (_, _) => Ekle();
        GuncelleButonu.Click += (_, _) => Guncelle();
        SilButonu.Click += (_, _) => SilmeyiSor();
        SilOnayButonu.Click += (_, _) => SilmeyiOnayla();
        SilIptalButonu.Click += (_, _) => SilmeyiIptalEt();
        TemizleButonu.Click += (_, _) => FormuTemizle();
        FiltreTemizleButonu.Click += (_, _) => FiltreyiKaldir();

        AramaKutusu.TextChanged += (_, _) => ListeyiYenile();
        DurumFiltresi.SelectionChanged += (_, _) => ListeyiYenile();
        ProjeListesi.SelectionChanged += (_, _) => SecimDegisti();

        OncekiAyButonu.Click += (_, _) => { _takvimAyi = _takvimAyi.AddMonths(-1); TakvimiCiz(); };
        SonrakiAyButonu.Click += (_, _) => { _takvimAyi = _takvimAyi.AddMonths(1); TakvimiCiz(); };
        BugunButonu.Click += (_, _) => { _takvimAyi = new(DateTime.Today.Year, DateTime.Today.Month, 1); TakvimiCiz(); };
        TemaButonu.Click += (_, _) => TemayiDegistir();
        ActualThemeVariantChanged += (_, _) => TemaDegisti();
        TemayiYukle();
        AciklamalariCiz();

        ListeyiYenile();
        FormuTemizle();

        if (hata != null)
            MesajGoster(hata, MesajTuru.Hata);
        else
            MesajGoster($"{_projeler.Count} proje yüklendi.", MesajTuru.Bilgi);
    }

    // ---------- Liste, arama ve filtre ----------

    private void ListeyiYenile()
    {
        var aranan = (AramaKutusu.Text ?? "").Trim();
        var tr = new CultureInfo("tr-TR");

        IEnumerable<Proje> sonuc = _projeler;

        if (aranan.Length > 0)
            sonuc = sonuc.Where(p => tr.CompareInfo.IndexOf(p.Ad, aranan, CompareOptions.IgnoreCase) >= 0);

        // 0 = Tüm durumlar, 1.. = enum değeri + 1
        if (DurumFiltresi.SelectedIndex > 0)
        {
            var durum = (ProjeDurumu)(DurumFiltresi.SelectedIndex - 1);
            sonuc = sonuc.Where(p => p.Durum == durum);
        }

        var gorunen = sonuc.ToList();

        _listeYenileniyor = true;
        ProjeListesi.ItemsSource = gorunen;
        ProjeListesi.SelectedItem = _secili != null && gorunen.Contains(_secili) ? _secili : null;
        _listeYenileniyor = false;

        TakvimiCiz();

        SayacMetni.Text = gorunen.Count == _projeler.Count
            ? $"{_projeler.Count} proje"
            : $"{gorunen.Count} / {_projeler.Count} proje";
    }

    private void FiltreyiKaldir()
    {
        AramaKutusu.Text = "";
        DurumFiltresi.SelectedIndex = 0;
        ListeyiYenile();
        MesajGoster("Filtre kaldırıldı, tüm projeler gösteriliyor.", MesajTuru.Bilgi);
    }

    // ---------- Seçim ve ayrıntı ----------

    private void SecimDegisti()
    {
        if (_listeYenileniyor) return;

        OnayPaneli.IsVisible = false;

        if (ProjeListesi.SelectedItem is not Proje p)
            return;

        _secili = p;
        AdKutusu.Text = p.Ad;
        SorumluKutusu.Text = p.Sorumlu;
        IlerlemeKutusu.Text = p.Ilerleme.ToString();
        DurumKutusu.SelectedIndex = (int)p.Durum;
        NotKutusu.Text = p.Not;
        BaslangicSecici.SelectedDate = p.BaslangicTarihi;
        TeslimSecici.SelectedDate = p.TeslimTarihi;
        EklenmeMetni.Text = p.EklenmeTarihi is { } e
            ? $"Eklenme: {e.ToString("dd MMMM yyyy, HH:mm", Tr)}"
            : "Eklenme tarihi kayıtlı değil (eski kayıt).";
        FormBasligi.Text = "Seçili proje";
        MesajGoster($"\"{p.Ad}\" seçildi. Sorumlu: {p.Sorumlu}, ilerleme: %{p.Ilerleme}, durum: {Proje.DurumYazisi(p.Durum)}"
                    + (p.TeslimTarihi != null ? $", teslim: {Proje.TarihYazisi(p.TeslimTarihi)} ({p.TeslimOzeti})." : "."),
            MesajTuru.Bilgi);
    }

    private void FormuTemizle()
    {
        _secili = null;
        AdKutusu.Text = "";
        SorumluKutusu.Text = "";
        IlerlemeKutusu.Text = "";
        DurumKutusu.SelectedIndex = 0;
        NotKutusu.Text = "";
        BaslangicSecici.SelectedDate = DateTime.Today;
        TeslimSecici.SelectedDate = null;
        EklenmeMetni.Text = "Eklenme tarihi kaydederken otomatik yazılır.";
        FormBasligi.Text = "Yeni proje";
        OnayPaneli.IsVisible = false;

        _listeYenileniyor = true;
        ProjeListesi.SelectedItem = null;
        _listeYenileniyor = false;
    }

    // ---------- Giriş kontrolü ----------

    /// <summary>Formu okur ve doğrular. Geçersizse null döner ve uyarı gösterir.</summary>
    private Proje? FormuOku()
    {
        var ad = (AdKutusu.Text ?? "").Trim();
        var sorumlu = (SorumluKutusu.Text ?? "").Trim();
        var ilerlemeYazisi = (IlerlemeKutusu.Text ?? "").Trim();
        var notMetni = (NotKutusu.Text ?? "").Trim();

        if (ad.Length == 0)
        {
            MesajGoster("Proje adı boş olamaz.", MesajTuru.Hata);
            AdKutusu.Focus();
            return null;
        }
        if (sorumlu.Length == 0)
        {
            MesajGoster("Sorumlu alanı boş olamaz.", MesajTuru.Hata);
            SorumluKutusu.Focus();
            return null;
        }
        if (!int.TryParse(ilerlemeYazisi, out var ilerleme))
        {
            MesajGoster("İlerleme bir tam sayı olmalı (örnek: 40).", MesajTuru.Hata);
            IlerlemeKutusu.Focus();
            return null;
        }
        if (ilerleme < 0 || ilerleme > 100)
        {
            MesajGoster("İlerleme 0 ile 100 arasında olmalı.", MesajTuru.Hata);
            IlerlemeKutusu.Focus();
            return null;
        }

        var baslangic = BaslangicSecici.SelectedDate?.Date;
        var teslim = TeslimSecici.SelectedDate?.Date;
        if (baslangic != null && teslim != null && teslim < baslangic)
        {
            MesajGoster("Teslim tarihi başlangıç tarihinden önce olamaz.", MesajTuru.Hata);
            TeslimSecici.Focus();
            return null;
        }

        var durum = (ProjeDurumu)Math.Max(0, DurumKutusu.SelectedIndex);

        // İş kuralı: %100 olan proje tamamlanmış sayılır.
        if (ilerleme == 100)
            durum = ProjeDurumu.Tamamlandi;

        return new Proje
        {
            Ad = ad, Sorumlu = sorumlu, Ilerleme = ilerleme, Durum = durum, Not = notMetni,
            BaslangicTarihi = baslangic, TeslimTarihi = teslim
        };
    }

    private bool AyniAdVar(string ad, Proje? haric) =>
        _projeler.Any(p => p != haric && string.Equals(p.Ad, ad, StringComparison.CurrentCultureIgnoreCase));

    // ---------- CRUD ----------

    private void Ekle()
    {
        var yeni = FormuOku();
        if (yeni == null) return;

        if (AyniAdVar(yeni.Ad, null))
        {
            MesajGoster($"\"{yeni.Ad}\" adında bir proje zaten var.", MesajTuru.Hata);
            return;
        }

        yeni.EklenmeTarihi = DateTime.Now;
        _projeler.Add(yeni);
        if (!Kaydet()) { _projeler.Remove(yeni); return; }

        FormuTemizle();
        ListeyiYenile();
        MesajGoster($"\"{yeni.Ad}\" eklendi.", MesajTuru.Basari);
    }

    private void Guncelle()
    {
        if (_secili == null)
        {
            MesajGoster("Güncellemek için önce listeden bir proje seç.", MesajTuru.Hata);
            return;
        }

        var yeni = FormuOku();
        if (yeni == null) return;

        if (AyniAdVar(yeni.Ad, _secili))
        {
            MesajGoster($"\"{yeni.Ad}\" adında başka bir proje zaten var.", MesajTuru.Hata);
            return;
        }

        _secili.Ad = yeni.Ad;
        _secili.Sorumlu = yeni.Sorumlu;
        _secili.Ilerleme = yeni.Ilerleme;
        _secili.Durum = yeni.Durum;
        _secili.Not = yeni.Not;
        _secili.BaslangicTarihi = yeni.BaslangicTarihi;
        _secili.TeslimTarihi = yeni.TeslimTarihi;
        if (!Kaydet()) return;

        DurumKutusu.SelectedIndex = (int)_secili.Durum;

        // ItemsSource'u yeniden vererek liste metnini tazele.
        var guncellenen = _secili;
        ListeyiYenile();
        MesajGoster($"\"{guncellenen.Ad}\" güncellendi.", MesajTuru.Basari);
    }

    private void SilmeyiSor()
    {
        if (_secili == null)
        {
            MesajGoster("Silmek için önce listeden bir proje seç.", MesajTuru.Hata);
            return;
        }

        OnayMetni.Text = $"\"{_secili.Ad}\" projesi kalıcı olarak silinecek. Emin misin?";
        OnayPaneli.IsVisible = true;
    }

    private void SilmeyiIptalEt()
    {
        OnayPaneli.IsVisible = false;
        MesajGoster("Silme iptal edildi.", MesajTuru.Bilgi);
    }
    private void SilmeyiOnayla()
    {
        if (_secili == null) return;

        var silinen = _secili;
        var sira = _projeler.IndexOf(silinen);
        _projeler.Remove(silinen);
        if (!Kaydet()) { _projeler.Insert(sira, silinen); return; }

        FormuTemizle();
        ListeyiYenile();
        MesajGoster($"\"{silinen.Ad}\" silindi.", MesajTuru.Basari);
    }

    private bool Kaydet()
    {
        try
        {
            _depo.Kaydet(_projeler);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MesajGoster("Kayıt dosyasına yazılamadı: " + ex.Message, MesajTuru.Hata);
            return false;
        }
    }

    // ---------- Takvim ----------

    /// <summary>Etkin temadaki (açık/koyu) renk fırçası; anahtarlar App.axaml'da.</summary>
    private IBrush R(string ad) =>
        this.TryFindResource("Renk." + ad, ActualThemeVariant, out var v) && v is IBrush b ? b : Brushes.Gray;

    private Color RenkDegeri(string ad) => R(ad) is ISolidColorBrush b ? b.Color : Colors.Gray;

    private Color DurumRengi(Proje p) =>
        p.Gecikti ? RenkDegeri("DurumGecikti") : p.Durum switch
        {
            ProjeDurumu.Planlandi => RenkDegeri("DurumPlanlandi"),
            ProjeDurumu.DevamEdiyor => RenkDegeri("DurumDevam"),
            _ => RenkDegeri("DurumTamam")
        };

    private enum OlayTuru { Eklendi, Baslangic, Teslim }

    private static string OlayIsareti(OlayTuru t) => t switch
    {
        OlayTuru.Eklendi => "＋",
        OlayTuru.Baslangic => "▸",
        _ => "⚑"
    };

    private void TakvimiCiz()
    {
        AyBasligi.Text = _takvimAyi.ToString("MMMM yyyy", Tr);
        TakvimIzgara.Children.Clear();

        // Pazartesiden başlayan 6 haftalık ızgara.
        var fark = ((int)_takvimAyi.DayOfWeek + 6) % 7;
        var ilkGun = _takvimAyi.AddDays(-fark);

        for (var i = 0; i < 42; i++)
            TakvimIzgara.Children.Add(GunHucresi(ilkGun.AddDays(i)));

        TeslimListesiniCiz();
    }

    private Control GunHucresi(DateTime gun)
    {
        var buAy = gun.Month == _takvimAyi.Month;
        var bugun = gun == DateTime.Today;

        var olaylar = new List<(Proje p, OlayTuru tur)>();
        foreach (var p in _projeler)
        {
            if (p.TeslimTarihi?.Date == gun) olaylar.Add((p, OlayTuru.Teslim));
            if (p.BaslangicTarihi?.Date == gun) olaylar.Add((p, OlayTuru.Baslangic));
            if (p.EklenmeTarihi?.Date == gun) olaylar.Add((p, OlayTuru.Eklendi));
        }
        olaylar = olaylar.OrderByDescending(o => o.tur).ToList();

        var dock = new DockPanel { LastChildFill = true };

        var gunNo = new TextBlock
        {
            Text = gun.Day.ToString(),
            FontSize = 13,
            FontWeight = bugun ? FontWeight.Bold : FontWeight.Normal,
            Foreground = bugun ? R("Vurgu") : R("YaziIkincil"),
            Margin = new Thickness(2, 0, 0, 2)
        };
        DockPanel.SetDock(gunNo, Dock.Top);
        dock.Children.Add(gunNo);

        // Alt kısım: o gün süren her proje için ince bir şerit (başlangıç → teslim).
        var seritler = new StackPanel { Spacing = 2, Margin = new Thickness(0, 2, 0, 0) };
        foreach (var p in _projeler)
        {
            if (p.BaslangicTarihi is not { } b || p.TeslimTarihi is not { } t) continue;
            if (gun < b.Date || gun > t.Date) continue;
            var serit = new Border
            {
                Height = 3,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(DurumRengi(p), 0.55)
            };
            ToolTip.SetTip(serit, $"{p.Ad}: {Proje.TarihYazisi(b)} → {Proje.TarihYazisi(t)}");
            seritler.Children.Add(serit);
        }
        DockPanel.SetDock(seritler, Dock.Bottom);
        dock.Children.Add(seritler);

        var etiketler = new StackPanel { Spacing = 2 };
        const int enFazla = 3;
        foreach (var (p, tur) in olaylar.Take(enFazla))
            etiketler.Children.Add(ProjeEtiketi(p, tur));
        if (olaylar.Count > enFazla)
        {
            var kalan = olaylar.Skip(enFazla).ToList();
            var dahaFazla = new TextBlock
            {
                Text = $"+{kalan.Count} daha",
                FontSize = 11,
                Foreground = R("YaziSoluk")
            };
            ToolTip.SetTip(dahaFazla, string.Join("\n", kalan.Select(o => $"{OlayIsareti(o.tur)} {o.p.Ad}")));
            etiketler.Children.Add(dahaFazla);
        }
        dock.Children.Add(etiketler);

        return new Border
        {
            Background = bugun ? R("TakvimBugun") : R("TakvimHucre"),
            BorderBrush = bugun ? R("Vurgu") : R("TakvimKenar"),
            BorderThickness = new Thickness(bugun ? 2 : 1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4),
            MinHeight = 78,
            Opacity = buAy ? 1 : 0.45,
            ClipToBounds = true,
            Child = dock
        };
    }

    private Control ProjeEtiketi(Proje p, OlayTuru tur)
    {
        var renk = DurumRengi(p);
        var eklendi = tur == OlayTuru.Eklendi;

        var etiket = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(4, 1),
            Background = eklendi ? R("EklendiZemin") : new SolidColorBrush(renk, tur == OlayTuru.Teslim ? 1 : 0.16),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new TextBlock
            {
                Text = $"{OlayIsareti(tur)} {p.Ad}",
                FontSize = 11,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = eklendi ? R("YaziIkincil")
                    : tur == OlayTuru.Teslim ? Brushes.White : new SolidColorBrush(renk)
            }
        };

        var neZaman = tur switch
        {
            OlayTuru.Eklendi => "Eklendi",
            OlayTuru.Baslangic => "Başlangıç",
            _ => "Teslim"
        };
        ToolTip.SetTip(etiket,
            $"{p.Ad} — {neZaman}\n{Proje.DurumYazisi(p.Durum)} · %{p.Ilerleme} · {p.Sorumlu}"
            + (p.TeslimOzeti.Length > 0 ? $"\n{p.TeslimOzeti}" : ""));
        etiket.PointerPressed += (_, _) => ProjeyiAc(p);
        return etiket;
    }

    private void TeslimListesiniCiz()
    {
        TeslimListesi.Children.Clear();

        var acik = _projeler
            .Where(p => p.TeslimTarihi != null && p.Durum != ProjeDurumu.Tamamlandi)
            .OrderBy(p => p.TeslimTarihi)
            .ToList();

        if (acik.Count == 0)
        {
            TeslimListesi.Children.Add(new TextBlock
            {
                Text = "Teslim tarihi girilmiş açık proje yok. Projeler sekmesinde bir projeye teslim tarihi ver.",
                FontSize = 13, Foreground = R("YaziSoluk"), TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var p in acik)
        {
            var renk = DurumRengi(p);
            var satir = new Border
            {
                BorderBrush = new SolidColorBrush(renk),
                BorderThickness = new Thickness(4, 0, 0, 0),
                Background = R("SatirZemin"),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = p.Ad, FontSize = 14, FontWeight = FontWeight.SemiBold,
                                        Foreground = R("Yazi"), TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = $"{p.TeslimTarihi!.Value.ToString("dd MMMM ddd", Tr)}  ·  {p.TeslimOzeti}",
                                        FontSize = 12,
                                        Foreground = p.Gecikti ? R("DurumGecikti") : R("YaziIkincil") }
                    }
                }
            };
            satir.PointerPressed += (_, _) => ProjeyiAc(p);
            TeslimListesi.Children.Add(satir);
        }
    }

    private void AciklamalariCiz()
    {
        Aciklamalar.Children.Clear();
        (string metin, Color renk)[] satirlar =
        {
            ("Planlandı", RenkDegeri("DurumPlanlandi")),
            ("Devam ediyor", RenkDegeri("DurumDevam")),
            ("Tamamlandı", RenkDegeri("DurumTamam")),
            ("Gecikmiş teslim", RenkDegeri("DurumGecikti"))
        };
        foreach (var (metin, renk) in satirlar)
            Aciklamalar.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children =
                {
                    new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(3),
                                 Background = new SolidColorBrush(renk), VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = metin, FontSize = 13, Foreground = R("YaziIkincil") }
                }
            });

        Aciklamalar.Children.Add(new TextBlock
        {
            Text = "＋ eklendi   ▸ başlangıç   ⚑ teslim\nAlttaki ince şerit: projenin süren günleri.",
            FontSize = 13, Foreground = R("YaziIkincil"), Margin = new Thickness(0, 6, 0, 0)
        });
    }

    /// <summary>Takvimden tıklanan projeyi Projeler sekmesinde seçili hale getirir.</summary>
    private void ProjeyiAc(Proje p)
    {
        AramaKutusu.Text = "";
        DurumFiltresi.SelectedIndex = 0;
        ListeyiYenile();
        Sekmeler.SelectedIndex = 0;
        ProjeListesi.SelectedItem = p;
        ProjeListesi.ScrollIntoView(p);
    }

    // ---------- Mesaj alanı ----------

    private MesajTuru _sonMesajTuru = MesajTuru.Bilgi;

    private void MesajGoster(string metin, MesajTuru tur)
    {
        MesajMetni.Text = metin;
        _sonMesajTuru = tur;
        MesajRenginiUygula();
    }

    private void MesajRenginiUygula() =>
        MesajKutusu.Background = R(_sonMesajTuru switch
        {
            MesajTuru.Basari => "MesajBasari",
            MesajTuru.Hata => "TehlikeZemin",
            _ => "MesajZemin"
        });

    // ---------- Tema (Sistem / Açık / Koyu) ----------

    private static readonly string TemaDosyasi = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ProjeTakip", "tema.txt");

    private static readonly string[] Temalar = { "Sistem", "Açık", "Koyu" };
    private int _tema;

    private void TemayiYukle()
    {
        try
        {
            if (File.Exists(TemaDosyasi))
                _tema = Math.Max(0, Array.IndexOf(Temalar, File.ReadAllText(TemaDosyasi).Trim()));
        }
        catch (IOException) { }
        TemayiUygula();
    }

    private void TemayiDegistir()
    {
        _tema = (_tema + 1) % Temalar.Length;
        TemayiUygula();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(TemaDosyasi)!);
            File.WriteAllText(TemaDosyasi, Temalar[_tema]);
        }
        catch (IOException) { }
    }

    private void TemayiUygula()
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = _tema switch
            {
                1 => ThemeVariant.Light,
                2 => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };
        TemaButonu.Content = _tema switch
        {
            1 => "☀  Açık",
            2 => "☾  Koyu",
            _ => "◐  Sistem"
        };
    }

    /// <summary>Tema değişince kodla çizilen parçaları yeni renklerle yeniden çiz.</summary>
    private void TemaDegisti()
    {
        TakvimiCiz();
        AciklamalariCiz();
        MesajRenginiUygula();
    }
}
