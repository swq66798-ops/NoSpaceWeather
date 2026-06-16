using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;

namespace NoSpaceWeather
{
    public class NoSpaceWeatherSettings : ModSettings
    {
        public bool disableSpaceWeather = true;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref disableSpaceWeather, "disableSpaceWeather", true);
        }
    }

    public class NoSpaceWeatherMod : Mod
    {
        public static NoSpaceWeatherSettings settings;

        public NoSpaceWeatherMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<NoSpaceWeatherSettings>();
            var harmony = new Harmony("com.nospaceweather.patch");
            harmony.PatchAll();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listingStandard = new Listing_Standard();
            listingStandard.Begin(inRect);
            listingStandard.CheckboxLabeled("Disable weather in space maps", ref settings.disableSpaceWeather, "If enabled, weather will be forced to clear in space maps.");
            listingStandard.End();
            base.DoSettingsWindowContents(inRect);
        }

        public override string SettingsCategory()
        {
            return "No Space Weather";
        }
    }

    [HarmonyPatch(typeof(WeatherManager), "TransitionTo")]
    public static class WeatherManager_TransitionTo_Patch
    {
        public static bool Prefix(WeatherDef newWeather, WeatherManager __instance)
        {
            if (!NoSpaceWeatherMod.settings.disableSpaceWeather)
                return true;

            Map map = __instance.map;
            if (map == null) return true;

            if (IsSpaceMap(map))
            {
                // If the new weather is not clear/space weather, block it
                if (newWeather != null && newWeather.defName != "Clear" && newWeather.defName != "OuterSpaceWeather" && newWeather.defName != "Orbit")
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsSpaceMap(Map map)
        {
            if (map.Biome == null) return false;
            string biomeName = map.Biome.defName;
            // Check common space biome names from SOS2 and other space mods
            // Avoid matching "Space" too broadly to prevent issues with Anomaly DLC pit maps or similar
            return biomeName == "OuterSpaceBiome" || biomeName == "Space" || biomeName == "Orbit";
        }
    }

    [HarmonyPatch(typeof(WeatherManager), "WeatherManagerTick")]
    public static class WeatherManager_WeatherManagerTick_Patch
    {
        public static void Postfix(WeatherManager __instance)
        {
            if (!NoSpaceWeatherMod.settings.disableSpaceWeather)
                return;

            Map map = __instance.map;
            if (map == null) return;

            // Only check every 250 ticks to save performance (approx once per in-game hour at normal speed)
            if (Find.TickManager.TicksGame % 250 != 0)
                return;

            if (WeatherManager_TransitionTo_Patch.IsSpaceMap(map))
            {
                string targetWeatherName = map.Biome.defName == "Orbit" ? "Orbit" : "OuterSpaceWeather";

                if (__instance.curWeather != null && __instance.curWeather.defName != "Clear" && __instance.curWeather.defName != targetWeatherName)
                {
                    WeatherDef clearWeather = DefDatabase<WeatherDef>.GetNamedSilentFail(targetWeatherName) ?? DefDatabase<WeatherDef>.GetNamedSilentFail("OuterSpaceWeather") ?? WeatherDefOf.Clear;
                    __instance.TransitionTo(clearWeather);
                }
            }
        }
    }
}