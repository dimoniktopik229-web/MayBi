using System;

namespace MayBi;

internal static class SpectrumPresentation
{
    // A real stream needs a complete FFT window before it can return bands. This
    // is silence/pending data, not a reason to switch to the peak-envelope mode.
    // The same applies when an idle loopback sends no buffers during silence.
    internal static float[]? Resolve(bool ready,bool streamAvailable,float[] bands)
    {
        if(ready)return bands;
        if(!streamAvailable)return null;
        Array.Clear(bands);return bands;
    }
}
