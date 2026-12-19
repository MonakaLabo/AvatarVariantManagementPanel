using System;
using System.Collections.Generic;
using UnityEditor;

namespace MonakaLabo.AVMP.Editor.Validation
{
    /// <summary>
    /// Prefab や Animator Controller のアセットを調べた結果を覚えておく(ウィンドウを描くたびに調べ直さないため)。
    /// アセットの読み込み・編集・Undo があったら全て忘れる。それらに出ない変更(Undo に積まないスクリプトの変更)のために、数秒でも忘れる。
    /// scene の物は覚えない(毎回調べる)。
    /// </summary>
    [InitializeOnLoad]
    public static class AvmpAssetCache
    {
        const double Lifetime = 5;

        static readonly Dictionary<(UnityEngine.Object asset, string kind), object> Values = new Dictionary<(UnityEngine.Object, string), object>();
        static double _since;

        static AvmpAssetCache()
        {
            Undo.undoRedoPerformed += Clear;
            EditorApplication.projectChanged += Clear;
            ObjectChangeEvents.changesPublished += OnChanges;
        }

        static void OnChanges(ref ObjectChangeEventStream stream) => Clear();

        public static void Clear() => Values.Clear();

        /// <summary>asset を調べた結果。kind は調べる内容の名前(同じ asset でも内容ごとに覚える)。返した物は書き換えないこと。</summary>
        public static T Get<T>(UnityEngine.Object asset, string kind, Func<T> read)
        {
            if (!EditorUtility.IsPersistent(asset)) return read();
            var now = EditorApplication.timeSinceStartup;
            if (now - _since > Lifetime)
            {
                Clear();
                _since = now;
            }
            if (Values.TryGetValue((asset, kind), out var found)) return (T)found;
            var value = read();
            Values[(asset, kind)] = value;
            return value;
        }

        class Importer : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) => Clear();
        }
    }
}
