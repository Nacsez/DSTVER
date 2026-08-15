using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class PartsListAliasDialogTests
{
    [Fact]
    public void Validation_NormalizesAValidNameAndExistingFolder()
    {
        string inputPath = Path.Combine(Path.GetTempPath(), ".");

        bool valid = PartsListAliasDialog.TryValidateAlias(
            "  Shop 2  ",
            inputPath,
            ["Archive"],
            out string name,
            out string path,
            out string error);

        Assert.True(valid);
        Assert.Equal("Shop 2", name);
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(inputPath)),
            path);
        Assert.Empty(error);
    }

    [Theory]
    [InlineData(null, "C:\\", "Enter an alias name.")]
    [InlineData("   ", "C:\\", "Enter an alias name.")]
    [InlineData("Shop", null, "Choose a folder for this alias.")]
    [InlineData("Shop", "relative-folder", "Choose a full folder path.")]
    [InlineData("Shop", "C:\\invalid\0path", "The folder path is not valid.")]
    public void Validation_RejectsBlankOrInvalidInputs(
        string? nameInput,
        string? pathInput,
        string expectedError)
    {
        bool valid = PartsListAliasDialog.TryValidateAlias(
            nameInput,
            pathInput,
            [],
            out string name,
            out string path,
            out string error);

        Assert.False(valid);
        Assert.Equal(expectedError, error);
        Assert.Empty(path);
        if (string.IsNullOrWhiteSpace(nameInput))
        {
            Assert.Empty(name);
        }
    }

    [Fact]
    public void Validation_RejectsDuplicateNamesCaseInsensitively()
    {
        bool valid = PartsListAliasDialog.TryValidateAlias(
            " shop 2 ",
            Path.GetTempPath(),
            ["Archive", "SHOP 2"],
            out string name,
            out string path,
            out string error);

        Assert.False(valid);
        Assert.Equal("shop 2", name);
        Assert.Empty(path);
        Assert.Contains("already exists", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validation_RejectsMissingFolder()
    {
        string missing = Path.Combine(
            Path.GetTempPath(),
            $"dstver-alias-missing-{Guid.NewGuid():N}");

        bool valid = PartsListAliasDialog.TryValidateAlias(
            "Remote shop",
            missing,
            [],
            out _,
            out string path,
            out string error);

        Assert.False(valid);
        Assert.Empty(path);
        Assert.Equal("The folder does not exist or is unavailable.", error);
    }

    [Fact]
    public void Dialog_ExposesAccessibleFieldsAndCommitsOnlyValidatedValues()
    {
        RunOnStaThread(() =>
        {
            var settings = new AppSettings
            {
                ThemeMode = "Dark",
                FontSize = 10,
                UiDensity = "Comfortable",
                PartsPath = Path.GetTempPath()
            };
            using var dialog = new PartsListAliasDialog(
                settings,
                ["Existing"],
                Path.GetTempPath());

            Control nameInput = Assert.Single(dialog.Controls.Find("AliasNameInput", true));
            Control pathInput = Assert.Single(dialog.Controls.Find("AliasPathInput", true));
            Control browseButton = Assert.Single(
                dialog.Controls.Find("BrowseAliasFolderButton", true));
            Control addButton = Assert.Single(dialog.Controls.Find("AddAliasButton", true));
            Control cancelButton = Assert.Single(dialog.Controls.Find("CancelAliasButton", true));
            Control validation = Assert.Single(
                dialog.Controls.Find("AliasValidationLabel", true));

            Assert.Equal("Alias name", nameInput.AccessibleName);
            Assert.False(string.IsNullOrWhiteSpace(nameInput.AccessibleDescription));
            Assert.Equal("Alias folder", pathInput.AccessibleName);
            Assert.False(string.IsNullOrWhiteSpace(pathInput.AccessibleDescription));
            Assert.Equal(AccessibleRole.PushButton, browseButton.AccessibleRole);
            Assert.Equal(AccessibleRole.PushButton, addButton.AccessibleRole);
            Assert.Equal(AccessibleRole.PushButton, cancelButton.AccessibleRole);
            Assert.Equal(AccessibleRole.Alert, validation.AccessibleRole);
            Assert.Equal(FormBorderStyle.FixedDialog, dialog.FormBorderStyle);
            Assert.False(dialog.MinimizeBox);
            Assert.False(dialog.MaximizeBox);
            Assert.False(dialog.ShowInTaskbar);
            Assert.NotNull(dialog.Icon);
            Assert.Empty(dialog.AliasName);
            Assert.Empty(dialog.AliasPath);

            SetInputText(nameInput, "  Fabrication  ");
            SetInputText(pathInput, Path.GetTempPath());
            InvokeAccept(dialog);

            Assert.Equal(DialogResult.OK, dialog.DialogResult);
            Assert.Equal("Fabrication", dialog.AliasName);
            Assert.Equal(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())),
                dialog.AliasPath);
        });
    }

    [Fact]
    public void Dialog_InvalidSubmissionStaysOpenAndLeavesResultsUntouched()
    {
        RunOnStaThread(() =>
        {
            using var dialog = new PartsListAliasDialog(
                new AppSettings { PartsPath = Path.GetTempPath() },
                ["Existing"],
                Path.GetTempPath());
            Control nameInput = Assert.Single(dialog.Controls.Find("AliasNameInput", true));
            Control validation = Assert.Single(
                dialog.Controls.Find("AliasValidationLabel", true));

            SetInputText(nameInput, " existing ");
            InvokeAccept(dialog);

            Assert.NotEqual(DialogResult.OK, dialog.DialogResult);
            Assert.Empty(dialog.AliasName);
            Assert.Empty(dialog.AliasPath);
            Assert.Contains("already exists", validation.Text, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void Dialog_PlainAAndFRemainAvailableForAliasTextEntry()
    {
        RunOnStaThread(() =>
        {
            using var dialog = new PartsListAliasDialog(
                new AppSettings { PartsPath = Path.GetTempPath() },
                [],
                Path.GetTempPath());
            var nameInput = Assert.IsType<AntdUI.Input>(
                Assert.Single(dialog.Controls.Find("AliasNameInput", true)));
            var nameLabel = Assert.IsType<Label>(GetPrivateField(dialog, "aliasNameLabel"));
            var pathLabel = Assert.IsType<Label>(GetPrivateField(dialog, "aliasPathLabel"));

            Assert.False(nameLabel.UseMnemonic);
            Assert.False(pathLabel.UseMnemonic);
            Assert.DoesNotContain('&', nameLabel.Text);
            Assert.DoesNotContain('&', pathLabel.Text);
            Assert.True(string.IsNullOrEmpty(nameInput.PlaceholderText));

            MethodInfo processDialogChar = typeof(PartsListAliasDialog).GetMethod(
                "ProcessDialogChar",
                BindingFlags.Instance | BindingFlags.NonPublic) ??
                throw new InvalidOperationException("Dialog character routing is unavailable.");
            Assert.False((bool)processDialogChar.Invoke(dialog, ['a'])!);
            Assert.False((bool)processDialogChar.Invoke(dialog, ['f'])!);
        });
    }

    [Fact]
    public void Dialog_AltShortcutsStillFocusTheNameAndFolderInputs()
    {
        RunOnStaThread(() =>
        {
            using var dialog = new PartsListAliasDialog(
                new AppSettings { PartsPath = Path.GetTempPath() },
                [],
                Path.GetTempPath());
            Control nameInput = Assert.Single(dialog.Controls.Find("AliasNameInput", true));
            Control pathInput = Assert.Single(dialog.Controls.Find("AliasPathInput", true));

            dialog.Show();
            Application.DoEvents();

            Assert.True(InvokeProcessCmdKey(dialog, Keys.Alt | Keys.F));
            Assert.True(pathInput.Focused);
            Assert.True(InvokeProcessCmdKey(dialog, Keys.Alt | Keys.A));
            Assert.True(nameInput.Focused);

            dialog.Hide();
        });
    }

    [Theory]
    [InlineData(8, "Compact")]
    [InlineData(18, "Compact")]
    [InlineData(8, "Comfortable")]
    [InlineData(18, "Comfortable")]
    public void Dialog_UsesMeasuredResponsiveMinimums(int fontSize, string density)
    {
        RunOnStaThread(() =>
        {
            var settings = new AppSettings
            {
                ThemeMode = "Light",
                FontSize = fontSize,
                UiDensity = density,
                PartsPath = Path.GetTempPath()
            };
            using var dialog = new PartsListAliasDialog(
                settings,
                [],
                Path.GetTempPath());
            dialog.StartPosition = FormStartPosition.Manual;
            dialog.Location = new Point(-32000, -32000);
            dialog.Show();
            Application.DoEvents();
            dialog.PerformLayout();

            Size expected = PartsListAliasDialog.CalculateMinimumClientSize(
                dialog.Font,
                string.Equals(density, "Compact", StringComparison.OrdinalIgnoreCase),
                dialog.DeviceDpi);
            Assert.True(dialog.ClientSize.Width >= expected.Width);
            Assert.True(dialog.ClientSize.Height >= expected.Height);

            foreach (string buttonName in new[]
                     {
                         "BrowseAliasFolderButton",
                         "AddAliasButton",
                         "CancelAliasButton"
                     })
            {
                Control button = Assert.Single(dialog.Controls.Find(buttonName, true));
                Size caption = TextRenderer.MeasureText(
                    button.Text,
                    button.Font,
                    Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                Assert.True(button.MinimumSize.Width > caption.Width);
                Assert.True(button.MinimumSize.Height > caption.Height);
                Rectangle dialogBounds = dialog.RectangleToClient(
                    button.Parent!.RectangleToScreen(button.Bounds));
                Assert.True(
                    dialog.ClientRectangle.Contains(dialogBounds),
                    $"{buttonName} bounds {dialogBounds} must fit dialog client " +
                    $"{dialog.ClientRectangle} at {fontSize} pt {density} density.");
            }

            Control browseButton = Assert.Single(
                dialog.Controls.Find("BrowseAliasFolderButton", true));
            Control pathLayout = Assert.IsType<TableLayoutPanel>(browseButton.Parent);
            pathLayout.PerformLayout();
            Assert.True(
                browseButton.Left >= pathLayout.ClientRectangle.Left &&
                browseButton.Top >= pathLayout.ClientRectangle.Top &&
                browseButton.Right <= pathLayout.ClientRectangle.Right &&
                browseButton.Bottom <= pathLayout.ClientRectangle.Bottom,
                $"Browse bounds {browseButton.Bounds} must fit path layout " +
                $"{pathLayout.ClientRectangle} at {fontSize} pt {density} density.");
            Assert.Equal(AntdUI.TAutoSize.None,
                Assert.IsType<AntdUI.Button>(browseButton).AutoSizeMode);
            dialog.Hide();
        });
    }

    [Fact]
    public void ResponsiveMinimumsIncreaseWithDpi()
    {
        using var font = new Font("Segoe UI", 12f);

        Size at100Percent = PartsListAliasDialog.CalculateMinimumClientSize(
            font,
            compact: false,
            dpi: 96);
        Size at150Percent = PartsListAliasDialog.CalculateMinimumClientSize(
            font,
            compact: false,
            dpi: 144);
        Size at200Percent = PartsListAliasDialog.CalculateMinimumClientSize(
            font,
            compact: false,
            dpi: 192);

        Assert.True(at150Percent.Width > at100Percent.Width);
        Assert.True(at150Percent.Height > at100Percent.Height);
        Assert.True(at200Percent.Width > at150Percent.Width);
        Assert.True(at200Percent.Height > at150Percent.Height);
    }

    [Fact]
    public void DisposingDialogDisposesItsOwnedTooltip()
    {
        RunOnStaThread(() =>
        {
            var dialog = new PartsListAliasDialog(
                new AppSettings { PartsPath = Path.GetTempPath() },
                [],
                Path.GetTempPath());
            ToolTip toolTip = Assert.IsType<ToolTip>(typeof(PartsListAliasDialog)
                .GetField("toolTip", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(dialog));
            bool toolTipDisposed = false;
            toolTip.Disposed += (_, _) => toolTipDisposed = true;

            dialog.Dispose();

            Assert.True(toolTipDisposed);
        });
    }

    private static void SetInputText(Control input, string text)
    {
        PropertyInfo property = input.GetType().GetProperty(nameof(Control.Text)) ??
            throw new InvalidOperationException("Alias input does not expose Text.");
        property.SetValue(input, text);
    }

    private static void InvokeAccept(PartsListAliasDialog dialog)
    {
        MethodInfo method = typeof(PartsListAliasDialog).GetMethod(
            "AcceptAlias",
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException("Alias accept handler is missing.");
        method.Invoke(dialog, null);
    }

    private static bool InvokeProcessCmdKey(PartsListAliasDialog dialog, Keys shortcut)
    {
        MethodInfo method = typeof(PartsListAliasDialog).GetMethod(
            "ProcessCmdKey",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) ??
            throw new InvalidOperationException("Alias shortcut handler is missing.");
        object?[] arguments =
        [
            Message.Create(dialog.Handle, 0, IntPtr.Zero, IntPtr.Zero),
            shortcut
        ];
        return (bool)method.Invoke(dialog, arguments)!;
    }

    private static object GetPrivateField(PartsListAliasDialog dialog, string fieldName)
    {
        return typeof(PartsListAliasDialog).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(dialog) ??
            throw new InvalidOperationException($"Alias dialog field '{fieldName}' is missing.");
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER Parts List alias dialog test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(
            thread.Join(TimeSpan.FromSeconds(20)),
            "Parts List alias dialog test did not complete within 20 seconds.");
        if (failure is not null)
        {
            throw new AggregateException("Parts List alias dialog test failed.", failure);
        }
    }
}
