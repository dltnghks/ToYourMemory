using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class VfxSetup
{
    private const string SmokeSourcePath = "Assets/msVFX_Free Smoke Effects Pack/Prefabs/msVFX_Stylized Smoke 2.prefab";
    private const string FlashSourcePath = "Assets/Lana Studio/Hyper Casual FX/Prefabs/Flash/Flash_ellow.prefab";
    private const string GlowSourcePath = "Assets/Lana Studio/Hyper Casual FX/Prefabs/Shine/Shine_ellow.prefab";
    private const string ObjectDustPath = "Assets/07.VFX/Movement/ObjectMovementDust.prefab";
    private const string LoloDustPath = "Assets/07.VFX/Movement/LoloMovementDust.prefab";
    private const string BurstPath = "Assets/07.VFX/Popup/ItemAcquiredBurst.prefab";
    private const string GlowPath = "Assets/07.VFX/Popup/ItemIconGlow.prefab";
    private const string MapPath = "Assets/04.Prefabs/Chapter01/CH01_Map.prefab";
    private const string PlayerPath = "Assets/04.Prefabs/Common/PlayerLolo.prefab";
    private const string PopupPath = "Assets/04.Prefabs/UI/Popup/ItemAcquiredPopup.prefab";

    [MenuItem("ToYourMemory/Setup/VFX/Apply Movement and Pickup Effects", false, 660)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Apply VFX setup in Edit Mode.");
        }

        Material smokeMaterial = CreateMaterial("Assets/07.VFX/Materials/MovementDust.mat",
            "ToYourMemory/VFX/MovementDust");
        smokeMaterial.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/msVFX_Free Smoke Effects Pack/Textures/msVFX_Stylized Smoke 1_Texture.png"));
        smokeMaterial.SetColor("_BaseColor", new Color(0.82f, 0.79f, 0.72f, 0.5f));
        EditorUtility.SetDirty(smokeMaterial);

        CreateDustPrefab(ObjectDustPath, smokeMaterial, 0.24f, 14f, 0.28f);
        CreateDustPrefab(LoloDustPath, smokeMaterial, 0.16f, 9f, 0.06f);
        WireMap();
        WirePlayer();
        ApplyPickupEffects();
        AssetDatabase.SaveAssets();
        Debug.Log("Movement dust wired to five movable objects and Lolo; pickup popup effects wired.");
    }

    [MenuItem("ToYourMemory/Setup/VFX/Apply Pickup Camera Effects", false, 661)]
    public static void ApplyPickupEffects()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Apply VFX setup in Edit Mode.");
        }

        Material compositeMaterial = CreateMaterial("Assets/06.UI/Materials/VFX/UIParticleCameraComposite.mat",
            "ToYourMemory/UI/ParticleCameraComposite");
        CreatePopupEffectPrefab(FlashSourcePath, BurstPath);
        CreatePopupEffectPrefab(GlowSourcePath, GlowPath);
        WirePopup(compositeMaterial);
        AssetDatabase.SaveAssetIfDirty(compositeMaterial);
    }

    private static Material CreateMaterial(string path, string shaderName)
    {
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            throw new InvalidOperationException("VFX shader is missing: " + shaderName);
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        return material;
    }

    private static void CreateDustPrefab(string path, Material material, float size, float rate, float radius)
    {
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        GameObject contents = PrefabUtility.LoadPrefabContents(SmokeSourcePath);
        try
        {
            contents.name = Path.GetFileNameWithoutExtension(path);
            ParticleSystem system = contents.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.25f);
            main.startSpeed = 0.06f;
            main.startColor = Color.white;
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.stopAction = ParticleSystemStopAction.None;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            emission.rateOverDistance = 0f;
            emission.SetBursts(Array.Empty<ParticleSystem.Burst>());
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.08f, 0.13f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = false;
            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV
            });
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void CreatePopupEffectPrefab(string sourcePath, string path)
    {
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        GameObject contents = PrefabUtility.LoadPrefabContents(sourcePath);
        try
        {
            contents.name = Path.GetFileNameWithoutExtension(path);
            foreach (ParticleSystem system in contents.GetComponentsInChildren<ParticleSystem>(true))
            {
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = system.main;
                main.playOnAwake = false;
                main.useUnscaledTime = true;
                main.stopAction = ParticleSystemStopAction.None;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void WireMap()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(MapPath);
        try
        {
            foreach (MovableObject movable in contents.GetComponentsInChildren<MovableObject>(true))
            {
                float height = 0.016f;
                if (movable.name == "Box01" || movable.name == "Box02")
                {
                    height = -0.15883f;
                }
                else if (movable.name == "Box03")
                {
                    height = -0.11648f;
                }
                else if (movable.name == "Ladder")
                {
                    height = -0.27f;
                }

                float radius = movable.name == "Box03" ? 0.16f : movable.name == "RoundStool" ? 0.24f : 0.28f;
                WireDust(movable.gameObject, ObjectDustPath, new Vector3(0f, height, 0f), radius);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, MapPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void WirePlayer()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            Transform character = contents.transform.Find("Character");
            if (character == null)
            {
                throw new InvalidOperationException("PlayerLolo/Character is missing.");
            }

            WireDust(character.gameObject, LoloDustPath, new Vector3(0f, 0.04f, 0f));
            PrefabUtility.SaveAsPrefabAsset(contents, PlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void WireDust(GameObject target, string prefabPath, Vector3 position, float emissionRadius = -1f)
    {
        Transform anchor = target.transform.Find("MovementDustAnchor");
        if (anchor == null)
        {
            anchor = new GameObject("MovementDustAnchor").transform;
            anchor.SetParent(target.transform, false);
        }

        anchor.localPosition = position;
        ParticleSystem system = anchor.GetComponentInChildren<ParticleSystem>(true);
        if (system == null)
        {
            GameObject effect = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), anchor);
            effect.transform.localPosition = Vector3.zero;
            effect.transform.localRotation = Quaternion.identity;
            effect.transform.localScale = Vector3.one;
            system = effect.GetComponent<ParticleSystem>();
        }

        if (emissionRadius > 0f)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.radius = emissionRadius;
            shape.radiusThickness = 0.3f;
        }

        MovementDustVfx dust = target.GetComponent<MovementDustVfx>();
        if (dust == null)
        {
            dust = target.AddComponent<MovementDustVfx>();
        }

        dust.Configure(system);
    }

    private static void WirePopup(Material compositeMaterial)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PopupPath);
        try
        {
            SerializedObject popup = new SerializedObject(contents.GetComponent<ItemAcquiredPopup>());
            UnityEngine.UI.Image iconImage = popup.FindProperty("itemIcon").objectReferenceValue as UnityEngine.UI.Image;
            RectTransform icon = iconImage != null ? iconImage.rectTransform : null;
            if (icon == null)
            {
                throw new InvalidOperationException("ItemAcquiredPopup/ItemIcon is missing.");
            }

            UIParticleEffect glow = CreateUIEffect(icon.parent, "IconGlow", new Vector2(520f, 520f));
            glow.GetComponent<RectTransform>().anchoredPosition = icon.anchoredPosition;
            glow.transform.SetSiblingIndex(icon.GetSiblingIndex());
            glow.Configure(AssetDatabase.LoadAssetAtPath<GameObject>(GlowPath),
                compositeMaterial, 22f, 1f, resolution: 1024, padding: 400f);
            UIParticleEffect burst = CreateUIEffect(contents.transform, "AcquisitionBurst", new Vector2(640f, 640f));
            burst.transform.SetAsLastSibling();
            burst.Configure(AssetDatabase.LoadAssetAtPath<GameObject>(BurstPath),
                compositeMaterial, 28f);
            ItemAcquiredPopupVfx effects = contents.GetComponent<ItemAcquiredPopupVfx>();
            if (effects == null)
            {
                effects = contents.AddComponent<ItemAcquiredPopupVfx>();
            }

            effects.Configure(burst, glow);
            Transform legacyGlow = contents.transform.Find("IconGlow");
            if (legacyGlow != null && legacyGlow != glow.transform && legacyGlow.GetComponent<UIParticleEffect>() != null)
            {
                UnityEngine.Object.DestroyImmediate(legacyGlow.gameObject);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PopupPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static UIParticleEffect CreateUIEffect(Transform parent, string name, Vector2 size)
    {
        RectTransform rect = parent.Find(name) as RectTransform;
        if (rect == null)
        {
            rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
        }

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        UIParticleEffect effect = rect.GetComponent<UIParticleEffect>();
        return effect != null ? effect : rect.gameObject.AddComponent<UIParticleEffect>();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
