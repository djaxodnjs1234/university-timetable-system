using System;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace TimetableScheduler.Controls;

public sealed class BelowComboBox : ComboBox
{
    private Popup? _popup;
    private long _offsetCallbackToken;

    public BelowComboBox() => DropDownOpened += (_, _) => DispatcherQueue.TryEnqueue(PlacePopupBelow);

    protected override void OnApplyTemplate()
    {
        if (_popup is not null)
            _popup.UnregisterPropertyChangedCallback(Popup.VerticalOffsetProperty, _offsetCallbackToken);
        base.OnApplyTemplate();
        _popup = GetTemplateChild("Popup") as Popup;
        if (_popup is not null)
            _offsetCallbackToken = _popup.RegisterPropertyChangedCallback(Popup.VerticalOffsetProperty, (_, _) => PlacePopupBelow());
    }

    private void PlacePopupBelow()
    {
        if (!IsDropDownOpen || _popup is not { } popup)
            return;

        popup.HorizontalOffset = 0;
        // ComboBox centers its popup around the selected row during layout.
        // Keep its final offset at the button's bottom edge instead.
        if (Math.Abs(popup.VerticalOffset - ActualHeight) > 0.1)
            popup.VerticalOffset = ActualHeight;
    }
}
