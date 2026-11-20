using System.Runtime.InteropServices;

namespace DSTVER.UI.Forms
{
    public partial class MainForm : Form
    {
        private PartsListForm? partsListForm;

        private void openPartsListFormButton_Click(object? sender, EventArgs e)
        {
            if (mainFormClosing || IsDisposed)
            {
                return;
            }

            PartsListForm window = GetOrCreatePartsListWindow();
            if (!window.Visible)
            {
                // Intentionally omit an owner. The Parts List is an independent
                // workspace window and must not block or minimize with MainForm.
                window.Show();
            }

            if (window.WindowState == FormWindowState.Minimized)
            {
                window.WindowState = FormWindowState.Maximized;
            }

            window.BringToFront();
            window.Activate();
        }

        private PartsListForm GetOrCreatePartsListWindow()
        {
            if (partsListForm is { IsDisposed: false })
            {
                return partsListForm;
            }

            var window = new PartsListForm(appSettings, appConfigPath);
            window.FilesImported += HandleFilesImport;
            window.ShowImportedRequested += ShowImportedPart;
            window.FormClosed += PartsListForm_FormClosed;
            partsListForm = window;
            return window;
        }

        private void PartsListForm_FormClosed(object? sender, FormClosedEventArgs e)
        {
            if (sender is not PartsListForm closedWindow)
            {
                return;
            }

            closedWindow.FilesImported -= HandleFilesImport;
            closedWindow.ShowImportedRequested -= ShowImportedPart;
            closedWindow.FormClosed -= PartsListForm_FormClosed;
            if (ReferenceEquals(partsListForm, closedWindow))
            {
                partsListForm = null;
            }
        }

        private void ClosePartsListWindow()
        {
            PartsListForm? window = partsListForm;
            partsListForm = null;
            if (window is null)
            {
                return;
            }

            window.FilesImported -= HandleFilesImport;
            window.ShowImportedRequested -= ShowImportedPart;
            window.FormClosed -= PartsListForm_FormClosed;
            if (window.IsDisposed)
            {
                return;
            }

            try
            {
                window.Close();
            }
            finally
            {
                window.Dispose();
            }
        }

        private PartsListInteractivityState SuspendPartsListWindowForSettings()
        {
            PartsListForm? window = partsListForm is { IsDisposed: false }
                ? partsListForm
                : null;
            bool wasEnabled = window?.Enabled ?? false;
            PartsListOwnedWindowInteractivityState[] ownedWindows = window is null
                ? []
                : EnumerateOwnedForms(window)
                .Select(owned => new PartsListOwnedWindowInteractivityState(
                    owned,
                    owned.Enabled))
                .ToArray();
            HashSet<nint> managedHandles = ownedWindows
                .Where(state => state.Window.IsHandleCreated)
                .Select(state => state.Window.Handle)
                .ToHashSet();
            PartsListNativeWindowInteractivityState[] nativeOwnedWindows = window is null ||
                !window.IsHandleCreated
                    ? []
                    : EnumerateNativeOwnedWindows(window.Handle)
                        .Where(handle => !managedHandles.Contains(handle))
                        .Select(handle => new PartsListNativeWindowInteractivityState(
                            handle,
                            IsWindowEnabled(handle)))
                        .ToArray();

            foreach (PartsListNativeWindowInteractivityState nativeState in nativeOwnedWindows)
            {
                EnableWindow(nativeState.Handle, false);
            }
            foreach (PartsListOwnedWindowInteractivityState ownedState in ownedWindows)
            {
                ownedState.Window.Enabled = false;
            }
            if (window is not null)
            {
                window.Enabled = false;
            }

            return new PartsListInteractivityState(
                window,
                wasEnabled,
                ownedWindows,
                nativeOwnedWindows);
        }

        private void RestorePartsListWindowAfterSettings(PartsListInteractivityState state)
        {
            if (state.Window is not { IsDisposed: false } window ||
                !ReferenceEquals(partsListForm, window))
            {
                return;
            }

            foreach (PartsListNativeWindowInteractivityState nativeState in state.NativeOwnedWindows)
            {
                if (IsWindow(nativeState.Handle))
                {
                    EnableWindow(nativeState.Handle, nativeState.WasEnabled);
                }
            }
            foreach (PartsListOwnedWindowInteractivityState ownedState in state.OwnedWindows)
            {
                if (!ownedState.Window.IsDisposed)
                {
                    ownedState.Window.Enabled = ownedState.WasEnabled;
                }
            }
            window.Enabled = state.WasEnabled;
        }

        private async Task ApplySettingsToPartsListWindowAsync()
        {
            if (partsListForm is { IsDisposed: false } window)
            {
                await window.ApplySettingsAsync(appSettings);
            }
        }

        private static IEnumerable<Form> EnumerateOwnedForms(Form owner)
        {
            var pending = new Stack<Form>(owner.OwnedForms.Reverse());
            var visited = new HashSet<Form>();
            while (pending.Count > 0)
            {
                Form candidate = pending.Pop();
                if (candidate.IsDisposed || !visited.Add(candidate))
                {
                    continue;
                }

                yield return candidate;
                foreach (Form nested in candidate.OwnedForms.Reverse())
                {
                    pending.Push(nested);
                }
            }
        }

        private static IReadOnlyList<nint> EnumerateNativeOwnedWindows(nint rootOwner)
        {
            var handles = new List<nint>();
            EnumThreadWindows(
                GetCurrentThreadId(),
                (candidate, _) =>
                {
                    nint owner = GetWindow(candidate, GetWindowOwner);
                    var visited = new HashSet<nint>();
                    while (owner != nint.Zero && visited.Add(owner))
                    {
                        if (owner == rootOwner)
                        {
                            handles.Add(candidate);
                            break;
                        }

                        owner = GetWindow(owner, GetWindowOwner);
                    }

                    return true;
                },
                nint.Zero);
            return handles;
        }

        private readonly record struct PartsListInteractivityState(
            PartsListForm? Window,
            bool WasEnabled,
            IReadOnlyList<PartsListOwnedWindowInteractivityState> OwnedWindows,
            IReadOnlyList<PartsListNativeWindowInteractivityState> NativeOwnedWindows);

        private readonly record struct PartsListOwnedWindowInteractivityState(
            Form Window,
            bool WasEnabled);

        private readonly record struct PartsListNativeWindowInteractivityState(
            nint Handle,
            bool WasEnabled);

        private const uint GetWindowOwner = 4;

        private delegate bool EnumThreadWindowsCallback(nint windowHandle, nint parameter);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumThreadWindows(
            uint threadId,
            EnumThreadWindowsCallback callback,
            nint parameter);

        [DllImport("user32.dll")]
        private static extern nint GetWindow(nint windowHandle, uint command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnableWindow(
            nint windowHandle,
            [MarshalAs(UnmanagedType.Bool)] bool enabled);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(nint windowHandle);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowEnabled(nint windowHandle);
    }
}
