using System.Collections.Generic;
using System.IO;
using MonakaLabo.AVMP;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

/// <summary>
/// マニュアルの画像を撮るための見本の Family を作る。Temp/avmp_docsample を作ると、
/// Assets/AvmpDocSample/ を消して作り直し、Temp/avmp_docsample.txt に結果を書く。
/// 名前は当たり障りのないものだけにする(実際のプロジェクトの中身を写さない為)。
/// </summary>
[InitializeOnLoad]
static class AvmpDocSample
{
    const string Trigger = "Temp/avmp_docsample";
    const string LogPath = "Temp/avmp_docsample.txt";
    public const string Root = "Assets/AvmpDocSample";
    public const string FamilyPath = Root + "/DocSample.asset";
    static double _next;

    static AvmpDocSample()
    {
        EditorApplication.update += () =>
        {
            var now = EditorApplication.timeSinceStartup;
            if (now < _next || EditorApplication.isCompiling) return;
            _next = now + 1.0;
            if (!File.Exists(Trigger)) return;
            File.Delete(Trigger);
            try
            {
                Build();
                File.WriteAllText(LogPath, "OK " + FamilyPath + "\nDONE\n");
            }
            catch (System.Exception e)
            {
                File.WriteAllText(LogPath, "EXCEPTION " + e + "\nDONE\n");
            }
        };
    }

    // 名前, 説明, タグ, Parameter(名前:型 をカンマ区切り。型は b=Bool, i=Int, f=Float, n=同期しない Bool)
    static readonly (string name, string desc, string tags, string pars)[] Modules =
    {
        ("表情", "ハンドサインで表情を切り替える", "標準", "Face_Lock:b,Face_Select:i"),
        ("ライト", "顔を照らすライト", "ギミック", "Light_On:b,Light_Power:f"),
        ("メガネ", "メガネの表示", "アクセサリー", "Glasses:b"),
        ("帽子", "帽子の表示と色替え", "アクセサリー", "Hat:b,Hat_Color:i"),
        ("ジャケット", "ジャケットの表示", "衣装", "Jacket:b"),
        ("バッグ", "手に持つ・背負うを切り替える", "衣装,ギミック", "Bag:b,Bag_Hold:b"),
        ("浮き輪", "浮き輪の表示", "衣装", "Float_Ring:b"),
        ("サングラス", "サングラスの表示", "アクセサリー", "Sunglasses:b"),
        ("まくら", "手に持つまくら", "ギミック", "Pillow:b,Pillow_Local:n"),
        ("ナイトキャップ", "ナイトキャップの表示", "衣装", "Nightcap:b"),
        ("傘", "手に持つ傘", "ギミック", "Umbrella:b"),
    };

    static void Build()
    {
        if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        AssetDatabase.CreateFolder("Assets", "AvmpDocSample");
        AssetDatabase.CreateFolder(Root, "Modules");

        var family = ScriptableObject.CreateInstance<AvatarFamily>();
        AssetDatabase.CreateAsset(family, FamilyPath);

        var byName = new Dictionary<string, AvatarModule>();
        foreach (var (name, desc, tags, pars) in Modules)
        {
            var m = ScriptableObject.CreateInstance<AvatarModule>();
            m.name = name;
            m.description = desc;
            m.tags.AddRange(tags.Split(','));
            foreach (var p in pars.Split(','))
            {
                var kv = p.Split(':');
                m.parameters.Add(new AvmpParameter
                {
                    name = kv[0],
                    type = kv[1] == "i" ? AvmpParameterType.Int : kv[1] == "f" ? AvmpParameterType.Float : AvmpParameterType.Bool,
                    synced = kv[1] != "n",
                });
            }
            var dir = $"{Root}/Modules/{name}";
            AssetDatabase.CreateFolder($"{Root}/Modules", name);
            AssetDatabase.CreateAsset(m, $"{dir}/{name}.asset");
            var fx = AnimatorController.CreateAnimatorControllerAtPath($"{dir}/{name}_FX.controller");
            m.layers.Add(new AvmpLayer { controller = fx });
            var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            menu.controls.Add(new VRCExpressionsMenu.Control
            {
                name = name,
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = m.parameters[0].name },
            });
            AssetDatabase.CreateAsset(menu, $"{dir}/{name}_Menu.asset");
            m.menuEntries.Add(new AvmpMenuEntry { menu = menu });
            EditorUtility.SetDirty(m);
            byName[name] = m;
            family.modules.Add(m);
        }

        family.commonModules.AddRange(new[] { byName["表情"], byName["ライト"], byName["メガネ"], byName["帽子"] });

        AvmpVariant Variant(string id, string label, int bp, params string[] modules)
        {
            var v = new AvmpVariant { id = id, displayName = label };
            foreach (var n in modules) v.modules.Add(byName[n]);
            // 見えるところは x で伏せる(末尾だけ変えて、重複の警告が出ないようにする)
            v.knownBlueprintId = $"avtr_xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxx{bp}";
            v.blueprintCheckedAt = "2026-12-01 12:00:00";
            family.variants.Add(v);
            return v;
        }

        Variant("casual", "普段着", 1, "ジャケット", "バッグ");
        var swim = Variant("swim", "水着", 2, "浮き輪", "サングラス");
        swim.excludedCommon.Add(byName["帽子"]);
        var pajamas = Variant("pajamas", "パジャマ", 3, "まくら", "ナイトキャップ");
        pajamas.excludedCommon.Add(byName["メガネ"]);
        pajamas.excludedCommon.Add(byName["帽子"]);

        EditorUtility.SetDirty(family);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
}
