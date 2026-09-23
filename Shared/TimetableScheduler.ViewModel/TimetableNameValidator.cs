using System.Globalization;
using System.Text;

namespace TimetableScheduler.ViewModel;

public static class TimetableNameValidator
{
    public static bool ContainsEmoji(string? value) =>
        !string.IsNullOrEmpty(value)
        && value.EnumerateRunes().Any(rune =>
            Rune.GetUnicodeCategory(rune) == UnicodeCategory.OtherSymbol
            || rune.Value == 0xFE0F);
}
