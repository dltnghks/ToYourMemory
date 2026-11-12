using System;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public sealed class SaveCatalogBuildProcessor : IPreprocessBuildWithReport
{
    public int callbackOrder => -1000;

    public void OnPreprocessBuild(BuildReport report)
    {
        try
        {
            SaveCatalogAutoUpdater.RefreshNow();
        }
        catch (Exception exception)
        {
            throw new BuildFailedException("Save asset catalog validation failed: " + exception.Message);
        }
    }
}
