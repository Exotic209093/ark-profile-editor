using System.Collections.Generic;
using System.Drawing;

namespace ArkProfileEditor
{
    // A named group of CVars switched together. On = every line enabled with these values; off = lines commented out.
    class QuickToggle
    {
        public string Title;
        public string Description;
        public bool PvpWarning;
        public Color Accent;
        public List<KeyValuePair<string, string>> Settings = new List<KeyValuePair<string, string>>();

        public QuickToggle Set(string key, string value)
        {
            Settings.Add(new KeyValuePair<string, string>(key, value));
            return this;
        }
    }

    static class QuickToggles
    {
        const string FlatTex = "(MinLODSize=1,MaxLODSize=2,LODBias=0,MinMagFilter=aniso,MipFilter=point)";
        const string LowSkin = "(MinLODSize=1,MaxLODSize=4,LODBias=0,MinMagFilter=aniso,MipFilter=point)";

        static readonly Color Sky = Color.FromArgb(70, 150, 210);
        static readonly Color Sun = Color.FromArgb(230, 170, 40);
        static readonly Color Dark = Color.FromArgb(90, 90, 110);
        static readonly Color Earth = Color.FromArgb(150, 110, 70);
        static readonly Color Fire = Color.FromArgb(215, 90, 50);
        static readonly Color Leaf = Color.FromArgb(80, 160, 90);
        static readonly Color Violet = Color.FromArgb(140, 100, 190);

        public static readonly List<QuickToggle> All = Build();

        static List<QuickToggle> Build()
        {
            var list = new List<QuickToggle>();

            list.Add(new QuickToggle
            {
                Title = "Remove fog and haze",
                Description = "Clears fog in swamps, jungles and on foggy maps like Ragnarok and Valguero, plus the blue haze over distant hills. You can spot dinos and bases much further away.",
                PvpWarning = true, Accent = Sky,
            }.Set("FogDensity", "0.0").Set("ShowFlag.Fog", "0").Set("ShowFlag.AtmosphericFog", "0")
             .Set("ShowFlag.Atmosphere", "0").Set("r.Atmosphere", "0"));

            list.Add(new QuickToggle
            {
                Title = "Simple clouds and storms",
                Description = "Lowest quality sky and weather. Storms and heavy cloud cost far less FPS.",
                Accent = Sky,
            }.Set("r.TrueSkyQuality", "0"));

            list.Add(new QuickToggle
            {
                Title = "Fullbright (no dark nights or caves)",
                Description = "Turns off most lighting so everything looks evenly lit. Nights, caves and dark areas look like daytime, which helps when farming caves.",
                PvpWarning = true, Accent = Sun,
            }.Set("ShowFlag.Lighting", "0").Set("ShowFlag.DirectLighting", "0").Set("ShowFlag.DirectionalLights", "0")
             .Set("ShowFlag.SkyLighting", "0").Set("ShowFlag.SpotLights", "0").Set("r.ExposureOffset", "0.3"));

            list.Add(new QuickToggle
            {
                Title = "No shadows",
                Description = "Removes shadows from dinos, players, trees and bases. One of the biggest FPS gains. Players can't hide in shade.",
                PvpWarning = true, Accent = Dark,
            }.Set("ShowFlag.DynamicShadows", "0").Set("r.ShadowQuality", "0").Set("r.Shadow.CSM.MaxCascades", "1")
             .Set("r.Shadow.MaxResolution", "2").Set("r.Shadow.MinResolution", "2").Set("r.Shadow.DistanceScale", "0.1")
             .Set("r.Shadow.RadiusThreshold", "0.1").Set("r.Shadow.CSM.TransitionScale", "0"));

            list.Add(new QuickToggle
            {
                Title = "Flat world textures (farm look)",
                Description = "Rocks, cliffs, ground and buildings turn into smooth flat colours. Metal, crystal and obsidian nodes stand out, and FPS goes up a lot.",
                Accent = Earth,
            }.Set("TEXTUREGROUP_World", FlatTex).Set("TEXTUREGROUP_WorldNormalMap", FlatTex)
             .Set("TEXTUREGROUP_WorldSpecular", FlatTex).Set("TEXTUREGROUP_Terrain_Heightmap", FlatTex)
             .Set("TEXTUREGROUP_Terrain_Weightmap", FlatTex));

            list.Add(new QuickToggle
            {
                Title = "Low-detail dino and player skins",
                Description = "Dinos, players and armour look blurry. Saves graphics memory, which helps in big bases full of tames.",
                Accent = Earth,
            }.Set("TEXTUREGROUP_Character", LowSkin).Set("TEXTUREGROUP_CharacterNormalMap", LowSkin)
             .Set("TEXTUREGROUP_CharacterSpecular", LowSkin));

            list.Add(new QuickToggle
            {
                Title = "No smoke, fire or explosion effects",
                Description = "Removes most smoke, fire, sparks, explosion clouds and smoke grenades. Big FPS gain in raids and boss fights.",
                PvpWarning = true, Accent = Fire,
            }.Set("ShowFlag.Particles", "0").Set("FX.MaxCPUParticlesPerEmitter", "1"));

            list.Add(new QuickToggle
            {
                Title = "No blood splats or footprints",
                Description = "Removes blood splats, footprints and other marks painted onto the ground and walls.",
                Accent = Fire,
            }.Set("ShowFlag.Decals", "0"));

            list.Add(new QuickToggle
            {
                Title = "No glare, glow or blur",
                Description = "Removes sun glare, glow around fire and lights, god rays through trees, motion blur, scope background blur and film grain. A cleaner, sharper picture.",
                Accent = Violet,
            }.Set("ShowFlag.Bloom", "0").Set("r.BloomQuality", "0").Set("r.DefaultFeature.Bloom", "False")
             .Set("ShowFlag.LensFlares", "0").Set("r.LensFlareQuality", "0").Set("r.DefaultFeature.LensFlare", "False")
             .Set("ShowFlag.LightShafts", "0").Set("r.LightShafts", "0").Set("r.LightShaftQuality", "0")
             .Set("ShowFlag.MotionBlur", "0").Set("r.MotionBlurQuality", "0").Set("r.DefaultFeature.MotionBlur", "False")
             .Set("ShowFlag.DepthOfField", "0").Set("r.DepthOfFieldQuality", "0").Set("ShowFlag.Grain", "0")
             .Set("r.SceneColorFringeQuality", "0").Set("r.SceneColorFringe.Max", "0")
             .Set("ShowFlag.EyeAdaptation", "0").Set("r.DefaultFeature.AutoExposure", "False"));

            list.Add(new QuickToggle
            {
                Title = "No reflections or soft shading",
                Description = "Removes reflections on water and metal, dark shading in corners and under dinos, heat haze and light glowing through leaves. More FPS.",
                Accent = Violet,
            }.Set("r.AmbientOcclusionLevels", "0").Set("ShowFlag.AmbientOcclusion", "0")
             .Set("r.DefaultFeature.AmbientOcclusion", "False").Set("ShowFlag.DistanceFieldAO", "0")
             .Set("r.SSR.Quality", "0").Set("r.ReflectionEnvironment", "0").Set("ShowFlag.ReflectionEnvironment", "0")
             .Set("r.RefractionQuality", "0").Set("ShowFlag.Refraction", "0")
             .Set("r.SSS.Scale", "0").Set("ShowFlag.SubsurfaceScattering", "0"));

            list.Add(new QuickToggle
            {
                Title = "No anti-aliasing",
                Description = "Edges look a bit jagged, but the picture is sharper and FPS is higher. Distant dinos are easier to make out.",
                Accent = Violet,
            }.Set("ShowFlag.AntiAliasing", "0").Set("r.PostProcessAAQuality", "0").Set("r.DefaultFeature.AntiAliasing", "0"));

            list.Add(new QuickToggle
            {
                Title = "Long view distance (3x)",
                Description = "Dinos, players and structures draw three times further away than normal. Costs some FPS on big bases.",
                Accent = Leaf,
            }.Set("r.ViewDistanceScale", "3"));

            list.Add(new QuickToggle
            {
                Title = "Floating damage numbers",
                Description = "Damage numbers pop up when you hit dinos and players.",
                Accent = Leaf,
            }.Set("ShowFloatingDamageText", "True"));

            return list;
        }
    }
}
