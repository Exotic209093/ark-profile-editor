//! Plain ARK-player explanations for each CVar. Texts describe what a setting is designed to do;
//! ARK ignores some engine flags, so the in-game effect can be smaller than described.

use std::collections::{HashMap, HashSet};
use std::sync::OnceLock;

pub const DEBUG_CATEGORY: &str = "Debug (no effect)";

pub const CATEGORIES: [&str; 9] = [
    "FPS", "Fog & Sky", "Lighting", "Shadows", "Textures", "View & Foliage", "Effects", "Other", DEBUG_CATEGORY,
];

const DEBUG_FLAGS: &[&str] = &[
    "ShowFlag.AudioRadius", "ShowFlag.BSP", "ShowFlag.BSPSplit", "ShowFlag.BSPTriangles", "ShowFlag.BillboardSprites",
    "ShowFlag.Brushes", "ShowFlag.BuilderBrush", "ShowFlag.CameraAspectRatioBars", "ShowFlag.CameraFrustums",
    "ShowFlag.CameraImperfections", "ShowFlag.CameraInterpolation", "ShowFlag.CameraSafeFrames",
    "ShowFlag.CompositeEditorPrimitives", "ShowFlag.Constraints", "ShowFlag.Cover", "ShowFlag.Editor", "ShowFlag.Pivot",
    "ShowFlag.Game", "ShowFlag.LOD", "ShowFlag.PreviewShadowsIndicator", "ShowFlag.LargeVertices",
    "ShowFlag.LevelColoration", "ShowFlag.Bounds", "ShowFlag.LightComplexity", "ShowFlag.LightInfluences",
    "ShowFlag.LightMapDensity", "ShowFlag.LightRadius", "ShowFlag.LpvLightingOnly", "ShowFlag.MeshEdges",
    "ShowFlag.OnScreenDebug", "ShowFlag.OverrideDiffuseAndSpecular", "ShowFlag.Paper2DSprites", "ShowFlag.VisualizeLPV",
    "ShowFlag.g", "ShowFlag.ReflectionOverride", "ShowFlag.SelectionOutline", "ShowFlag.ShaderComplexity",
    "ShowFlag.ShadowFrustums", "ShowFlag.ShadowsFromEditorHiddenActors", "ShowFlag.Snap",
    "ShowFlag.StationaryLightOverlap", "ShowFlag.StereoRendering", "ShowFlag.GameplayDebug",
    "ShowFlag.DistanceCulledPrimitives", "r.CompileShadersForDevelopment",
];

/// Settings that change what you can see in PvP; Wildcard has treated some of these as exploits on officials.
const PVP_SENSITIVE: &[&str] = &[
    "FogDensity", "ShowFlag.Fog", "ShowFlag.AtmosphericFog", "ShowFlag.Atmosphere", "r.Atmosphere",
    "ShowFlag.Lighting", "ShowFlag.DirectLighting", "ShowFlag.DirectionalLights", "ShowFlag.SkyLighting",
    "r.ExposureOffset", "ShowFlag.Particles", "FX.MaxCPUParticlesPerEmitter", "NearClipPlane",
    "foliage.UseOcclusionType", "ShowFlag.Landscape", "ShowFlag.StaticMeshes", "ShowFlag.DynamicShadows",
    "r.ShadowQuality", "ShowFlag.Materials",
];

const KNOWN: &[(&str, &str)] = &[
    // FPS
    ("FrameRateCap", "Highest FPS ARK will run at. Set it to your monitor's refresh rate."),
    ("FrameRateMinimum", "Lowest FPS the engine aims for. Usually the same as the cap."),
    ("MaxSmoothedFrameRate", "FPS ceiling while frame smoothing is on. Keep it the same as your cap or it limits you."),
    ("MinSmoothedFrameRate", "FPS floor for frame smoothing. Leave it low."),
    ("MinDesiredFrameRate", "If FPS drops below this, the engine lowers detail to keep up."),
    ("SmoothedFrameRateRange", "The FPS range frame smoothing keeps you in. The top number must be above your FPS cap."),
    ("bSmoothFrameRate", "Frame smoothing. Evens out FPS spikes but can hold FPS down."),
    ("t.maxfps", "Hard engine FPS limit. 0 = no limit, so the FPS cap above is used."),
    ("r.oneframethreadlag", "Lets the graphics card work one frame behind. More FPS, a tiny bit more input delay."),
    // Fog & sky
    ("FogDensity", "How thick the fog is. 0 = no fog in swamps, jungles and on foggy maps like Ragnarok and Valguero."),
    ("ShowFlag.Fog", "Draws fog. 0 = fog off, 1 = fog on."),
    ("ShowFlag.AtmosphericFog", "The blue haze over distant mountains and the sea. 0 = clear view to the horizon."),
    ("ShowFlag.Atmosphere", "Sky haze and colour scattering. 0 = clearer, flatter sky."),
    ("r.Atmosphere", "Sky haze and colour scattering. 0 = clearer, flatter sky."),
    ("r.TrueSkyQuality", "Quality of ARK's clouds and storms. 0 = cheapest; helps FPS a lot in storms."),
    ("ShowFlag.SkyLighting", "Light coming from the sky. 0 = less blue tint in shade, flatter look."),
    // Lighting
    ("ShowFlag.Lighting", "All lighting. 0 = 'fullbright': nights, caves and dark zones look evenly lit."),
    ("ShowFlag.DirectLighting", "Sun, moon and torch light. 0 = no bright spots or dark patches."),
    ("ShowFlag.DirectionalLights", "Sun and moon light. 0 = off."),
    ("ShowFlag.SpotLights", "Spot lights such as flashlights, headlamps and lamp posts. 0 = off."),
    ("ShowFlag.LightFunctions", "Flickering light from torches, campfires and lamps. 1 = on."),
    ("r.LightFunctionQuality", "Quality of flickering torch and fire light. 0 = lowest."),
    ("r.ExposureOffset", "Overall brightness. Higher = brighter nights and caves. 0.3 is a bit brighter than normal."),
    ("ShowFlag.EyeAdaptation", "Auto-brightness when you walk out of a cave into daylight. 0 = no blinding or darkening."),
    ("r.DefaultFeature.AutoExposure", "Auto-brightness. False = brightness stays fixed."),
    ("ShowFlag.DeferredLighting", "Main lighting pass. 0 = flatter lighting."),
    ("ShowFlag.AmbientOcclusion", "Soft dark shading in corners, under dinos and inside bases. 0 = off."),
    ("r.AmbientOcclusionLevels", "Soft dark shading in corners and under dinos. 0 = off, more FPS."),
    ("r.DefaultFeature.AmbientOcclusion", "Soft corner shading. False = off."),
    ("r.SSAOSmartBlur", "Smoothing for corner shading. 0 = off."),
    ("r.AOTrimOldRecordsFraction", "Corner-shading cache setting. Leave it as it is."),
    ("ShowFlag.DistanceFieldAO", "Large soft shadows under trees and cliffs. 0 = off."),
    ("ShowFlag.ReflectionEnvironment", "Reflections on water, metal and glass. 0 = off."),
    ("r.ReflectionEnvironment", "Reflections on water, metal and glass. 0 = off."),
    ("r.SSR.Quality", "Sharp reflections on water and shiny floors. 0 = off, more FPS."),
    ("r.TonemapperQuality", "Colour processing quality. 0 = cheapest."),
    ("ShowFlag.Bloom", "Glow around the sun, fire and lights. 0 = off."),
    ("r.BloomQuality", "Glow around the sun, fire and lights. 0 = off."),
    ("r.DefaultFeature.Bloom", "Glow around bright lights. False = off."),
    ("ShowFlag.LightShafts", "God rays through trees and clouds. 0 = off."),
    ("r.LightShafts", "God rays through trees and clouds. 0 = off."),
    ("r.LightShaftQuality", "God ray quality. 0 = off."),
    // Shadows
    ("ShowFlag.DynamicShadows", "Shadows from dinos, players, trees and bases. 0 = none (big FPS gain), 1 = on."),
    ("r.ShadowQuality", "Shadow quality. 0 = lowest, blockiest shadows."),
    ("r.Shadow.MaxResolution", "Biggest shadow detail allowed. Lower = blockier shadows, more FPS."),
    ("r.Shadow.MinResolution", "Smallest shadow detail. Lower = blockier shadows, more FPS."),
    ("r.Shadow.DistanceScale", "How far away shadows are drawn. 0.1 = only shadows right next to you."),
    ("r.Shadow.CSM.MaxCascades", "Shadow layers into the distance. 1 = only close shadows."),
    ("r.Shadow.CSM.TransitionScale", "Fade between near and far shadows. 0 = sharp cut-off."),
    ("r.Shadow.RadiusThreshold", "Skips shadows from small objects. Higher = fewer small shadows."),
    // Textures
    ("r.MaxAnisotropy", "Sharpness of the ground and floors at a distance. 0 = blurry, more FPS."),
    ("ShowFlag.Materials", "Surface materials. 0 = flat colours instead of detailed surfaces."),
    ("ShowFlag.Diffuse", "Base colours of surfaces. 0 = washed-out look."),
    ("ShowFlag.Specular", "Shine on metal, water and wet rock. 0 = matte, no shine."),
    // View & foliage
    ("foliage.UseOcclusionType", "How hidden grass, bushes and trees get skipped. Mainly an FPS setting for jungles and redwoods."),
    ("r.ViewDistanceScale", "How far away dinos, players and structures render. 3 = three times the normal distance."),
    ("NearClipPlane", "How close to your camera things stop being drawn. Higher can let the camera see through nearby rocks and walls."),
    ("r.DetailMode", "Small clutter such as pebbles and debris. 0 = fewest."),
    ("ShowFlag.Landscape", "Draws the ground. ARK usually ignores this; if the ground vanishes, untick this line."),
    ("ShowFlag.StaticMeshes", "Draws rocks, trees and structures. ARK usually ignores this; if things vanish, untick this line."),
    ("ShowFlag.SkeletalMeshes", "Draws dinos and players. ARK usually ignores this; if they vanish, untick this line."),
    ("ShowFlag.Tessellation", "Extra 3D bumps on ground and rocks. 0 = off."),
    // Effects
    ("ShowFlag.Particles", "Smoke, fire, sparks, explosions and smoke grenades. 0 = mostly gone, big FPS gain in raids."),
    ("FX.MaxCPUParticlesPerEmitter", "Max particles per effect. 1 = almost no smoke or sparks."),
    ("ShowFlag.Decals", "Blood splats, footprints and painted decals. 0 = off."),
    ("ShowFlag.LensFlares", "Sun lens flares. 0 = off."),
    ("r.LensFlareQuality", "Sun lens flares. 0 = off."),
    ("r.DefaultFeature.LensFlare", "Sun lens flares. False = off."),
    ("ShowFlag.MotionBlur", "Blur when you turn quickly. 0 = off."),
    ("r.MotionBlurQuality", "Blur when you turn quickly. 0 = off."),
    ("r.DefaultFeature.MotionBlur", "Blur when you turn quickly. False = off."),
    ("ShowFlag.DepthOfField", "Blurry background when scoped in or looking at close things. 0 = off."),
    ("r.DepthOfFieldQuality", "Blurry background when scoped in. 0 = off."),
    ("ShowFlag.Grain", "Film grain noise. 0 = off."),
    ("r.SceneColorFringeQuality", "Coloured edges at the screen corners. 0 = off."),
    ("r.SceneColorFringe.Max", "Strength of coloured screen edges. 0 = none."),
    ("ShowFlag.AntiAliasing", "Smooths jagged edges. 0 = sharper but jaggy, more FPS."),
    ("r.PostProcessAAQuality", "Edge smoothing quality. 0 = off, sharper and faster."),
    ("r.DefaultFeature.AntiAliasing", "Edge smoothing. 0 = off."),
    ("ShowFlag.Refraction", "Heat haze and water or glass distortion. 0 = off."),
    ("r.RefractionQuality", "Heat haze and water or glass distortion. 0 = off."),
    ("ShowFlag.SubsurfaceScattering", "Light glowing through skin and leaves. 0 = off."),
    ("r.SSS.Scale", "Light glowing through skin and leaves. 0 = off."),
    ("ShowFloatingDamageText", "Damage numbers pop up when you hit dinos and players."),
    // Other
    ("r.CustomDepth", "Used for highlight outlines on items and tames. 0 = off; may remove some outlines."),
    ("r.HZBOcclusion", "Engine trick for skipping hidden objects. Leave it as it is."),
    ("r.EarlyZPass", "Engine depth pre-pass. Leave it as it is."),
    ("r.TriangleOrderOptimization", "Engine mesh optimisation. Leave it as it is."),
    ("r.ClearWithExcludeRects", "Engine screen-clear setting. Leave it as it is."),
    ("r.UpsampleQuality", "Upscaling quality when resolution scale is under 100. 0 = cheapest."),
    ("MaxES2PixelShaderAdditiveComplexityCount", "Engine shader limit. Leave it as it is."),
    ("MaxPixelShaderAdditiveComplexityCount", "Engine shader limit. Leave it as it is."),
    ("bDisablePhysXHardwareSupport", "Runs physics on the CPU instead of the graphics card."),
    ("bFirstRun", "Internal first-launch flag. Leave it as it is."),
];

const TEXTURE_GROUPS: &[(&str, &str)] = &[
    ("World", "rocks, cliffs, ground and buildings"),
    ("WorldNormalMap", "bumps and depth on rocks, ground and buildings"),
    ("WorldSpecular", "shine on rocks, ground and buildings"),
    ("Terrain_Heightmap", "ground shape detail"),
    ("Terrain_Weightmap", "ground paint (grass, sand, snow blending)"),
    ("Character", "dino, player and armour skins"),
    ("CharacterNormalMap", "bumps and detail on dinos and players"),
    ("CharacterSpecular", "shine on dinos, players and armour"),
    ("Weapon", "weapons and tools"),
    ("WeaponNormalMap", "bumps and detail on weapons"),
    ("WeaponSpecular", "shine on weapons"),
    ("Vehicle", "rafts and platforms"),
    ("VehicleNormalMap", "bumps on rafts and platforms"),
    ("VehicleSpecular", "shine on rafts and platforms"),
    ("Effects", "smoke, fire and spell effects"),
    ("EffectsNotFiltered", "sharp-edged effects"),
    ("UI", "menus, HUD and icons - keep this high so text stays readable"),
    ("Skybox", "the sky, sun and stars"),
    ("Lightmap", "baked-in lighting on the map"),
    ("Shadowmap", "baked-in shadows on the map"),
    ("Cinematic", "cutscenes"),
    ("MobileFlattened", "an engine-only group"),
    ("RenderTarget", "screens and mirrors"),
];

fn lookup(table: &'static [(&'static str, &'static str)]) -> HashMap<String, &'static str> {
    table.iter().map(|(k, v)| (k.to_lowercase(), *v)).collect()
}

fn known() -> &'static HashMap<String, &'static str> {
    static M: OnceLock<HashMap<String, &'static str>> = OnceLock::new();
    M.get_or_init(|| lookup(KNOWN))
}

fn texture_groups() -> &'static HashMap<String, &'static str> {
    static M: OnceLock<HashMap<String, &'static str>> = OnceLock::new();
    M.get_or_init(|| lookup(TEXTURE_GROUPS))
}

fn name_set(names: &'static [&'static str]) -> HashSet<String> {
    names.iter().map(|s| s.to_lowercase()).collect()
}

fn debug_flags() -> &'static HashSet<String> {
    static S: OnceLock<HashSet<String>> = OnceLock::new();
    S.get_or_init(|| name_set(DEBUG_FLAGS))
}

fn pvp_set() -> &'static HashSet<String> {
    static S: OnceLock<HashSet<String>> = OnceLock::new();
    S.get_or_init(|| name_set(PVP_SENSITIVE))
}

pub fn category(key: &str) -> &'static str {
    let k = key.to_lowercase();
    let has = |part: &str| k.contains(&part.to_lowercase());
    let any = |parts: &[&str]| parts.iter().any(|p| has(p));
    if debug_flags().contains(&k) {
        DEBUG_CATEGORY
    } else if any(&["FrameRate", "maxfps", "oneframethreadlag"]) {
        "FPS"
    } else if has("Shadow") && !has("TEXTUREGROUP_") {
        "Shadows"
    } else if any(&["Fog", "Atmosphere", "TrueSky", "SkyLighting"]) {
        "Fog & Sky"
    } else if any(&["TEXTUREGROUP_", "Anisotropy", "ShowFlag.Materials", "Diffuse", "Specular"]) {
        "Textures"
    } else if any(&[
        "Light", "Bloom", "Exposure", "AmbientOcclusion", "AOTrim", "SSAO", "DistanceFieldAO", "Tonemapper",
        "EyeAdaptation", "Reflection", "SSR",
    ]) {
        "Lighting"
    } else if any(&[
        "foliage", "ViewDistance", "Landscape", "StaticMeshes", "SkeletalMeshes", "NearClipPlane", "DetailMode",
        "Tessellation",
    ]) {
        "View & Foliage"
    } else if any(&[
        "Particle", "FX.", "MotionBlur", "DepthOfField", "LensFlare", "Grain", "SceneColorFringe", "Decals",
        "Refraction", "AntiAliasing", "PostProcessAA", "SSS", "Subsurface", "DamageText",
    ]) {
        "Effects"
    } else {
        "Other"
    }
}

fn starts_with_ci(s: &str, prefix: &str) -> bool {
    s.get(..prefix.len()).is_some_and(|p| p.eq_ignore_ascii_case(prefix))
}

pub fn text(key: &str) -> String {
    let k = key.trim();
    let lower = k.to_lowercase();
    if let Some(t) = known().get(&lower) {
        return (*t).to_owned();
    }
    if debug_flags().contains(&lower) {
        return "Editor/debug view only. You won't notice any change in game.".to_owned();
    }
    if starts_with_ci(k, "TEXTUREGROUP_") {
        let group = &k[13..];
        let what = match texture_groups().get(&group.to_lowercase()) {
            Some(w) => (*w).to_owned(),
            None => split_words(&group.replace('_', " ")).to_lowercase(),
        };
        return format!("Texture detail for {what}. Smaller MaxLODSize = blurrier or flat colours, more FPS.");
    }
    if starts_with_ci(k, "ShowFlag.") {
        return format!("Engine draw switch for {}. 0 = off, 1 = on.", split_words(&k[9..]).to_lowercase());
    }
    if starts_with_ci(k, "r.") {
        return format!("Graphics engine setting ({}).", split_words(&k[2..]));
    }
    String::new()
}

pub fn is_pvp_sensitive(key: &str) -> bool {
    pvp_set().contains(&key.trim().to_lowercase())
}

/// Inserts a space between a lower-case ASCII letter and a following upper-case ASCII letter.
fn split_words(s: &str) -> String {
    let mut out = String::with_capacity(s.len() + 4);
    let mut prev_lower = false;
    for c in s.chars() {
        if prev_lower && c.is_ascii_uppercase() {
            out.push(' ');
        }
        prev_lower = c.is_ascii_lowercase();
        out.push(c);
    }
    out
}
