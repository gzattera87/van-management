using System.Text;
using Rapportini.Domain.Calendario;

namespace Rapportini.Tests;

/// <summary>add-planner: generatore iCalendar (RFC 5545).</summary>
public class ScrittoreICalendarTests
{
    private static readonly TimeZoneInfo Roma = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");
    private static readonly DateTimeOffset Modificato = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

    private static EventoCalendario Evento(DateOnly data, TimeOnly? ora, int minuti = 180, string titolo = "Giulia Verdi · Villa",
        string? descrizione = null) => new("lavoro-7@rapportini", 2, Modificato, data, ora, minuti, titolo,
        "Via Roma 12, 20900 Monza (MB)", descrizione, "https://app.example/oggi?azienda=1&data=2026-12-10");

    private static string Spiega(string ics) => ics.Replace("\r\n ", "");

    [Fact]
    public void Evento_con_ora_in_utc_con_avviso_e_identificativo()
    {
        var ics = ScrittoreICalendar.Scrivi("Lavori · Verde", Roma,
            [Evento(new DateOnly(2026, 12, 10), new TimeOnly(8, 0), descrizione: "Potatura siepi 3 h\nCon: Marco")]);

        var atteso = string.Join("\r\n",
            "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Rapportini//Pianificazione//IT", "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH", "X-WR-CALNAME:Lavori · Verde", "X-WR-TIMEZONE:Europe/Rome",
            "REFRESH-INTERVAL;VALUE=DURATION:PT1H", "X-PUBLISHED-TTL:PT1H",
            "BEGIN:VEVENT", "UID:lavoro-7@rapportini", "SEQUENCE:2", "DTSTAMP:20261201T093000Z",
            "DTSTART:20261210T070000Z", "DTEND:20261210T100000Z",
            "SUMMARY:Giulia Verdi · Villa", @"LOCATION:Via Roma 12\, 20900 Monza (MB)",
            @"DESCRIPTION:Potatura siepi 3 h\nCon: Marco",
            "URL:https://app.example/oggi?azienda=1&data=2026-12-10",
            "BEGIN:VALARM", "ACTION:DISPLAY", "DESCRIPTION:Giulia Verdi · Villa", "TRIGGER:-PT30M", "END:VALARM",
            "END:VEVENT", "END:VCALENDAR") + "\r\n";
        Assert.Equal(atteso, Spiega(ics));
    }

    [Fact]
    public void Giornata_intera_termina_il_giorno_dopo_con_avviso_alle_18_del_giorno_prima()
    {
        var ics = ScrittoreICalendar.Scrivi("Lavori", Roma, [Evento(new DateOnly(2026, 12, 31), null)]);

        Assert.Contains("DTSTART;VALUE=DATE:20261231\r\n", ics);
        Assert.Contains("DTEND;VALUE=DATE:20270101\r\n", ics);
        Assert.Contains("TRIGGER:-PT6H\r\n", ics);
    }

    [Theory]
    [InlineData(2027, 3, 27, 8, "20270327T070000Z")] // ora solare: UTC+1
    [InlineData(2027, 3, 28, 8, "20270328T060000Z")] // ora legale: UTC+2
    [InlineData(2027, 10, 31, 8, "20271031T070000Z")] // di nuovo ora solare
    [InlineData(2027, 3, 28, 2, "20270328T010000Z")] // le 2:00 non esistono: valgono le 3:00
    public void Il_cambio_d_ora_legale_sposta_l_istante_utc(int anno, int mese, int giorno, int ora, string atteso)
    {
        var ics = ScrittoreICalendar.Scrivi("Lavori", Roma, [Evento(new DateOnly(anno, mese, giorno), new TimeOnly(ora, 0), 60)]);

        Assert.Contains($"DTSTART:{atteso}\r\n", ics);
    }

    [Fact]
    public void Righe_piegate_a_75_ottetti_senza_spezzare_i_caratteri_accentati()
    {
        var descrizione = string.Concat(Enumerable.Repeat("però è già così 🌳 ", 20));
        var ics = ScrittoreICalendar.Scrivi("Lavori", Roma, [Evento(new DateOnly(2026, 12, 10), null, descrizione: descrizione)]);

        var righe = ics.Split("\r\n");
        Assert.All(righe, r => Assert.True(Encoding.UTF8.GetByteCount(r) <= 75, r));
        Assert.DoesNotContain(righe, r => r.Contains('�'));
        // Codificare e decodificare non altera nulla: nessun surrogato rimasto solo.
        Assert.Equal(ics, Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(ics)));
        Assert.Contains("DESCRIPTION:" + descrizione + "\r\n", Spiega(ics));
        Assert.DoesNotContain("\n", ics.Replace("\r\n", ""));
    }

    [Fact]
    public void Il_testo_si_protegge_con_le_sequenze_di_escape()
    {
        var ics = ScrittoreICalendar.Scrivi("Lavori", Roma,
            [Evento(new DateOnly(2026, 12, 10), null, titolo: @"A;B,C\D", descrizione: "uno\r\ndue\rtre")]);

        Assert.Contains(@"SUMMARY:A\;B\,C\\D" + "\r\n", ics);
        Assert.Contains(@"DESCRIPTION:uno\ndue\ntre" + "\r\n", ics);
    }
}
