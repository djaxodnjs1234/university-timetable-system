using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace TimetableScheduler.Controls;

public sealed class HorizontalResizeGrip : Grid
{
    public HorizontalResizeGrip()
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
    }
}
