using System.Collections.ObjectModel;
namespace TimetableScheduler.Mock;
public sealed class MockDataIntegrityReport { public bool IsValid => Errors.Count == 0; public ObservableCollection<string> Errors { get; } = new(); public ObservableCollection<string> Warnings { get; } = new(); public int CheckedReferenceCount { get; set; } }
