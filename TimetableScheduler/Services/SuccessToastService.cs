namespace TimetableScheduler.Services;

public static class SuccessToastService
{
    public static event Action<string>? Requested;

    public static void Show(string message) => Requested?.Invoke(message);
}
