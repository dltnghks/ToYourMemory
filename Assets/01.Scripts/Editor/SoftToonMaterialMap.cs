using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class SoftToonMaterialMap : ScriptableObject
{
    [Serializable]
    public sealed class RendererEntry
    {
        public string globalObjectId;
        public string hierarchyPath;
        public Material[] originalMaterials;
        public Material[] toonMaterials;
    }

    public string scenePath;
    public List<RendererEntry> renderers = new List<RendererEntry>();
}
