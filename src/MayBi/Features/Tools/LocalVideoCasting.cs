using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Windows.Devices.Enumeration;
using Windows.Media.Casting;
using Windows.Media.Core;
using Windows.Storage;
using CastPlayer = Windows.Media.Playback.MediaPlayer;

namespace MayBi;

/// <summary>A separate, initially paused source for the Windows casting service.
/// The owner pauses its local player synchronously when activeChanged receives true.</summary>
internal sealed class LocalVideoCasting(Window owner, Action<string> status, Action<bool> activeChanged) : IDisposable
{
    private CastingDevicePicker? picker;
    private CastingConnection? connection;
    private CastPlayer? player;
    private MediaSource? source;
    private bool disposed, opening, selected;
    private int generation;
    internal bool IsActive { get; private set; }

    internal async Task ShowPickerAsync(string path, TimeSpan position)
    {
        owner.Dispatcher.VerifyAccess();
        if (disposed || opening) return;
        opening = true;
        int request = ++generation;
        try
        {
            await ReleaseAsync();
            if (disposed || request != generation) return;
            if (!LocalMiniPlayerWindow.IsLocalFile(path)) throw new FileNotFoundException();
            status("Looking for casting devices…");
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
            if (disposed || request != generation) return;
            source = MediaSource.CreateFromStorageFile(file);
            player = new CastPlayer { AutoPlay = false, Source = source };
            player.PlaybackSession.Position = position < TimeSpan.Zero ? TimeSpan.Zero : position;
            player.MediaFailed += MediaFailed;
            var devices = await DeviceInformation.FindAllAsync(CastingDevice.GetDeviceSelector(CastingPlaybackTypes.Video));
            if (disposed || request != generation) return;
            // Keep the picker available even if discovery has not found a device yet:
            // it continues discovering while the user powers up their receiver.
            status(devices.Count == 0 ? "No casting devices found. Turn on a compatible receiver and check the network." : "Choose a casting device.");
            picker = new CastingDevicePicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, new WindowInteropHelper(owner).EnsureHandle());
            picker.Filter.SupportsVideo = true;
            picker.CastingDeviceSelected += DeviceSelected;
            picker.CastingDevicePickerDismissed += PickerDismissed;
            selected = false;
            picker.Show(new Windows.Foundation.Rect(Math.Max(0, owner.ActualWidth - 60), 40, 32, 32));
        }
        catch (Exception error) when (IsExpected(error))
        {
            if (!disposed) status("Windows could not start casting. Check the device, network, and media format.");
            await ReleaseAsync();
        }
        finally { opening = false; }
    }

    private void DeviceSelected(CastingDevicePicker sender, CastingDeviceSelectedEventArgs args)
    {
        var device = args.SelectedCastingDevice;
        owner.Dispatcher.BeginInvoke(new Action(async () =>
        {
            if (disposed || !ReferenceEquals(picker, sender) || selected || player == null) return;
            selected = true;
            sender.Hide();
            var currentPlayer = player;
            status("Connecting to casting device…");
            CastingConnection? current = null;
            try
            {
                current = device.CreateCastingConnection();
                connection = current;
                current.StateChanged += StateChanged;
                current.ErrorOccurred += ErrorOccurred;
                var result = await current.RequestStartCastingAsync(currentPlayer.GetAsCastingSource());
                if (disposed || !ReferenceEquals(connection, current)) return;
                if (result != CastingConnectionErrorStatus.Succeeded)
                {
                    status("Windows could not start casting. Check the device, network, and media format.");
                    await ReleaseAsync();
                    return;
                }
                // Never Play before the remote route is established. The owner
                // must pause WPF playback before this separate player starts.
                SetActive(true);
                currentPlayer.Play();
                status("Casting to device.");
            }
            catch (Exception error) when (IsExpected(error))
            {
                if (!disposed && (current == null || ReferenceEquals(connection, current)))
                {
                    status("Windows could not start casting. Check the device, network, and media format.");
                    await ReleaseAsync();
                }
            }
        }));
    }

    private void PickerDismissed(CastingDevicePicker sender, object args)
        => Dispatch(() => { if (ReferenceEquals(picker, sender) && !selected) status("Casting selection closed."); });

    private void StateChanged(CastingConnection sender, object args)
        => Dispatch(() =>
        {
            if (!ReferenceEquals(connection, sender)) return;
            if (sender.State == CastingConnectionState.Disconnected)
            {
                player?.Pause();
                SetActive(false);
                status("Casting disconnected.");
            }
        });

    private void ErrorOccurred(CastingConnection sender, CastingConnectionErrorOccurredEventArgs args)
        => Dispatch(() =>
        {
            if (!ReferenceEquals(connection, sender)) return;
            player?.Pause();
            SetActive(false);
            status("Casting failed. Check the receiver and network.");
        });

    private void MediaFailed(CastPlayer sender, Windows.Media.Playback.MediaPlayerFailedEventArgs args)
        => Dispatch(() =>
        {
            if (!ReferenceEquals(player, sender)) return;
            player?.Pause();
            SetActive(false);
            status("The casting device could not play this media format.");
        });

    internal async Task DisconnectAsync()
    {
        owner.Dispatcher.VerifyAccess();
        ++generation;
        await ReleaseAsync();
        if (!disposed) status("Casting disconnected.");
    }

    private async Task ReleaseAsync()
    {
        var oldConnection = connection; connection = null;
        var oldPlayer = player; player = null;
        var oldSource = source; source = null;
        // DisconnectAsync returns remote content to the local player: pause first.
        oldPlayer?.Pause();
        if (oldPlayer != null) oldPlayer.MediaFailed -= MediaFailed;
        SetActive(false);
        ClosePicker();
        try
        {
            if (oldConnection != null)
            {
                oldConnection.StateChanged -= StateChanged;
                oldConnection.ErrorOccurred -= ErrorOccurred;
                try { await oldConnection.DisconnectAsync(); }
                catch (Exception error) when (IsExpected(error)) { }
                finally { oldConnection.Dispose(); }
            }
        }
        finally { oldPlayer?.Dispose(); oldSource?.Dispose(); }
    }

    private void SetActive(bool value)
    {
        if (IsActive == value) return;
        IsActive = value;
        activeChanged(value);
    }

    private void Dispatch(Action action)
    {
        if (!disposed && !owner.Dispatcher.HasShutdownStarted)
            owner.Dispatcher.BeginInvoke(new Action(() => { if (!disposed) action(); }));
    }

    private void ClosePicker()
    {
        if (picker == null) return;
        picker.CastingDeviceSelected -= DeviceSelected;
        picker.CastingDevicePickerDismissed -= PickerDismissed;
        picker.Hide(); picker = null;
    }

    private void ClosePlayer()
    {
        if (player != null)
        {
            player.MediaFailed -= MediaFailed;
            player.Dispose(); player = null;
        }
        source?.Dispose(); source = null;
    }

    public void Dispose()
    {
        owner.Dispatcher.VerifyAccess();
        if (disposed) return;
        disposed = true; ++generation;
        player?.Pause();
        ClosePicker();
        if (connection != null)
        {
            connection.StateChanged -= StateChanged;
            connection.ErrorOccurred -= ErrorOccurred;
            connection.Dispose(); connection = null;
        }
        SetActive(false); ClosePlayer();
    }

    private static bool IsExpected(Exception error) => error is COMException or IOException or UnauthorizedAccessException
        or ArgumentException or InvalidOperationException or NotSupportedException;
}
