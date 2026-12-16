using System.Linq;
using TactiPulse.Presentation;
using UnityEditor;
using UnityEngine;

namespace TactiPulse.EditorTools
{
    /// <summary>
    /// Configures the imported CC0 art and writes <see cref="TactiPulseArtLibrary"/>:
    /// texture import types, Humanoid avatars for the characters and the Quaternius
    /// Universal Animation Library, looping clips, and URP Lit materials built from
    /// the Poly Haven maps. Idempotent. Menu: TactiPulse > Configure Art.
    /// </summary>
    public static class TactiPulseArtSetup
    {
        private const string Root = "Assets/TactiPulse";
        private const string Surfaces = Root + "/Art/Surfaces";
        private const string MaterialsFolder = Root + "/Art/Materials";
        private const string HdriPath = Root + "/Art/Environment/hangar_interior_1k.hdr";
        private const string AnimationLibraryPath = Root + "/ThirdParty/QuaterniusUAL/UAL1_Standard.fbx";
        private const string LibraryPath = Root + "/Resources/" + TactiPulseArtLibrary.ResourcePath + ".asset";
        private const string PostProfilePath = "Assets/TactiPulse/Art/TactiPulsePost.asset";
        private const string FxFolder = Root + "/Art/Fx";
        private const string SoftDotPath = FxFolder + "/soft_dot.png";

        private static readonly string[] CharacterModels =
        {
            Root + "/Resources/Characters/Superhero_Male_FullBody.fbx",
            Root + "/Resources/Characters/Superhero_Female_FullBody.fbx"
        };

        [MenuItem("TactiPulse/Configure Art")]
        public static void Configure()
        {
            foreach (var name in new[] { "metal_plate", "green_metal_rust", "metal_plate_02", "concrete_floor_worn_001" })
            {
                ConfigureTexture($"{Surfaces}/{name}_albedo.jpg", TextureImporterType.Default, true);
                ConfigureTexture($"{Surfaces}/{name}_normal.jpg", TextureImporterType.NormalMap, false);
                ConfigureTexture($"{Surfaces}/{name}_mask.png", TextureImporterType.Default, false);
            }
            ConfigureHdri();
            foreach (var path in CharacterModels) ConfigureHumanoid(path, false);
            ConfigureHumanoid(AnimationLibraryPath, true);

            var library = AssetDatabase.LoadAssetAtPath<TactiPulseArtLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<TactiPulseArtLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.DeckMetal = SurfaceMaterial("Deck Metal", "metal_plate", new Color(0.8f, 0.86f, 0.84f));
            library.CoverMetal = SurfaceMaterial("Cover Metal", "green_metal_rust", new Color(0.82f, 0.88f, 0.84f));
            library.WallPanel = SurfaceMaterial("Wall Panel", "metal_plate_02", new Color(0.7f, 0.76f, 0.75f));
            library.Concrete = SurfaceMaterial("Facility Concrete", "concrete_floor_worn_001", new Color(0.5f, 0.56f, 0.55f));
            library.Reflection = AssetDatabase.LoadAssetAtPath<Cubemap>(HdriPath);
            library.PostProfile = PostProfileAsset();
            var softDot = SoftDot();
            library.FxGlow = ParticleMaterial("Fx_Glow", softDot, additive: true, Color.white);
            library.FxSmoke = ParticleMaterial("Fx_Smoke", softDot, additive: false, new Color(0.62f, 0.66f, 0.65f, 0.5f));
            library.FxScorch = ParticleMaterial("Fx_Scorch", softDot, additive: false, new Color(0.02f, 0.02f, 0.02f, 0.85f));
            library.Brass = BrassMaterial();

            var clips = AssetDatabase.LoadAllAssetsAtPath(AnimationLibraryPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string name) => clips.FirstOrDefault(c => c.name == name) ??
                                               clips.FirstOrDefault(c => c.name.EndsWith(name));
            library.Idle = Clip("Idle_Loop");
            library.Walk = Clip("Walk_Loop");
            library.Jog = Clip("Jog_Fwd_Loop");
            library.WeaponIdle = Clip("Pistol_Idle_Loop");
            library.WeaponAim = Clip("Pistol_Aim_Neutral");
            library.WeaponShoot = Clip("Pistol_Shoot");
            library.Hit = Clip("Hit_Chest");
            library.Death = Clip("Death01");
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"[TactiPulseArtSetup] Library ready ({clips.Length} clips available, animation complete: {library.HasAnimation}).");
        }

        /// <summary>
        /// The post-processing profile as an asset under Assets/: URP's build-time
        /// stripping keeps only the post effects it finds in profile assets, so this
        /// is what keeps bloom in the players. Values come from TactiPulsePostProfile.
        /// </summary>
        private static UnityEngine.Rendering.VolumeProfile PostProfileAsset()
        {
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(PostProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostProfilePath);
            }
            TactiPulsePostProfile.Populate(profile);
            foreach (var component in profile.components)
            {
                if (AssetDatabase.Contains(component)) continue;
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void ConfigureTexture(string path, TextureImporterType type, bool srgb)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return;
            if (importer.textureType == type && importer.sRGBTexture == srgb && importer.maxTextureSize == 1024) return;
            importer.textureType = type;
            importer.sRGBTexture = srgb;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        private static void ConfigureHdri()
        {
            if (AssetImporter.GetAtPath(HdriPath) is not TextureImporter importer) return;
            if (importer.textureShape == TextureImporterShape.TextureCube) return;
            importer.textureShape = TextureImporterShape.TextureCube;
            importer.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
            importer.maxTextureSize = 512;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;   // Blurred mips for rough metal.
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static void ConfigureHumanoid(string path, bool animations)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return;
            var changed = importer.animationType != ModelImporterAnimationType.Human ||
                          importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel ||
                          importer.importAnimation != animations;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = animations;
            if (animations)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                var defaults = importer.defaultClipAnimations;
                var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : defaults;
                foreach (var clip in clips)
                {
                    var loop = clip.name.EndsWith("_Loop") || clip.name.EndsWith("Aim_Neutral");
                    changed |= clip.loopTime != loop || !clip.lockRootRotation || !clip.lockRootPositionXZ;
                    clip.loopTime = loop;
                    clip.loopPose = loop;
                    // In-place clips: the game moves the character root itself.
                    clip.lockRootRotation = true;
                    clip.keepOriginalOrientation = true;
                    clip.lockRootHeightY = true;
                    clip.keepOriginalPositionY = true;
                    clip.lockRootPositionXZ = true;
                    clip.keepOriginalPositionXZ = true;
                }
                importer.clipAnimations = clips;
            }
            if (changed) importer.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[TactiPulseArtSetup] {path}: humanoid avatar valid={avatar != null && avatar.isValid && avatar.isHuman}");
        }

        /// <summary>A white radial falloff in the alpha channel: the one sprite all soft effects share.</summary>
        private static Texture2D SoftDot()
        {
            if (!AssetDatabase.IsValidFolder(FxFolder)) AssetDatabase.CreateFolder(Root + "/Art", "Fx");
            if (!System.IO.File.Exists(SoftDotPath))
            {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f) / size * 2f - 1f;
                    var dy = (y + 0.5f) / size * 2f - 1f;
                    var falloff = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, falloff * falloff * (3f - 2f * falloff)));
                }
                System.IO.File.WriteAllBytes(SoftDotPath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(SoftDotPath);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(SoftDotPath);
            if (importer.alphaIsTransparency == false || importer.mipmapEnabled == false)
            {
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SoftDotPath);
        }

        /// <summary>URP particle material, configured as the material inspector would for a transparent surface.</summary>
        private static Material ParticleMaterial(string label, Texture2D sprite, bool additive, Color tint)
        {
            var material = MaterialAsset(label, "Universal Render Pipeline/Particles/Unlit");
            material.SetTexture("_BaseMap", sprite);
            material.SetColor("_BaseColor", tint);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.SrcAlpha));
            material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material BrassMaterial()
        {
            var material = MaterialAsset("Spent_Cell_Brass", "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", new Color(0.78f, 0.58f, 0.28f));
            material.SetFloat("_Metallic", 0.95f);
            material.SetFloat("_Smoothness", 0.72f);
            // Mesh particles are GPU-instanced by the particle renderer.
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material MaterialAsset(string label, string shader)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder(Root + "/Art", "Materials");
            var path = $"{MaterialsFolder}/{label}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null && material.shader.name == shader) return material;
            if (material != null) AssetDatabase.DeleteAsset(path);
            material = new Material(Shader.Find(shader)) { name = label };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material SurfaceMaterial(string label, string texture, Color tint)
        {
            var path = $"{MaterialsFolder}/{label.Replace(' ', '_')}.mat";
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder(Root + "/Art", "Materials");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label };
                AssetDatabase.CreateAsset(material, path);
            }
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/{texture}_mask.png");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/{texture}_albedo.jpg"));
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Surfaces}/{texture}_normal.jpg"));
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            // Packed mask: R metalness, G occlusion, A smoothness.
            material.SetTexture("_MetallicGlossMap", mask);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", 0.9f);
            material.SetTexture("_OcclusionMap", mask);
            material.EnableKeyword("_OCCLUSIONMAP");
            material.SetFloat("_OcclusionStrength", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
