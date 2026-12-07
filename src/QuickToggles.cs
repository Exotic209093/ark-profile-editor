using System.Collections.Generic;

namespace ArkProfileEditor
{
    // A named group of CVars switched together. On = every line enabled with these values; off = lines commented out.
    class QuickToggle
    {
        public string Title;
        public string Description;
        public bool PvpWarning;
        public string Section;
        public List<KeyValuePair<string, string>> Settings = new List<KeyValuePair<string, string>>();

        public QuickToggle Set(string key, string value)
        {
            Settings.Add(new KeyValuePair<string, string>(key, value));
            return this;
        }
    }

    class ToggleSection
    {
        public string Title;
        public string Note;
        public bool Pvp;
    }

    static class QuickToggles
    {
        const string FlatTex = "(MinLODSize=1,MaxLODSize=2,LODBias=0,MinMagFilter=aniso,MipFilter=point)";
        const string LowSkin = "(MinLODSize=1,MaxLODSize=4,LODBias=0,MinMagFilter=aniso,MipFilter=point)";

        public const string Visibility = "Visibility";
        public const string Performance = "Performance";
        public const string Extras = "Extras";

        public static readonly List<ToggleSection> Sections = new List<ToggleSection>
        {
            new ToggleSection
            {
                Title = Visibility, Pvp = true,
                Note = "These change what you can see. Wildcard has treated some as exploits on official PvP servers.",
            },
            new ToggleSection { Title = Performance, Note = "Less work for your graphics card, so more FPS. Fights look the same to everyone." },
            new ToggleSection { Title = Extras, Note = null },
        };

        public static readonly List<QuickToggle> All = Build();

        static List<QuickToggle> Build()
        {
            var list = new List<QuickToggle>();

            // Visibility (PvP-sensitive)
            list.Add(new QuickToggle
            {
                Title = "Remove fog and haze", Section = Visibility, PvpWarning = true,
                Description = "Clears fog in swamps, jungles and on foggy maps like Ragnarok and Valguero, plus the blue haze over distant hills.",
            }.Set("FogDensity", "0.0").Set("ShowFlag.Fog", "0").Set("ShowFlag.AtmosphericFog", "0")
             .Set("ShowFlag.Atmosphere", "0").Set("r.Atmosphere", "0"));

            list.Add(new QuickToggle
            {
                Title = "Fullbright", Section = Visibility, PvpWarning = true,
                Description = "Turns off most lighting, so nights, caves and dark areas look like daytime. Handy when farming caves.",
            }.Set("ShowFlag.Lighting", "0").Set("ShowFlag.DirectLighting", "0").Set("ShowFlag.DirectionalLights", "0")
             .Set("ShowFlag.SkyLighting", "0").Set("ShowFlag.SpotLights", "0").Set("r.ExposureOffset", "0.3"));

            list.Add(new QuickToggle
            {
                Title = "No shadows", Section = Visibility, PvpWarning = true,
                Description = "Removes shadows from dinos, players, trees and bases. One of the biggest FPS gains, and nobody can hide in shade.",
            }.Set("ShowFlag.DynamicShadows", "0").Set("r.ShadowQuality", "0").Set("r.Shadow.CSM.MaxCascades", "1")
             .Set("r.Shadow.MaxResolution", "2").Set("r.Shadow.MinResolution", "2").Set("r.Shadow.DistanceScale", "0.1")
             .Set("r.Shadow.RadiusThreshold", "0.1").Set("r.Shadow.CSM.TransitionScale", "0"));

            list.Add(new QuickToggle
            {
                Title = "No smoke, fire or explosions", Section = Visibility, PvpWarning = true,
                Description = "Removes most smoke, fire, sparks, explosion clouds and smoke grenades. Big FPS gain in raids and boss fights.",
            }.Set("ShowFlag.Particles", "0").Set("FX.MaxCPUParticlesPerEmitter", "1"));

            // Performance
            list.Add(new QuickToggle
            {
                Title = "Flat world textures", Section = Performance,
                Description = "Rocks, cliffs, ground and buildings become smooth flat colours. Metal, crystal and obsidian nodes stand out.",
            }.Set("TEXTUREGROUP_World", FlatTex).Set("TEXTUREGROUP_WorldNormalMap", FlatTex)
             .Set("TEXTUREGROUP_WorldSpecular", FlatTex).Set("TEXTUREGROUP_Terrain_Heightmap", FlatTex)
             .Set("TEXTUREGROUP_Terrain_Weightmap", FlatTex));

            list.Add(new QuickToggle
            {
                Title = "Low-detail dino and player skins", Section = Performance,
                Description = "Dinos, players and armour look blurry. Saves graphics memory in big bases full of tames.",
            }.Set("TEXTUREGROUP_Character", LowSkin).Set("TEXTUREGROUP_CharacterNormalMap", LowSkin)
             .Set("TEXTUREGROUP_CharacterSpecular", LowSkin));

            list.Add(new QuickToggle
            {
                Title = "Simple clouds and storms", Section = Performance,
                Description = "Lowest quality sky and weather. Storms and heavy cloud cost far less FPS.",
            }.Set("r.TrueSkyQuality", "0"));

            list.Add(new QuickToggle
            {
                Title = "No glare, glow or blur", Section = Performance,
                Description = "Removes sun glare, glow around fire, god rays, motion blur, scope blur and film grain. A sharper picture.",
            }.Set("ShowFlag.Bloom", "0").Set("r.BloomQuality", "0").Set("r.DefaultFeature.Bloom", "False")
             .Set("ShowFlag.LensFlares", "0").Set("r.LensFlareQuality", "0").Set("r.DefaultFeature.LensFlare", "False")
             .Set("ShowFlag.LightShafts", "0").Set("r.LightShafts", "0").Set("r.LightShaftQuality", "0")
             .Set("ShowFlag.MotionBlur", "0").Set("r.MotionBlurQuality", "0").Set("r.DefaultFeature.MotionBlur", "False")
             .Set("ShowFlag.DepthOfField", "0").Set("r.DepthOfFieldQuality", "0").Set("ShowFlag.Grain", "0")
             .Set("r.SceneColorFringeQuality", "0").Set("r.SceneColorFringe.Max", "0")
             .Set("ShowFlag.EyeAdaptation", "0").Set("r.DefaultFeature.AutoExposure", "False"));

            list.Add(new QuickToggle
            {
                Title = "No reflections or soft shading", Section = Performance,
                Description = "Removes reflections on water and metal, dark shading in corners, heat haze and light through leaves.",
            }.Set("r.AmbientOcclusionLevels", "0").Set("ShowFlag.AmbientOcclusion", "0")
             .Set("r.DefaultFeature.AmbientOcclusion", "False").Set("ShowFlag.DistanceFieldAO", "0")
             .Set("r.SSR.Quality", "0").Set("r.ReflectionEnvironment", "0").Set("ShowFlag.ReflectionEnvironment", "0")
             .Set("r.RefractionQuality", "0").Set("ShowFlag.Refraction", "0")
             .Set("r.SSS.Scale", "0").Set("ShowFlag.SubsurfaceScattering", "0"));

            list.Add(new QuickToggle
            {
                Title = "No anti-aliasing", Section = Performance,
                Description = "Edges look a bit jagged, but the picture is sharper and distant dinos are easier to make out.",
            }.Set("ShowFlag.AntiAliasing", "0").Set("r.PostProcessAAQuality", "0").Set("r.DefaultFeature.AntiAliasing", "0"));

            list.Add(new QuickToggle
            {
                Title = "No blood splats or footprints", Section = Performance,
                Description = "Removes blood splats, footprints and other marks painted onto the ground and walls.",
            }.Set("ShowFlag.Decals", "0"));

            // Extras
            list.Add(new QuickToggle
            {
                Title = "Long view distance", Section = Extras,
                Description = "Dinos, players and structures draw three times further away. Costs some FPS around big bases.",
            }.Set("r.ViewDistanceScale", "3"));

            list.Add(new QuickToggle
            {
                Title = "Floating damage numbers", Section = Extras,
                Description = "Damage numbers pop up when you hit dinos and players.",
            }.Set("ShowFloatingDamageText", "True"));

            return list;
        }
    }
}
