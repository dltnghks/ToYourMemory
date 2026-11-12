using UnityEngine;
using UnityEngine.Rendering;

public static class SoftToonMaterialConverter
{
    public static bool CanConvert(Material source, out string reason)
    {
        reason = null;
        if (source == null || source.shader == null) { reason = "Missing material"; return false; }
        if (source.renderQueue >= (int)RenderQueue.Transparent ||
            (source.HasProperty("_Surface") && source.GetFloat("_Surface") > 0.5f))
        {
            reason = "Transparent";
            return false;
        }
        string shader = source.shader.name;
        if (shader != "Universal Render Pipeline/Lit" && shader != "Universal Render Pipeline/Simple Lit" &&
            shader != "Shader Graphs/glTF-pbrMetallicRoughness")
        {
            reason = "Custom or unlit shader";
            return false;
        }
        foreach (string texture in new[] { "baseColorTexture", "normalTexture", "occlusionTexture", "emissiveTexture" })
        {
            if ((source.HasProperty(texture + "_texCoord") && source.GetFloat(texture + "_texCoord") > 0.5f) ||
                (source.HasProperty(texture + "_Rotation") && source.GetVector(texture + "_Rotation").sqrMagnitude > 0.00001f))
            {
                reason = "Custom UV set or rotation";
                return false;
            }
        }
        return true;
    }

    public static Material Create(Material source, Shader shader)
    {
        Material result = new Material(shader) { name = source.name + " Soft Toon" };
        bool gltf = source.HasProperty("baseColorFactor");
        CopyTexture(source, result, "_BaseMap", "_BaseMap", "baseColorTexture", "_MainTex");
        CopyTexture(source, result, "_BumpMap", "_BumpMap", "normalTexture");
        CopyTexture(source, result, "_OcclusionMap", "_OcclusionMap", "occlusionTexture");
        CopyTexture(source, result, "_EmissionMap", "_EmissionMap", "emissiveTexture");
        string colorProperty = gltf ? "baseColorFactor" : "_BaseColor";
        if (source.HasProperty(colorProperty)) { result.SetColor("_BaseColor", source.GetColor(colorProperty)); }
        else if (source.HasProperty("_Color")) { result.SetColor("_BaseColor", source.GetColor("_Color")); }
        result.SetFloat("_OcclusionChannel", gltf ? 0f : 1f);
        CopyFloat(source, result, "_BumpScale", gltf ? "normalTexture_scale" : "_BumpScale");
        CopyFloat(source, result, "_OcclusionStrength", gltf ? "occlusionTexture_strength" : "_OcclusionStrength");
        CopyFloat(source, result, "_Cutoff", gltf ? "alphaCutoff" : "_Cutoff");
        CopyFloat(source, result, "_AlphaClip", "_AlphaClip");
        CopyFloat(source, result, "_Cull", "_Cull");
        if (result.GetTexture("_BumpMap") != null) { result.EnableKeyword("_NORMALMAP"); }
        if (result.GetFloat("_AlphaClip") > 0.5f) { result.EnableKeyword("_ALPHATEST_ON"); }

        // glTF's absent emissive texture is black, while URP's absent emission map is white.
        if (gltf && source.HasProperty("emissiveTexture") && source.GetTexture("emissiveTexture") != null && source.HasProperty("emissiveFactor"))
        {
            Color emission = source.GetColor("emissiveFactor");
            if (source.HasProperty("emissiveStrength")) { emission *= source.GetFloat("emissiveStrength"); }
            result.SetColor("_EmissionColor", emission);
        }
        else if (!gltf && source.IsKeywordEnabled("_EMISSION") && source.HasProperty("_EmissionColor"))
        {
            result.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
        }
        result.renderQueue = source.renderQueue;
        result.doubleSidedGI = source.doubleSidedGI;
        result.enableInstancing = source.enableInstancing;
        return result;
    }

    private static void CopyTexture(Material source, Material target, string destination, params string[] candidates)
    {
        foreach (string property in candidates)
        {
            if (!source.HasProperty(property) || source.GetTexture(property) == null) { continue; }
            target.SetTexture(destination, source.GetTexture(property));
            target.SetTextureScale(destination, source.GetTextureScale(property));
            target.SetTextureOffset(destination, source.GetTextureOffset(property));
            if (source.HasProperty(property + "_ST")) { target.SetVector(destination + "_ST", source.GetVector(property + "_ST")); }
            return;
        }
    }

    private static void CopyFloat(Material source, Material target, string destination, string property)
    {
        if (source.HasProperty(property)) { target.SetFloat(destination, source.GetFloat(property)); }
    }
}
