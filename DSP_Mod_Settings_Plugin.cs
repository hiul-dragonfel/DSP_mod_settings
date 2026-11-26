using BepInEx;
using BepInEx.Logging;
using DSP_Mod_Settings.Integration;
using DSP_Mod_Settings.Patches;
using HarmonyLib;
using System;

namespace DSP_Mod_Settings
{
    /// <summary>
    /// Entry point. The plugin's only job is to register the Harmony patch that
    /// injects the "Installed Mods" tab into the game's options window; every
    /// piece of UI lives under Integration/.
    /// </summary>
    [BepInPlugin(ManifesteInfos.GUID, ManifesteInfos.PluginName, ManifesteInfos.VersionString)]
    [BepInProcess("DSPGAME.exe")]
    public class DSP_Mod_Settings_Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;

        private Harmony _harmony;

        private void Awake()
        {
            Log = Logger;
            Log.LogInfo("Loaded!");

            try
            {
                _harmony = new Harmony(ManifesteInfos.GUID);
                _harmony.PatchAll(typeof(OptionWindowPatch));
                Log.LogInfo("[ModSettings] OptionWindow patched");
            }
            catch (Exception e)
            {
                Log.LogError("[ModSettings] OptionWindow patch failed: " + e);
            }
        }

        private void OnDestroy()
        {
            if (_harmony == null)
            {
                return;
            }

            try
            {
                _harmony.UnpatchSelf();
            }
            catch (Exception e)
            {
                Log.LogError(e.ToString());
            }
        }

        private void OnApplicationQuit()
        {
            try
            {
                // A picker left open (and, previously, reparented) could hang
                // the shutdown after GameData.Destroy().
                UiFactory.CloseItemPicker();
            }
            catch (Exception e)
            {
                Log.LogError(e.ToString());
            }
        }
    }
}