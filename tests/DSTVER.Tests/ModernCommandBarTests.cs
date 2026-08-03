using System.Reflection;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Commands;
using DSTVER.UI.Controls;

namespace DSTVER.Tests;

public sealed class ModernCommandBarTests
{
    [Fact]
    public void RefreshStates_ReappliesForegroundWhenCommandBecomesEnabled()
    {
        bool available = false;
        var command = new UiCommand
        {
            Id = "remove-part",
            Text = "Remove Part",
            Group = "Inspect",
            Presentation = CommandPresentation.Contextual,
            CanExecute = () => available,
            Execute = () => { }
        };
        ThemeContext theme = ThemeManager.GetContext(new AppSettings { ThemeMode = "Dark" });
        using var bar = new ModernCommandBar();

        bar.Render([command], item => item.Text, _ => { }, _ => false, theme);
        AntdUI.Button button = GetButton(bar, command.Id);
        Assert.False(button.Enabled);
        Assert.Equal(theme.Palette.DisabledText, button.ForeColor);

        available = true;
        bar.RefreshStates();

        Assert.True(button.Enabled);
        Assert.Equal(theme.Palette.TextPrimary, button.ForeColor);
    }

    private static AntdUI.Button GetButton(ModernCommandBar bar, string commandId)
    {
        FieldInfo field = typeof(ModernCommandBar).GetField(
            "buttons",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var buttons = (Dictionary<string, AntdUI.Button>)field.GetValue(bar)!;
        return buttons[commandId];
    }
}
