namespace TimetableScheduler.Mock.Models;
public sealed class MockPeriod { public int Number { get; set; } public string StartTime { get; set; } = string.Empty; public string EndTime { get; set; } = string.Empty; public bool IsEnabled { get; set; } public bool IsLunch { get; set; } public bool IsNight { get; set; } }
