using System.Text.Json.Serialization;
using TimetableScheduler.Data;

namespace TimetableScheduler.Services;

[JsonSerializable(typeof(AppData))]
internal partial class SchedulerJsonContext : JsonSerializerContext
{
}
