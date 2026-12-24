using System.Globalization;
using System.Text;

namespace Allestimenti.Domain.Calendario;

/// <summary>
/// Evento da scrivere nel calendario. Con <see cref="OraInizio"/> (ora locale dell'azienda) dura
/// <see cref="DurataMinuti"/>; senza è di giornata intera.
/// </summary>
public sealed record EventoCalendario(string Uid, int Sequenza, DateTimeOffset ModificatoIl, DateOnly Data, TimeOnly? OraInizio,
    int DurataMinuti, string Titolo, string? Luogo = null, string? Descrizione = null, string? Url = null);

/// <summary>
/// iCalendar (RFC 5545) con le sole proprietà che servono: testo con escaping, righe piegate a 75 ottetti UTF-8 e
/// terminate da CRLF. Le ore sono scritte in UTC, così non serve un blocco VTIMEZONE.
/// </summary>
public static class ScrittoreICalendar
{
    private const int OttettiPerRiga = 75;
    /// <summary>Avviso di un evento con ora: 30 minuti prima.</summary>
    private const string AvvisoConOra = "-PT30M";
    /// <summary>Avviso di un evento di giornata intera: alle 18:00 del giorno prima.</summary>
    private const string AvvisoGiornataIntera = "-PT6H";

    public static string Scrivi(string nome, TimeZoneInfo fuso, IEnumerable<EventoCalendario> eventi)
    {
        var s = new StringBuilder();
        Riga(s, "BEGIN:VCALENDAR");
        Riga(s, "VERSION:2.0");
        Riga(s, "PRODID:-//Allestimenti//Pianificazione//IT");
        Riga(s, "CALSCALE:GREGORIAN");
        Riga(s, "METHOD:PUBLISH");
        Riga(s, "X-WR-CALNAME:" + Testo(nome));
        Riga(s, "X-WR-TIMEZONE:" + fuso.Id);
        Riga(s, "REFRESH-INTERVAL;VALUE=DURATION:PT1H");
        Riga(s, "X-PUBLISHED-TTL:PT1H");
        foreach (var e in eventi) Evento(s, fuso, e);
        Riga(s, "END:VCALENDAR");
        return s.ToString();
    }

    private static void Evento(StringBuilder s, TimeZoneInfo fuso, EventoCalendario e)
    {
        Riga(s, "BEGIN:VEVENT");
        Riga(s, "UID:" + e.Uid);
        Riga(s, "SEQUENCE:" + e.Sequenza.ToString(CultureInfo.InvariantCulture));
        Riga(s, "DTSTAMP:" + Utc(e.ModificatoIl.UtcDateTime));
        if (e.OraInizio is { } ora)
        {
            var inizio = InUtc(e.Data.ToDateTime(ora), fuso);
            Riga(s, "DTSTART:" + Utc(inizio));
            Riga(s, "DTEND:" + Utc(inizio.AddMinutes(e.DurataMinuti)));
        }
        else
        {
            Riga(s, "DTSTART;VALUE=DATE:" + Giorno(e.Data));
            Riga(s, "DTEND;VALUE=DATE:" + Giorno(e.Data.AddDays(1)));
        }
        Riga(s, "SUMMARY:" + Testo(e.Titolo));
        if (!string.IsNullOrEmpty(e.Luogo)) Riga(s, "LOCATION:" + Testo(e.Luogo));
        if (!string.IsNullOrEmpty(e.Descrizione)) Riga(s, "DESCRIPTION:" + Testo(e.Descrizione));
        if (!string.IsNullOrEmpty(e.Url)) Riga(s, "URL:" + e.Url);
        Riga(s, "BEGIN:VALARM");
        Riga(s, "ACTION:DISPLAY");
        Riga(s, "DESCRIPTION:" + Testo(e.Titolo));
        Riga(s, "TRIGGER:" + (e.OraInizio is null ? AvvisoGiornataIntera : AvvisoConOra));
        Riga(s, "END:VALARM");
        Riga(s, "END:VEVENT");
    }

    /// <summary>Un'ora che il passaggio all'ora legale salta (es. 2:30) vale un'ora più avanti.</summary>
    private static DateTime InUtc(DateTime locale, TimeZoneInfo fuso)
        => TimeZoneInfo.ConvertTimeToUtc(fuso.IsInvalidTime(locale) ? locale.AddHours(1) : locale, fuso);

    private static string Utc(DateTime d) => d.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
    private static string Giorno(DateOnly d) => d.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    private static string Testo(string valore) => valore.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,")
        .Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "\\n");

    /// <summary>Scrive la riga spezzandola ogni 75 ottetti, senza dividere un carattere; le continuazioni iniziano con uno spazio.</summary>
    private static void Riga(StringBuilder s, string riga)
    {
        var ottetti = 0;
        foreach (var carattere in riga.EnumerateRunes())
        {
            if (ottetti + carattere.Utf8SequenceLength > OttettiPerRiga)
            {
                s.Append("\r\n ");
                ottetti = 1;
            }
            s.Append(carattere.ToString());
            ottetti += carattere.Utf8SequenceLength;
        }
        s.Append("\r\n");
    }
}
