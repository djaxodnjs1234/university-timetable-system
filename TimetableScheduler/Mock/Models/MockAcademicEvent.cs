using System; namespace TimetableScheduler.Mock.Models;
public sealed class MockAcademicEvent { public string Id { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; public DateTimeOffset Date { get; set; } public string Type { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; }
