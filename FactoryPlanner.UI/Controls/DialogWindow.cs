using Avalonia.Controls;
using System;

namespace FactoryPlanner.UI.Controls;

public class DialogWindow : Window {
    public DialogWindow() {
        CanResize = false;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
    }

    protected override Type StyleKeyOverride => typeof(Window);
}
