using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace MayBi;

// The whole way of a setting: apply, cancel, save, share, reset, restore. Used by the tests of the features that own the settings.
internal static class SettingPathTests
{
    internal static void Follow(params (string Key,object Value)[] settings)
    {
        foreach(var (key,value) in settings)
        {
            var property=typeof(Settings).GetProperty(key)??throw new Exception("No such setting: "+key);
            string Read(Settings from)=>JsonSerializer.Serialize(property.GetValue(from),property.PropertyType);
            void Same(Settings from,string expected,string step){if(Read(from)!=expected)throw new Exception($"{key}: {step} gives {Read(from)} instead of {expected}.");}
            Settings Fresh(){var settings=new Settings();settings.Normalize();return settings;}
            string first=Read(Fresh());

            var live=Fresh();var draft=new SettingsDraft(live);property.SetValue(draft.Working,value);string chosen=Read(draft.Working);
            if(chosen==first)throw new Exception(key+": the test does not change it.");
            if(!draft.IsDirty)throw new Exception(key+": the change is not offered for applying.");
            Same(live,first,"an unapplied change");
            draft.ResetFrom(live);Same(draft.Working,first,"cancelling");
            property.SetValue(live,value);live.Normalize();Same(live,chosen,"applying");
            var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(live))!;saved.Normalize();Same(saved,chosen,"saving and starting again");
            var other=Fresh();CustomizationProfile.Import(CustomizationProfile.Export(live),other);Same(other,chosen,"a shared setup");
            Same(PreferenceReset.ResetCandidate(live,null),first,"a reset");

            string folder=Path.Combine(Path.GetTempPath(),"MayBi-setting-path-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            try
            {
                string file=Path.Combine(folder,"preference-backup.json");var store=new Store(folder);
                File.WriteAllText(file,JsonSerializer.Serialize(live));Same(PreferenceReset.RestoreCandidate(store,Fresh()),chosen,"restoring");
                var older=JsonNode.Parse(JsonSerializer.Serialize(Fresh()))!.AsObject();older.Remove(key);
                File.WriteAllText(file,older.ToJsonString());Same(PreferenceReset.RestoreCandidate(store,live),chosen,"a backup from an older version");
            }
            finally{Directory.Delete(folder,true);}
        }
    }
}
