using UnityEngine;

namespace TactiPulse
{
    public sealed partial class TactiPulseArena3D
    {
        private Material townConcrete;
        private Material townDark;
        private Material townWindow;
        private Material roadMarking;

        /// <summary>
        /// Adds a compact urban training district around the existing combat
        /// footprint. Geometry is deliberately primitive-based so the scene
        /// remains self-contained and WebGL-friendly while external art is
        /// being sourced.
        /// </summary>
        private void BuildUrbanEnvironment()
        {
            townConcrete = MakeLitMaterial("Town Concrete", Hex("343D3D"), 0.08f, 0.22f);
            townDark = MakeLitMaterial("Town Asphalt", Hex("151D20"), 0.02f, 0.12f);
            townWindow = MakeMaterial("Town Window Light", Hex("83BFB0"), 0.55f);
            roadMarking = MakeMaterial("Road Markings", Hex("C7C5A8"), 0.08f);

            // A dark street apron frames the existing arena deck.
            CreateTownPrimitive(PrimitiveType.Cube, "Urban Street Apron",
                new Vector3(0f, -0.17f, 0f), new Vector3(18.5f, 0.16f, 10.5f), townDark);

            // Low-rise facades on the perimeter establish a recognisable town
            // silhouette without obstructing the central combat lanes.
            BuildTownBlock("North Row A", new Vector3(-6.15f, 1.15f, 4.25f), new Vector3(3.1f, 2.3f, 1.45f), 0);
            BuildTownBlock("North Row B", new Vector3(-1.55f, 1.45f, 4.55f), new Vector3(3.4f, 2.9f, 1.2f), 1);
            BuildTownBlock("North Row C", new Vector3(4.35f, 1.2f, 4.3f), new Vector3(3.0f, 2.4f, 1.4f), 2);
            BuildTownBlock("South Row A", new Vector3(-5.75f, 1.05f, -4.25f), new Vector3(3.2f, 2.1f, 1.35f), 1);
            BuildTownBlock("South Row B", new Vector3(0.2f, 1.35f, -4.55f), new Vector3(3.5f, 2.7f, 1.2f), 2);
            BuildTownBlock("South Row C", new Vector3(5.9f, 1.15f, -4.2f), new Vector3(2.8f, 2.3f, 1.4f), 0);

            // Street lane markings, drains and concrete barriers add scale cues.
            for (var x = -7; x <= 7; x += 2)
                CreateTownPrimitive(PrimitiveType.Cube, "Broken Lane Marking",
                    new Vector3(x, -0.075f, 0f), new Vector3(0.72f, 0.018f, 0.055f), roadMarking);

            BuildStreetProp("Abandoned Utility Van", new Vector3(-4.2f, 0.28f, 2.55f),
                new Vector3(1.55f, 0.56f, 0.82f));
            BuildStreetProp("Roadside Barrier", new Vector3(3.95f, 0.28f, -2.7f),
                new Vector3(1.25f, 0.56f, 0.48f));
            BuildStreetProp("Roadside Barrier", new Vector3(-2.9f, 0.28f, -2.65f),
                new Vector3(1.25f, 0.56f, 0.48f));
        }

        private void BuildTownBlock(string label, Vector3 center, Vector3 size, int style)
        {
            var shell = CreateTownPrimitive(PrimitiveType.Cube, label, center, size, townConcrete);
            shell.transform.localScale = size;
            var facadeSign = center.z >= 0f ? -1f : 1f;
            var windowRows = Mathf.Max(1, Mathf.RoundToInt(size.y / 0.85f));
            for (var row = 0; row < windowRows; row++)
            {
                var y = center.y - size.y * 0.5f + 0.52f + row * 0.72f;
                if (y > center.y + size.y * 0.5f - 0.18f) continue;
                var count = style == 1 ? 3 : 2;
                for (var col = 0; col < count; col++)
                {
                    var x = center.x + (col - (count - 1) * 0.5f) * (size.x / (count + 0.4f));
                    CreateTownPrimitive(PrimitiveType.Cube, label + " Window",
                        new Vector3(x, y, center.z + facadeSign * (size.z * 0.5f + 0.012f)),
                        new Vector3(0.34f, 0.28f, 0.025f), townWindow);
                }
            }

            // Roof parapet and a darker ground-floor frontage.
            CreateTownPrimitive(PrimitiveType.Cube, label + " Roof Lip",
                new Vector3(center.x, center.y + size.y * 0.5f + 0.07f, center.z),
                new Vector3(size.x + 0.12f, 0.14f, size.z + 0.12f), townDark);
            CreateTownPrimitive(PrimitiveType.Cube, label + " Shopfront",
                new Vector3(center.x, 0.28f, center.z + facadeSign * (size.z * 0.5f + 0.035f)),
                new Vector3(size.x * 0.68f, 0.52f, 0.05f), townDark);
        }

        private void BuildStreetProp(string label, Vector3 center, Vector3 size)
        {
            CreateTownPrimitive(PrimitiveType.Cube, label + " Body",
                center + Vector3.up * size.y * 0.5f, size, townConcrete);
            CreateTownPrimitive(PrimitiveType.Cube, label + " Window",
                center + new Vector3(0f, size.y * 0.72f, -size.z * 0.5f - 0.015f),
                new Vector3(size.x * 0.55f, size.y * 0.22f, 0.025f), townWindow);
            CreateTownPrimitive(PrimitiveType.Cube, label + " Bumper",
                center + new Vector3(0f, size.y * 0.18f, -size.z * 0.5f - 0.035f),
                new Vector3(size.x * 0.92f, 0.1f, 0.08f), townDark);
        }

        private GameObject CreateTownPrimitive(PrimitiveType type, string label, Vector3 position,
            Vector3 size, Material material)
        {
            var instance = GameObject.CreatePrimitive(type);
            instance.name = label;
            instance.transform.SetParent(transform, false);
            instance.transform.position = position;
            instance.transform.localScale = size;
            var renderer = instance.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            var collider = instance.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            return instance;
        }

        private Transform CreateCharacterModel(Transform owner, string label, string resourcePath,
            Material material, Vector3 targetSize)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null)
            {
                Debug.LogWarning($"TactiPulse character model missing: Resources/{resourcePath}.fbx");
                return null;
            }

            var instance = Instantiate(prefab, owner, false);
            instance.name = label;
            instance.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            instance.transform.localRotation = Quaternion.identity;

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return instance.transform;

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            var factor = targetSize.y / Mathf.Max(0.01f, bounds.size.y);
            instance.transform.localScale = Vector3.one * factor;

            // Keep FBX-authored materials and texture assignments. Only fill
            // missing material slots with the arena fallback material.
            if (material != null)
            {
                foreach (var renderer in renderers)
                {
                    var slots = renderer.sharedMaterials;
                    var changed = false;
                    for (var i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] != null) continue;
                        slots[i] = material;
                        changed = true;
                    }
                    if (changed) renderer.sharedMaterials = slots;
                }
            }

            // Character meshes imported from the CC0 Quaternius base pack are
            // oriented toward +Z. The arena's camera and movement plane use +Z.
            return instance.transform;
        }
    }
}
