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

    public static string DurumYazisi(ProjeDurumu durum) => durum switch
    {
        ProjeDurumu.Planlandi => "Planlandı",
        ProjeDurumu.DevamEdiyor => "Devam Ediyor",
        ProjeDurumu.Tamamlandi => "Tamamlandı",
        _ => durum.ToString()
    };

    // ListBox her kaydı bu metinle gösterir.
    public override string ToString() =>
        $"{Ad}  ·  %{Ilerleme}  ·  {DurumYazisi(Durum)}" + (string.IsNullOrEmpty(Not) ? "" : "  📝");
}
