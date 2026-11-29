using Igraonica.Domain.Entities;
using Igraonica.Domain.Enums;

namespace Igraonica.UnitTests.Helpers;

internal static class TestFactory
{
    public static Package CreatePackage(decimal basePrice = 9000m, decimal pricePerChild = 900m) =>
        Package.Create(PackageType.Basic, "Osnovni paket", "Opis paketa", basePrice, pricePerChild);

    public static TimeSlot CreateTimeSlot(string name = "Prepodnevni termin") =>
        TimeSlot.Create(new TimeOnly(10, 0), new TimeOnly(12, 0), name);

    public static User CreateVerifiedUser(DateTimeOffset now, string email = "roditelj@example.com")
    {
        var user = User.Register(email, "hash", "Ana", "Jovanovic", "0641234567", "token", now);
        user.VerifyEmail("token");
        return user;
    }

    public static Reservation CreateReservation(
        DateTimeOffset now, DateOnly? eventDate = null, int confirmationDeadlineDays = 5,
        Package? package = null, Guid? userId = null, Guid? timeSlotId = null)
    {
        package ??= CreatePackage();
        var date = eventDate ?? DateOnly.FromDateTime(now.Date).AddDays(30);

        return Reservation.Create(
            userId: userId ?? Guid.NewGuid(),
            childName: "Marko",
            childAge: 6,
            eventDate: date,
            timeSlotId: timeSlotId ?? Guid.NewGuid(),
            numberOfChildren: 10,
            package: package,
            now: now,
            confirmationDeadlineDays: confirmationDeadlineDays);
    }

    public static Reservation CreateReservationInStatus(ReservationStatus status, DateTimeOffset now, DateOnly eventDate)
    {
        var reservation = CreateReservation(now, eventDate);

        switch (status)
        {
            case ReservationStatus.Confirmed:
                reservation.ConfirmArrival(now.AddDays(1));
                break;
            case ReservationStatus.AutoExpired:
                reservation.AutoExpire(reservation.ConfirmationDeadline);
                break;
            case ReservationStatus.CancelledByClient:
                reservation.CancelByClient("Razlog otkazivanja proslave.", now, 0);
                break;
            case ReservationStatus.CancelledByAdmin:
                reservation.CancelByAdmin(now);
                break;
            case ReservationStatus.Completed:
                reservation.ConfirmArrival(now.AddDays(1));
                reservation.Complete(new DateTimeOffset(eventDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
                break;
        }

        return reservation;
    }
}
