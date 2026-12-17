namespace CentralContabil.Servidor.Infra;

/// <summary>Datas sempre no fuso do escritório (FUSO_HORARIO no .env).</summary>
public sealed class Relogio(string fuso)
{
    private readonly TimeZoneInfo _fuso = Encontrar(fuso);

    private static TimeZoneInfo Encontrar(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Local; }
    }

    public DateOnly HojeData => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _fuso));
    public string Hoje => HojeData.ToString("yyyy-MM-dd");
    public string EmDias(int dias) => HojeData.AddDays(dias).ToString("yyyy-MM-dd");
}
