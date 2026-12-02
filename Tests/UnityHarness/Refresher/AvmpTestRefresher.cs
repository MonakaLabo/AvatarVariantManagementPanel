#if UNITY_EDITOR
using System.IO;
using UnityEditor;

// 依存なしの独立アセンブリ。パッケージ側がコンパイルエラーでも動く。
// Temp/avmp_refresh を作ると、Unity が非フォーカスでも AssetDatabase.Refresh を実行する。
[InitializeOnLoad]
static class AvmpTestRefresher
{
    const string Trigger = "Temp/avmp_refresh";
    static double _next;

    static AvmpTestRefresher()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(Trigger)) return;
            File.Delete(Trigger);
            UnityEditor.PackageManager.Client.Resolve(); // Packages/manifest.json の変更も拾う
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
        };
    }
}
#endif
