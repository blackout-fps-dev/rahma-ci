using System.IO;
using UnityEditor;
using UnityEngine;

public static class LookSetupOnly
{
    public static void Run()
    {
        LookSetup.SetupScene();
        AssetDatabase.SaveAssets();
        File.WriteAllText("/ci/out/.setup_done", "1");
        Debug.Log("LOOKDEV setup-only pass done");
    }
}
