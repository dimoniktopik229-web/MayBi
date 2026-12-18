namespace MayBi;

public sealed partial class Settings
{
    public bool PrivacyDotEnabled {get;set;}=true;
    public bool PrivacyDotMicrophone {get;set;}=true;

    internal void NormalizePrivacyDot()
    {
        // Independent booleans have no invalid values or dependencies to coerce.
    }
}
