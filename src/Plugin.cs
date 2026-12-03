using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace WKConsolePlus
{
    [BepInPlugin("com.wkconsoleplus", "WKConsole++", "0.2.5")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ConfigEntry<KeyCode> ToggleKey;
        internal static ConfigEntry<string> Language, FontName;
        internal static ConfigEntry<bool> Preview3D;
        internal static Plugin Instance;
        internal static BepInEx.Logging.ManualLogSource Log => Instance.Logger;

        void Awake()
        {
            Instance = this;
            ToggleKey = Config.Bind("General", "ToggleKey", KeyCode.F7, "Key that opens the WKConsole++ menu.");
            Language = Config.Bind("General", "Language", "auto", "auto, en or ru.");
            FontName = Config.Bind("General", "Font", "", "Part of a TMP font asset name to use (empty = the game's computer font Ticketing SDF Smooth). Available names are logged when the menu is first opened.");
            Preview3D = Config.Bind("General", "ItemPreview3D", true, "Render 3D previews of items (falls back to the 2D sprite if off or failed).");
        }

        void Update()
        {
            Menu.Tick();
            if (Menu.IsOpen && Menu.ShouldForceClose()) Menu.Close();
            else if (Input.GetKeyDown(ToggleKey.Value)) Menu.Toggle();
        }
    }
}
