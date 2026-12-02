using System;
using System.Windows;

namespace MayBi;

internal sealed partial class CornerStartWindow
{
    internal void DiagnosticCompositionFrame(Rect physicalBounds,double scale)
    {
        if(!diagnostic||!Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics"))throw new InvalidOperationException("Synthetic isolated Start only.");
        workArea=physicalBounds;positionScale=scale;phoneFits=false;lastStartBounds=Rect.Empty;PositionCompanion();
    }
}
