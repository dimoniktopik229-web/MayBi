using System;

namespace MayBi;

public sealed partial class App
{
    private VolumeKeyHook? volumeKeys;

    private void ConfigureVolumeKeys()
    {
        bool enabled = !diagnosticMode && Settings.ReplaceSystemVolumeKeys &&
            Settings.ReactiveFeedback && Settings.VolumeFeedback;
        if (!enabled)
        {
            volumeKeys?.Dispose();
            volumeKeys = null;
        }
        else
        {
            volumeKeys ??= new VolumeKeyHook(Dispatcher, _ => CanHandleVolumeKeys(), ApplyVolumeKey);
        }
    }

    private bool CanHandleVolumeKeys() =>
        !quitting && !diagnosticMode && Settings.ReplaceSystemVolumeKeys &&
        Settings.ReactiveFeedback && Settings.VolumeFeedback && Audio.Available &&
        overlay?.ManuallyHidden == false;

    private bool ApplyVolumeKey(VolumeKeyAction action)
    {
        if (!CanHandleVolumeKeys() || !Audio.ApplyVolumeKey(action, Settings.VolumeStep))
            return false;

        // A focus or painting failure must not cause Windows to apply this key
        // again after its audio change has already succeeded.
        try
        {
            overlay?.UpdateAudioFeedback(force:true);
            PublishUpdate(RuntimeChange.Audio);
        }
        catch (Exception error) { Store.Log(error); }
        return true;
    }
}

public sealed partial class AudioService
{
    internal bool ApplyVolumeKey(VolumeKeyAction action, int step)
    {
        if (!Available || meterDevice == null) return false;
        bool applied = false;
        try
        {
            var endpoint = meterDevice.AudioEndpointVolume;
            if (action == VolumeKeyAction.Mute)
            {
                bool muted = !endpoint.Mute;
                endpoint.Mute = muted;
                applied = true;
                Muted = muted;
            }
            else
            {
                float current = endpoint.MasterVolumeLevelScalar;
                double increment = Math.Clamp(step, 1, 10) / 100d * (action == VolumeKeyAction.Up ? 1 : -1);
                float target = (float)Math.Clamp(current + increment, 0, 1);
                if (Math.Abs(current - target) > .0001f)
                {
                    endpoint.MasterVolumeLevelScalar = target;
                    applied = true;
                }
                Volume = target;
                if (endpoint.Mute) endpoint.Mute = false;
                Muted = false;
            }
            LastError = null;
            return true;
        }
        catch (Exception error)
        {
            AudioError(error, action == VolumeKeyAction.Mute ? AudioOperation.ToggleMute : AudioOperation.SetVolume);
            Available = false;
            return applied;
        }
    }
}
