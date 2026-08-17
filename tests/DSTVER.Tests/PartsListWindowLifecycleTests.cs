using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DSTVER.Infrastructure.Settings;
using DSTVER.UI.Forms;

namespace DSTVER.Tests;

public sealed class PartsListWindowLifecycleTests
{
    [Fact]
    public void PartsListCommandReusesIndependentWindowRestoresMinimizedAndDisposesWithMainForm() =>
        RunOnStaThread(() =>
    {
        string testRoot = CreateTestRoot();
        var mainForm = new MainForm();
        try
        {
            SetField(mainForm, "appConfigPath", Path.Combine(testRoot, "settings.ini"));
            MethodInfo openPartsList = GetMethod(mainForm, "openPartsListFormButton_Click");

            openPartsList.Invoke(mainForm, [mainForm, EventArgs.Empty]);
            Application.DoEvents();
            PartsListForm firstWindow = Assert.IsType<PartsListForm>(
                GetField(mainForm, "partsListForm"));

            Assert.True(firstWindow.Visible);
            Assert.False(firstWindow.Modal);
            Assert.Null(firstWindow.Owner);

            firstWindow.WindowState = FormWindowState.Minimized;
            Application.DoEvents();
            openPartsList.Invoke(mainForm, [mainForm, EventArgs.Empty]);
            Application.DoEvents();

            Assert.Same(firstWindow, GetField(mainForm, "partsListForm"));
            Assert.Equal(FormWindowState.Maximized, firstWindow.WindowState);
            Assert.True(firstWindow.Visible);

            firstWindow.Close();
            Application.DoEvents();
            Assert.Null(GetField(mainForm, "partsListForm"));

            openPartsList.Invoke(mainForm, [mainForm, EventArgs.Empty]);
            Application.DoEvents();
            PartsListForm replacement = Assert.IsType<PartsListForm>(
                GetField(mainForm, "partsListForm"));
            Assert.NotSame(firstWindow, replacement);

            mainForm.Dispose();
            Assert.True(replacement.IsDisposed);
            Assert.Null(GetField(mainForm, "partsListForm"));
        }
        finally
        {
            if (!mainForm.IsDisposed)
            {
                mainForm.Dispose();
            }

            Directory.Delete(testRoot, recursive: true);
        }
    });

    [Fact]
    public void SettingsDialogDisablesIndependentPartsListUntilDialogCloses() =>
        RunOnStaThread(() =>
    {
        string testRoot = CreateTestRoot();
        using var mainForm = new MainForm();
        try
        {
            SetField(mainForm, "appConfigPath", Path.Combine(testRoot, "settings.ini"));
            GetMethod(mainForm, "openPartsListFormButton_Click")
                .Invoke(mainForm, [mainForm, EventArgs.Empty]);
            Application.DoEvents();
            PartsListForm partsList = Assert.IsType<PartsListForm>(
                GetField(mainForm, "partsListForm"));

            bool? enabledWhileSettingsWasOpen = null;
            using var closeSettingsTimer = new System.Windows.Forms.Timer { Interval = 25 };
            closeSettingsTimer.Tick += (_, _) =>
            {
                SettingsForm? settings = Application.OpenForms
                    .OfType<SettingsForm>()
                    .FirstOrDefault();
                if (settings is null)
                {
                    return;
                }

                enabledWhileSettingsWasOpen = partsList.Enabled;
                settings.DialogResult = DialogResult.Cancel;
                settings.Close();
            };

            closeSettingsTimer.Start();
            GetMethod(mainForm, "openSettingsFormButton_Click")
                .Invoke(mainForm, [mainForm, EventArgs.Empty]);
            closeSettingsTimer.Stop();
            Application.DoEvents();

            Assert.False(enabledWhileSettingsWasOpen);
            Assert.True(partsList.Enabled);
            Assert.False(partsList.IsDisposed);
        }
        finally
        {
            mainForm.Dispose();
            Directory.Delete(testRoot, recursive: true);
        }
    });

    [Fact]
    public void SettingsInteractivityRestorePreservesAnAlreadyDisabledPartsList() =>
        RunOnStaThread(() =>
    {
        string testRoot = CreateTestRoot();
        using var mainForm = new MainForm();
        try
        {
            SetField(mainForm, "appConfigPath", Path.Combine(testRoot, "settings.ini"));
            GetMethod(mainForm, "openPartsListFormButton_Click")
                .Invoke(mainForm, [mainForm, EventArgs.Empty]);
            PartsListForm partsList = Assert.IsType<PartsListForm>(
                GetField(mainForm, "partsListForm"));
            partsList.Enabled = false;

            object state = GetMethod(mainForm, "SuspendPartsListWindowForSettings")
                .Invoke(mainForm, null)!;
            GetMethod(mainForm, "RestorePartsListWindowAfterSettings")
                .Invoke(mainForm, [state]);

            Assert.False(partsList.Enabled);
        }
        finally
        {
            mainForm.Dispose();
            Directory.Delete(testRoot, recursive: true);
        }
    });

    [Fact]
    public void SettingsPriorityAlsoSuspendsAnOpenPartsListOwnedPrompt() =>
        RunOnStaThread(() =>
    {
        string testRoot = CreateTestRoot();
        using var mainForm = new MainForm();
        try
        {
            SetField(mainForm, "appConfigPath", Path.Combine(testRoot, "settings.ini"));
            GetMethod(mainForm, "openPartsListFormButton_Click")
                .Invoke(mainForm, [mainForm, EventArgs.Empty]);
            PartsListForm partsList = Assert.IsType<PartsListForm>(
                GetField(mainForm, "partsListForm"));
            using var aliasPrompt = new PartsListAliasDialog(
                new Infrastructure.Settings.AppSettings { PartsPath = testRoot },
                [],
                testRoot);
            bool? wasOwned = null;
            bool? enabledDuringSettings = null;
            bool? enabledAfterSettings = null;
            using var exerciseTimer = new System.Windows.Forms.Timer { Interval = 25 };
            exerciseTimer.Tick += (_, _) =>
            {
                if (!aliasPrompt.Visible)
                {
                    return;
                }

                exerciseTimer.Stop();
                wasOwned = partsList.OwnedForms.Contains(aliasPrompt);
                object state = GetMethod(mainForm, "SuspendPartsListWindowForSettings")
                    .Invoke(mainForm, null)!;
                enabledDuringSettings = aliasPrompt.Enabled;
                GetMethod(mainForm, "RestorePartsListWindowAfterSettings")
                    .Invoke(mainForm, [state]);
                enabledAfterSettings = aliasPrompt.Enabled;
                aliasPrompt.DialogResult = DialogResult.Cancel;
                aliasPrompt.Close();
            };

            exerciseTimer.Start();
            aliasPrompt.ShowDialog(partsList);
            exerciseTimer.Stop();

            Assert.True(wasOwned);
            Assert.False(enabledDuringSettings);
            Assert.True(enabledAfterSettings);
            Assert.True(partsList.Enabled);
        }
        finally
        {
            mainForm.Dispose();
            Directory.Delete(testRoot, recursive: true);
        }
    });

    [Fact]
    public void SettingsPrioritySuspendsNativeOwnedDialogsOutsideManagedOwnedForms() =>
        RunOnStaThread(() =>
    {
        string testRoot = CreateTestRoot();
        using var mainForm = new MainForm();
        try
        {
            SetField(mainForm, "appConfigPath", Path.Combine(testRoot, "settings.ini"));
            GetMethod(mainForm, "openPartsListFormButton_Click")
                .Invoke(mainForm, [mainForm, EventArgs.Empty]);
            PartsListForm partsList = Assert.IsType<PartsListForm>(
                GetField(mainForm, "partsListForm"));
            using var nativeDialog = new NativeOwnedProbeWindow(partsList.Handle);
            Assert.Empty(partsList.OwnedForms);
            Assert.True(nativeDialog.Enabled);

            object state = GetMethod(mainForm, "SuspendPartsListWindowForSettings")
                .Invoke(mainForm, null)!;

            Assert.False(nativeDialog.Enabled);

            GetMethod(mainForm, "RestorePartsListWindowAfterSettings")
                .Invoke(mainForm, [state]);

            Assert.True(nativeDialog.Enabled);
        }
        finally
        {
            mainForm.Dispose();
            Directory.Delete(testRoot, recursive: true);
        }
    });

    private static string CreateTestRoot()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"dstver-parts-window-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static MethodInfo GetMethod(object instance, string name) =>
        instance.GetType().GetMethod(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
        throw new InvalidOperationException($"Missing {name} method.");

    private static object? GetField(object instance, string name) =>
        instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance);

    private static void SetField(object instance, string name, object? value)
    {
        FieldInfo field = instance.GetType().GetField(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic) ??
            throw new InvalidOperationException($"Missing {name} field.");
        field.SetValue(instance, value);
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            string isolatedIniRoot = Path.Combine(
                Path.GetTempPath(),
                $"dstver-parts-window-ini-{Guid.NewGuid():N}");
            try
            {
                using IDisposable iniScope = SettingsManager.UseIniDirectoryForTests(
                    isolatedIniRoot);
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(isolatedIniRoot))
                    {
                        Directory.Delete(isolatedIniRoot, recursive: true);
                    }
                }
                catch (Exception cleanupException)
                {
                    failure ??= cleanupException;
                }
            }
        })
        {
            IsBackground = true,
            Name = "DSTVER Parts List window lifecycle integration test"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.True(
            thread.Join(TimeSpan.FromSeconds(30)),
            "STA Parts List window lifecycle test did not complete within 30 seconds.");
        if (failure is not null)
        {
            throw new AggregateException(
                "STA Parts List window lifecycle test failed.",
                failure);
        }
    }

    private sealed class NativeOwnedProbeWindow : NativeWindow, IDisposable
    {
        private const int PopupWindowStyle = unchecked((int)0x80000000);

        public NativeOwnedProbeWindow(nint owner)
        {
            CreateHandle(new CreateParams
            {
                Caption = "DSTVER native Parts List dialog probe",
                Parent = owner,
                Style = PopupWindowStyle
            });
        }

        public bool Enabled => IsWindowEnabled(Handle);

        public void Dispose()
        {
            DestroyHandle();
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowEnabled(nint windowHandle);
    }
}
