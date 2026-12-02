#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;

// 依存なしの独立アセンブリ。パッケージ側がコンパイルエラーでも動く。
// - Temp/avmp_refresh を作ると、Unity が非フォーカスでも Package の再解決 + AssetDatabase.Refresh を実行する
// - コンパイルのたびに、AVMP 関連アセンブリの結果を Temp/avmp_compile.txt に書き出す
//   (Unity を複数起動していると Editor.log が当てにならないため)
[InitializeOnLoad]
static class AvmpTestRefresher
{
    const string Trigger = "Temp/avmp_refresh";
    const string CompileLog = "Temp/avmp_compile.txt";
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
            CompilationPipeline.RequestScriptCompilation();
        };

        CompilationPipeline.compilationStarted += _ => File.WriteAllText(CompileLog, "COMPILING\n");
        CompilationPipeline.assemblyCompilationFinished += (path, messages) =>
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var errors = messages.Where(m => m.type == CompilerMessageType.Error).ToArray();
            if (!name.StartsWith("AVMP") && !name.StartsWith("AvmpTest") && errors.Length == 0) return;
            File.AppendAllText(CompileLog, $"{(errors.Length == 0 ? "OK" : "ERROR")} {name}\n"
                + string.Concat(errors.Select(e => $"  {e.message}\n")));
        };
        CompilationPipeline.compilationFinished += _ => File.AppendAllText(CompileLog, "DONE\n");
    }
}
#endif
