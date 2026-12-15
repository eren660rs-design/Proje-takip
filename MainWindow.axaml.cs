using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Media;
using ProjeTakip.Models;
using ProjeTakip.Services;

namespace ProjeTakip;

public partial class MainWindow : Window
{
    private readonly JsonDepo _depo = new();
    private readonly List<Proje> _projeler;
    private Proje? _secili;
    private bool _listeYenileniyor;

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
        FormBasligi.Text = "Seçili proje";
        MesajGoster($"\"{p.Ad}\" seçildi. Sorumlu: {p.Sorumlu}, ilerleme: %{p.Ilerleme}, durum: {Proje.DurumYazisi(p.Durum)}.",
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

        var durum = (ProjeDurumu)Math.Max(0, DurumKutusu.SelectedIndex);

        // İş kuralı: %100 olan proje tamamlanmış sayılır.
        if (ilerleme == 100)
            durum = ProjeDurumu.Tamamlandi;

        return new Proje { Ad = ad, Sorumlu = sorumlu, Ilerleme = ilerleme, Durum = durum, Not = notMetni };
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

    // ---------- Mesaj alanı ----------

    private void MesajGoster(string metin, MesajTuru tur)
    {
        MesajMetni.Text = metin;
        MesajKutusu.Background = new SolidColorBrush(Color.Parse(tur switch
        {
            MesajTuru.Basari => "#E3F4E8",
            MesajTuru.Hata => "#FDECEC",
            _ => "#E8EEF9"
        }));
    }
}
