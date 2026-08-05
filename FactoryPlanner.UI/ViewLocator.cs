using System;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI;

public class ViewLocator : IDataTemplate {
    public Control? Build(object? param) {
        if (param is null)
            return null;

        var name = param.GetType().FullName!.Replace("ViewModel", "View", StringComparison.Ordinal);
        var type = Type.GetType(name);

        if (type != null) {
            return (Control)Activator.CreateInstance(type)!;
        }

        return new AppText {
            Tone = AppTextTone.Error,
            Text = "Not Found: " + name
        };
    }

    public bool Match(object? data) {
        return data is ViewModelBase;
    }
}
