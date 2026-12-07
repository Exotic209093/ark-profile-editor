//! The quick toggles: named groups of CVars switched together.

use crate::describe;
use crate::model::{Catalog, Section, Toggle};

const FLAT_TEX: &str = "(MinLODSize=1,MaxLODSize=2,LODBias=0,MinMagFilter=aniso,MipFilter=point)";
const LOW_SKIN: &str = "(MinLODSize=1,MaxLODSize=4,LODBias=0,MinMagFilter=aniso,MipFilter=point)";

const VISIBILITY: &str = "Visibility";
const PERFORMANCE: &str = "Performance";
const EXTRAS: &str = "Extras";

fn toggle(title: &str, section: &str, pvp: bool, description: &str, settings: &[(&str, &str)]) -> Toggle {
    Toggle {
        title: title.to_owned(),
        description: description.to_owned(),
        section: section.to_owned(),
        pvp,
        settings: settings.iter().map(|(k, v)| ((*k).to_owned(), (*v).to_owned())).collect(),
    }
}

fn sections() -> Vec<Section> {
    vec![
        Section {
            title: VISIBILITY.to_owned(),
            note: Some(
                "These change what you can see. Wildcard has treated some as exploits on official PvP servers.".to_owned(),
            ),
            pvp: true,
        },
        Section {
            title: PERFORMANCE.to_owned(),
            note: Some("Less work for your graphics card, so more FPS. Fights look the same to everyone.".to_owned()),
            pvp: false,
        },
        Section { title: EXTRAS.to_owned(), note: None, pvp: false },
    ]
}

pub fn all_toggles() -> Vec<Toggle> {
    vec![
        // Visibility (PvP-sensitive)
        toggle(
            "Remove fog and haze", VISIBILITY, true,
            "Clears fog in swamps, jungles and on foggy maps like Ragnarok and Valguero, plus the blue haze over distant hills.",
            &[
                ("FogDensity", "0.0"), ("ShowFlag.Fog", "0"), ("ShowFlag.AtmosphericFog", "0"),
                ("ShowFlag.Atmosphere", "0"), ("r.Atmosphere", "0"),
            ],
        ),
        toggle(
            "Fullbright", VISIBILITY, true,
            "Turns off most lighting, so nights, caves and dark areas look like daytime. Handy when farming caves.",
            &[
                ("ShowFlag.Lighting", "0"), ("ShowFlag.DirectLighting", "0"), ("ShowFlag.DirectionalLights", "0"),
                ("ShowFlag.SkyLighting", "0"), ("ShowFlag.SpotLights", "0"), ("r.ExposureOffset", "0.3"),
            ],
        ),
        toggle(
            "No shadows", VISIBILITY, true,
            "Removes shadows from dinos, players, trees and bases. One of the biggest FPS gains, and nobody can hide in shade.",
            &[
                ("ShowFlag.DynamicShadows", "0"), ("r.ShadowQuality", "0"), ("r.Shadow.CSM.MaxCascades", "1"),
                ("r.Shadow.MaxResolution", "2"), ("r.Shadow.MinResolution", "2"), ("r.Shadow.DistanceScale", "0.1"),
                ("r.Shadow.RadiusThreshold", "0.1"), ("r.Shadow.CSM.TransitionScale", "0"),
            ],
        ),
        toggle(
            "No smoke, fire or explosions", VISIBILITY, true,
            "Removes most smoke, fire, sparks, explosion clouds and smoke grenades. Big FPS gain in raids and boss fights.",
            &[("ShowFlag.Particles", "0"), ("FX.MaxCPUParticlesPerEmitter", "1")],
        ),
        // Performance
        toggle(
            "Flat world textures", PERFORMANCE, false,
            "Rocks, cliffs, ground and buildings become smooth flat colours. Metal, crystal and obsidian nodes stand out.",
            &[
                ("TEXTUREGROUP_World", FLAT_TEX), ("TEXTUREGROUP_WorldNormalMap", FLAT_TEX),
                ("TEXTUREGROUP_WorldSpecular", FLAT_TEX), ("TEXTUREGROUP_Terrain_Heightmap", FLAT_TEX),
                ("TEXTUREGROUP_Terrain_Weightmap", FLAT_TEX),
            ],
        ),
        toggle(
            "Low-detail dino and player skins", PERFORMANCE, false,
            "Dinos, players and armour look blurry. Saves graphics memory in big bases full of tames.",
            &[
                ("TEXTUREGROUP_Character", LOW_SKIN), ("TEXTUREGROUP_CharacterNormalMap", LOW_SKIN),
                ("TEXTUREGROUP_CharacterSpecular", LOW_SKIN),
            ],
        ),
        toggle(
            "Simple clouds and storms", PERFORMANCE, false,
            "Lowest quality sky and weather. Storms and heavy cloud cost far less FPS.",
            &[("r.TrueSkyQuality", "0")],
        ),
        toggle(
            "No glare, glow or blur", PERFORMANCE, false,
            "Removes sun glare, glow around fire, god rays, motion blur, scope blur and film grain. A sharper picture.",
            &[
                ("ShowFlag.Bloom", "0"), ("r.BloomQuality", "0"), ("r.DefaultFeature.Bloom", "False"),
                ("ShowFlag.LensFlares", "0"), ("r.LensFlareQuality", "0"), ("r.DefaultFeature.LensFlare", "False"),
                ("ShowFlag.LightShafts", "0"), ("r.LightShafts", "0"), ("r.LightShaftQuality", "0"),
                ("ShowFlag.MotionBlur", "0"), ("r.MotionBlurQuality", "0"), ("r.DefaultFeature.MotionBlur", "False"),
                ("ShowFlag.DepthOfField", "0"), ("r.DepthOfFieldQuality", "0"), ("ShowFlag.Grain", "0"),
                ("r.SceneColorFringeQuality", "0"), ("r.SceneColorFringe.Max", "0"),
                ("ShowFlag.EyeAdaptation", "0"), ("r.DefaultFeature.AutoExposure", "False"),
            ],
        ),
        toggle(
            "No reflections or soft shading", PERFORMANCE, false,
            "Removes reflections on water and metal, dark shading in corners, heat haze and light through leaves.",
            &[
                ("r.AmbientOcclusionLevels", "0"), ("ShowFlag.AmbientOcclusion", "0"),
                ("r.DefaultFeature.AmbientOcclusion", "False"), ("ShowFlag.DistanceFieldAO", "0"),
                ("r.SSR.Quality", "0"), ("r.ReflectionEnvironment", "0"), ("ShowFlag.ReflectionEnvironment", "0"),
                ("r.RefractionQuality", "0"), ("ShowFlag.Refraction", "0"),
                ("r.SSS.Scale", "0"), ("ShowFlag.SubsurfaceScattering", "0"),
            ],
        ),
        toggle(
            "No anti-aliasing", PERFORMANCE, false,
            "Edges look a bit jagged, but the picture is sharper and distant dinos are easier to make out.",
            &[("ShowFlag.AntiAliasing", "0"), ("r.PostProcessAAQuality", "0"), ("r.DefaultFeature.AntiAliasing", "0")],
        ),
        toggle(
            "No blood splats or footprints", PERFORMANCE, false,
            "Removes blood splats, footprints and other marks painted onto the ground and walls.",
            &[("ShowFlag.Decals", "0")],
        ),
        // Extras
        toggle(
            "Long view distance", EXTRAS, false,
            "Dinos, players and structures draw three times further away. Costs some FPS around big bases.",
            &[("r.ViewDistanceScale", "3")],
        ),
        toggle(
            "Floating damage numbers", EXTRAS, false,
            "Damage numbers pop up when you hit dinos and players.",
            &[("ShowFloatingDamageText", "True")],
        ),
    ]
}

pub fn catalog() -> Catalog {
    Catalog {
        sections: sections(),
        toggles: all_toggles(),
        categories: describe::CATEGORIES.iter().map(|c| (*c).to_owned()).collect(),
    }
}
