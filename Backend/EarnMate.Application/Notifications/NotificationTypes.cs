namespace EarnMate.Application.Notifications;

public static class NotificationTypes
{
    public const string ApplicationSubmitted = "ApplicationSubmitted";
    public const string ApplicationOffer = "ApplicationOffer";
    public const string ApplicationRejected = "ApplicationRejected";
    public const string ApplicationHired = "ApplicationHired";
    public const string OfferAccepted = "OfferAccepted";
    public const string ShiftUpdated = "ShiftUpdated";
    public const string AttendanceCheckIn = "AttendanceCheckIn";
}

public static class NotificationReferenceTypes
{
    public const string ShiftApplication = "ShiftApplication";
    public const string Shift = "Shift";
}
