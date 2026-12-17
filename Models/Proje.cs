using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace ProjeTakip.Models;

public enum ProjeDurumu
{
    Planlandi,
    DevamEdiyor,
    Tamamlandi
}

public class Proje
{
    public string Ad { get; set; } = "";
    public string Sorumlu { get; set; } = "";
    public int Ilerleme { get; set; }
    public ProjeDurumu Durum { get; set; }
    public string Not { get; set; } = "";

    /// <summary>Projenin uygulamaya eklendiği an. Eski kayıtlarda boş olabilir.</summary>
    public DateTime? EklenmeTarihi { get; set; }

    /// <summary>İşe başlanan (ya da başlanacak) gün.</summary>
    public DateTime? BaslangicTarihi { get; set; }

    /// <summary>Teslim / bitiş tarihi (son gün).</summary>
    public DateTime? TeslimTarihi { get; set; }

    public static string DurumYazisi(ProjeDurumu durum) => durum switch
    {
        ProjeDurumu.Planlandi => "Planlandı",
        ProjeDurumu.DevamEdiyor => "Devam Ediyor",
        ProjeDurumu.Tamamlandi => "Tamamlandı",
        _ => durum.ToString()
    };

    public static string TarihYazisi(DateTime? t) => t?.ToString("dd.MM.yyyy") ?? "—";

    /// <summary>Tamamlanmamış ve teslim günü geçmiş mi?</summary>
    [JsonIgnore]
    public bool Gecikti => Durum != ProjeDurumu.Tamamlandi
                           && TeslimTarihi is { } t && t.Date < DateTime.Today;

    /// <summary>Teslime kalan gün; teslim tarihi yoksa null.</summary>
    [JsonIgnore]
    public int? KalanGun => TeslimTarihi is { } t ? (t.Date - DateTime.Today).Days : null;

    [JsonIgnore]
    public string TeslimOzeti
    {
        get
        {
            if (TeslimTarihi is not { } t) return "";
            if (Durum == ProjeDurumu.Tamamlandi) return $"Teslim {t:dd.MM}";
            var k = KalanGun!.Value;
            return k switch
            {
                < 0 => $"⚠ {-k} gün gecikti",
                0 => "⏰ Teslim bugün",
                _ => $"Teslime {k} gün"
            };
        }
    }

    [JsonIgnore] public string DurumMetni => DurumYazisi(Durum);
    [JsonIgnore] public string IlerlemeMetni => $"%{Ilerleme}";
    [JsonIgnore] public bool NotVar => !string.IsNullOrWhiteSpace(Not);
    [JsonIgnore] public string AltSatir =>
        string.Join("  ·  ", new[] { Sorumlu, TeslimOzeti }.Where(x => !string.IsNullOrWhiteSpace(x)));

    // ListBox her kaydı bu metinle gösterir.
    public override string ToString()
    {
        var teslim = TeslimOzeti;
        return $"{Ad}  ·  %{Ilerleme}  ·  {DurumYazisi(Durum)}"
               + (teslim.Length > 0 ? $"  ·  {teslim}" : "")
               + (string.IsNullOrEmpty(Not) ? "" : "  📝");
    }
}
