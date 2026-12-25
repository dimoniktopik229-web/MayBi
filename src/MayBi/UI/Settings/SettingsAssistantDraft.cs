namespace MayBi;

public sealed partial class SettingsWindow
{
    // May Ai fills only the draft. Applying and discarding stay with the person.
    internal Settings AssistantDraft=>settingsDraft.Working;
    internal void StageForAssistant(Settings candidate,string page)
    {
        settingsDraft.Stage(candidate);Navigate(page);Save();
        status.Text=Localization.Text("May Ai changed the settings draft. Check it and press Apply.");
    }
}
