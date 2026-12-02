#if UNITY_EDITOR
using System.IO;
using UnityEditor;

// 依存なしの独立アセンブリ。パッケージ側がコンパイルエラーでも動く。
// Temp/avc_refresh を作ると、Unity が非フォーカスでも AssetDatabase.Refresh を実行する。
[InitializeOnLoad]
static class AvcTestRefresher
{
    const string Trigger = "Temp/avc_refresh";
    static double _next;

    static AvcTestRefresher()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(Trigger)) return;
            File.Delete(Trigger);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
        };
    }
}
#endif
