using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProjeTakip.Models;

namespace ProjeTakip.Services;

public class JsonDepo
{
    private static readonly JsonSerializerOptions Ayarlar = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string DosyaYolu { get; }

    public JsonDepo(string dosyaAdi = "projeler.json")
    {
        DosyaYolu = Path.Combine(AppContext.BaseDirectory, dosyaAdi);
    }

    /// <summary>
    /// Dosya yoksa boş liste döner. Dosya bozuksa hata mesajı ile boş liste döner.
    /// </summary>
    public List<Proje> Yukle(out string? hata)
    {
        hata = null;
        if (!File.Exists(DosyaYolu))
            return new List<Proje>();

        try
        {
            var json = File.ReadAllText(DosyaYolu);
            return JsonSerializer.Deserialize<List<Proje>>(json, Ayarlar) ?? new List<Proje>();
        }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            hata = "projeler.json okunamadı (dosya bozuk olabilir). Boş listeyle başlandı.";
            return new List<Proje>();
        }
    }

    public void Kaydet(List<Proje> projeler)
    {
        var json = JsonSerializer.Serialize(projeler, Ayarlar);
        File.WriteAllText(DosyaYolu, json);
    }
}
