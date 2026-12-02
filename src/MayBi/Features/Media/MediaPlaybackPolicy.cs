using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// What the dock may do with a session's timeline. Some players (for example Telegram Desktop)
// publish play/pause through Windows but no duration, so a 0:00 / 0:00 slider would be dead.
internal enum MediaTimelineState { None, ReadOnly, Seekable }

internal static class MediaTimelinePolicy
{
    internal static MediaTimelineState State(double duration,bool canSeek)=>double.IsFinite(duration) && duration>0?canSeek?MediaTimelineState.Seekable:MediaTimelineState.ReadOnly:MediaTimelineState.None;

    // TimeSpan's custom h field wraps every 24 hours. Use total hours for
    // long media, and retain the same format for both labels even during hour zero.
    internal static string FormatPosition(double seconds,double duration)
    {
        long whole=double.IsFinite(seconds)?(long)Math.Floor(Math.Clamp(seconds,0,TimeSpan.MaxValue.TotalSeconds)):0;
        return duration>=3600 || whole>=3600?$"{whole/3600}:{whole/60%60:00}:{whole%60:00}":$"{whole/60}:{whole%60:00}";
    }

    // A countdown is only the fallback when the preview is actually showing a
    // countdown. A paused track keeps its published position, even during timer runs.
    internal static double? PeekLiveProgress(bool mediaAvailable,bool playing,double duration,double elapsed,double age,double? countdownProgress)
        =>mediaAvailable?playing && State(duration,false)!=MediaTimelineState.None?Math.Clamp((elapsed+Math.Max(0,age))/duration,0,1):null:countdownProgress;

    // Keyboard focus is not an edit: after a click or keyboard seek the slider
    // remains focused, and should resume following playback after the debounce.
    internal static bool ShouldFollowPosition(bool mouseCaptured,bool seekPending)=>!mouseCaptured && !seekPending;

    // The interpolated position keeps its full precision. Only the WPF range
    // control update is deferred until it moves a visible fraction of a pixel.
    // Compare against the actual presented value, so small steps accumulate.
    internal static bool ShouldPresentProgress(double current,double target,double widthDips,double dpiScale)
    {
        if(!double.IsFinite(target) || current==target)return false;
        if(target<=0 || target>=1 || !double.IsFinite(current))return true;
        double pixels=widthDips*dpiScale;
        if(!double.IsFinite(pixels) || pixels<=0)return true;
        return Math.Abs(target-current)*pixels>=.125;
    }
}

// Players publish timeline snapshots at their own cadence, sometimes only on track or state
// changes. While playing, the position advances from the snapshot's LastUpdatedTime, or from
// when this snapshot was first seen when the player leaves that stamp unset or skewed. A player
// that does not publish its pause position keeps the last interpolated value instead of jumping back.
internal sealed class MediaTimelineClock
{
    private double raw=double.NaN,held=double.NaN,origin;
    private DateTimeOffset stamp,anchor;
    private bool wasPlaying;
    internal void Reset(){raw=held=double.NaN;stamp=anchor=default;wasPlaying=false;}
    internal (double elapsed,double duration) Sample(TimeSpan start,TimeSpan end,TimeSpan position,DateTimeOffset lastUpdated,bool playing,DateTimeOffset now)
    {
        double duration=(end-start).TotalSeconds;
        if(!double.IsFinite(duration) || duration<=0){Reset();return (0,0);}
        double snapshot=(position-start).TotalSeconds;if(!double.IsFinite(snapshot))snapshot=0;
        bool changed=snapshot!=raw || lastUpdated!=stamp;
        if(changed)
        {
            raw=origin=snapshot;stamp=lastUpdated;held=double.NaN;
            double age=(now-lastUpdated).TotalSeconds;
            anchor=age>=0 && age<86400?lastUpdated:now;
        }
        // Resuming an unchanged snapshot must not count the time spent paused.
        if(playing && !wasPlaying && !changed && double.IsFinite(held)){origin=held;anchor=now;}
        double elapsed=raw;
        if(playing)elapsed=held=origin+Math.Max(0,(now-anchor).TotalSeconds);
        else if(double.IsFinite(held))elapsed=held;
        wasPlaying=playing;
        return (Math.Clamp(elapsed,0,duration),duration);
    }
}

// Auto source follows an app when it starts playing. A browser or unidentified session (often a
// hover preview) does not take over while the selected app is still playing.
internal static class MediaFollowPolicy
{
    internal static string[] Started(IReadOnlyCollection<string> before,IEnumerable<string> now)=>now.Where(id=>!before.Contains(id)).Distinct(StringComparer.Ordinal).ToArray();
    internal static string? Follow(bool enabled,bool automatic,string? selected,bool selectedPlaying,IReadOnlyList<string> started,string? current,bool browserPreviews)
    {
        if(!enabled || !automatic || started.Count==0)return null;
        static bool Incidental(string id)=>MediaPreviewPolicy.IsBrowser(id) || MediaPreviewPolicy.OpaqueIdentity(id);
        var candidates=started.Where(id=>id!=selected && (browserPreviews || !Incidental(id)) && (!selectedPlaying || !Incidental(id))).ToArray();
        if(candidates.Length==0)return null;
        return current!=null && candidates.Contains(current)?current:candidates[0];
    }
}
