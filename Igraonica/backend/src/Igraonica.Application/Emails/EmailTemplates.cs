using System.Globalization;
using System.Net;
using Igraonica.Domain.Entities;

namespace Igraonica.Application.Emails;

// HTML sadrzaj poruka. Poruke se ne salju odmah, vec se upisuju u tabelu OutboxMessages.
public static class EmailTemplates
{
    private static readonly CultureInfo Serbian = CultureInfo.GetCultureInfo("sr-Latn-RS");
    private static readonly TimeZoneInfo Belgrade = TimeZoneInfo.FindSystemTimeZoneById("Europe/Belgrade");

    private const string Wrapper = """
        <div style="font-family:Arial,Helvetica,sans-serif;max-width:520px;margin:0 auto;
                    background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #e1e3f0;">
          <div style="background:#0c1024;padding:28px 24px;text-align:center;">
            <h1 style="color:#3fbf22;margin:0;font-size:22px;letter-spacing:0.5px;">JOYLAND</h1>
            <p style="color:#ffffffb3;margin:4px 0 0;font-size:13px;">Igraonica &middot; Karadjordjeva 18, Smederevo</p>
          </div>
          <div style="padding:28px;color:#131629;font-size:15px;line-height:1.6;">
            {0}
          </div>
          <div style="padding:16px 28px;background:#f4f5fb;color:#676c93;font-size:12px;text-align:center;">
            Ovo je automatska poruka sistema za rezervaciju termina. Molimo ne odgovarajte na nju.<br/>
            063 645 886 &middot; igraonicajoyland@gmail.com
          </div>
        </div>
        """;

    public static (string Subject, string Body) EmailVerification(string firstName, string verifyUrl) => (
        "Potvrdite svoju adresu elektronske poste",
        Wrap($"""
            <p>Zdravo {Encode(firstName)},</p>
            <p>Hvala Vam na registraciji u sistem za rezervaciju rodjendanskih proslava
            igraonice JoyLand. Da biste mogli da napravite rezervaciju, potrebno je da
            potvrdite svoju adresu elektronske poste.</p>
            {Button(verifyUrl, "Potvrdi adresu")}
            <p style="color:#676c93;font-size:13px;">Ukoliko dugme ne radi, kopirajte sledecu adresu u
            pregledac:<br/>{Encode(verifyUrl)}</p>
            """));

    public static (string Subject, string Body) PasswordReset(string firstName, string resetUrl) => (
        "Zahtev za promenu lozinke",
        Wrap($"""
            <p>Zdravo {Encode(firstName)},</p>
            <p>Primili smo zahtev za promenu lozinke na Vasem nalogu. Kliknite na dugme
            ispod da biste postavili novu lozinku. Link vazi jedan sat. Ako niste Vi poslali
            ovaj zahtev, slobodno zanemarite ovu poruku.</p>
            {Button(resetUrl, "Postavi novu lozinku")}
            """));

    public static (string Subject, string Body) ReservationCreated(Reservation reservation) => (
        $"Zakazali ste termin u igraonici JoyLand - {reservation.ReservationNumber}",
        Wrap($"""
            <p>Zdravo!</p>
            <p>Zakazali ste termin za proslavu deteta <strong>{Encode(reservation.ChildName)}</strong>
            dana <strong>{Date(reservation.EventDate)}</strong> u igraonici JoyLand.</p>
            {DetailsTable(
                DetailRow("Broj rezervacije", reservation.ReservationNumber) +
                DetailRow("Datum proslave", Date(reservation.EventDate)) +
                DetailRow("Broj dece", reservation.NumberOfChildren.ToString(Serbian)) +
                DetailRow("Ukupna cena", Price(reservation.TotalPrice)))}
            <p><strong>Vazno:</strong> rezervacija ce biti automatski ponistena ukoliko do
            <strong>{LocalTime(reservation.ConfirmationDeadline)}</strong> licno ne
            dodjete u igraonicu radi potvrde termina.</p>
            <p>Vidimo se uskoro!<br/>Ekipa JoyLand</p>
            """));

    public static (string Subject, string Body) ReservationConfirmed(Reservation reservation) => (
        $"Rezervacija {reservation.ReservationNumber} je potvrdjena",
        Wrap($"""
            <p>Zdravo!</p>
            <p>Vas dolazak je zabelezen i rezervacija broj
            <strong>{reservation.ReservationNumber}</strong> za proslavu deteta
            <strong>{Encode(reservation.ChildName)}</strong> je potvrdjena.</p>
            {DetailsTable(
                DetailRow("Datum proslave", Date(reservation.EventDate)) +
                DetailRow("Ukupna cena", Price(reservation.TotalPrice)))}
            <p>Vidimo se na proslavi!<br/>Ekipa JoyLand</p>
            """));

    public static (string Subject, string Body) ReservationCancelled(Reservation reservation, string reason) => (
        $"Rezervacija {reservation.ReservationNumber} je otkazana",
        Wrap($"""
            <p>Zdravo,</p>
            <p>Rezervacija broj <strong>{reservation.ReservationNumber}</strong> za
            proslavu deteta <strong>{Encode(reservation.ChildName)}</strong> dana
            <strong>{Date(reservation.EventDate)}</strong> je otkazana.</p>
            <p style="color:#676c93;">Razlog: {Encode(reason)}</p>
            """));

    public static (string Subject, string Body) ReservationAutoExpired(Reservation reservation, int deadlineDays) => (
        $"Rezervacija {reservation.ReservationNumber} je istekla",
        Wrap($"""
            <p>Zdravo,</p>
            <p>Rezervacija broj <strong>{reservation.ReservationNumber}</strong> je
            automatski ponistena jer nije licno potvrdjena u roku od {deadlineDays} dana.
            Termin je ponovo slobodan.</p>
            """));

    private static string Wrap(string bodyHtml) => string.Format(Wrapper, bodyHtml);

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string Date(DateOnly date) => date.ToString("dd.MM.yyyy.", Serbian);

    private static string Price(decimal amount) => $"{amount.ToString("N0", Serbian)} RSD";

    private static string LocalTime(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, Belgrade).ToString("dd.MM.yyyy. HH:mm", Serbian);

    private static string Button(string href, string label) => $"""
        <p style="text-align:center;margin:24px 0;">
          <a href="{Encode(href)}" style="background:#7d50c5;color:#fff;padding:12px 24px;
             border-radius:999px;text-decoration:none;font-weight:bold;display:inline-block;">{label}</a>
        </p>
        """;

    private static string DetailRow(string label, string value) => $"""
        <tr>
          <td style="padding:6px 0;color:#676c93;">{label}</td>
          <td style="padding:6px 0;font-weight:bold;text-align:right;">{value}</td>
        </tr>
        """;

    private static string DetailsTable(string rows) => $"""
        <table style="width:100%;border-collapse:collapse;background:#f4f5fb;border-radius:12px;
                       padding:16px;margin:16px 0;">
          <tbody>{rows}</tbody>
        </table>
        """;
}
