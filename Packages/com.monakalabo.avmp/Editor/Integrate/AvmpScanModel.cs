using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    public enum AvmpGimmickKind
    {
        /// <summary>Descriptor の FX / パラメータ / メニューから見つけたもの</summary>
        Descriptor,
        /// <summary>シーン内の MA 対応 Prefab</summary>
        Prefab,
        /// <summary>Prefab 化されていない、シーン内の MA ギミック(アバター直下の子オブジェクト単位)</summary>
        SceneObject,
    }

    public class ScannedParameter
    {
        public string name;
        public AvmpParameterType type;
        public float defaultValue;
        public bool saved;
        public bool synced;
        /// <summary>Expression Parameters に無く、アニメーター内だけで使うもの</summary>
        public bool animatorOnly;
    }

    public class ScannedLayer
    {
        public AnimatorController controller;
        public int index;
        public string name;
        public string hash;
        /// <summary>animation が動かす対象("パス:プロパティ")。衝突の理由の表示に使う</summary>
        public HashSet<string> animatedPaths = new HashSet<string>();
    }

    public class ScannedMenuItem
    {
        public VRCExpressionsMenu menu;
        public int controlIndex;
        public string path;
        public string hash;
    }

    /// <summary>1 scene の中で見つけた、ひとまとまりのギミック。</summary>
    public class ScannedGimmick
    {
        public string variantId;
        public AvmpGimmickKind kind;
        public string displayName;
        public readonly List<ScannedParameter> parameters = new List<ScannedParameter>();
        public readonly List<ScannedLayer> layers = new List<ScannedLayer>();
        public readonly List<ScannedMenuItem> menuItems = new List<ScannedMenuItem>();

        public GameObject prefabAsset;
        public string prefabInstancePath;
        public bool prefabHasOverrides;
        /// <summary>衣装の Prefab の、子 Module にできる部分(Prefab のルートからのパス)→ この scene で表示しているか</summary>
        public readonly Dictionary<string, bool> partsShown = new Dictionary<string, bool>();

        /// <summary>scene 間で「同じものかもしれない」と照合するための名前キー(p:パラメータ名, l:レイヤー名, prefab:GUID)</summary>
        public readonly HashSet<string> keys = new HashSet<string>();
        /// <summary>中身の指紋。同じなら同一とみなす</summary>
        public string fingerprint;
        /// <summary>適用で移せない理由(空なら移せる)</summary>
        public readonly List<string> blockReasons = new List<string>();
        /// <summary>メニュー(MA Menu Item / Menu Installer)が操作するパラメータ名</summary>
        public readonly HashSet<string> menuParameters = new HashSet<string>();
        /// <summary>パラメータだけで、どこからも使われていない(候補にしない)</summary>
        public bool unused;
        /// <summary>素体標準(Base)のレイヤーだけでできているか</summary>
        public bool isBase;
    }

    public class SceneScan
    {
        public string variantId;
        public string variantLabel;
        public string scenePath;
        public string avatarName;
        public string error;
        public AnimatorController sceneFx;
        public AnimatorController originalFx;
        public VRCExpressionParameters originalParams;
        public readonly List<ScannedGimmick> gimmicks = new List<ScannedGimmick>();
        /// <summary>検出したが対象外のもの(VRCFury など)</summary>
        public readonly List<string> notes = new List<string>();
        /// <summary>適用の前に知っておくべき注意(Animator Layer Control など)。結果の確認で目立つように出す</summary>
        public readonly List<string> warnings = new List<string>();
        /// <summary>アバター本体の直下の部分(ギミック・Armature 以外)→ 表示しているか</summary>
        public readonly Dictionary<string, bool> avatarParts = new Dictionary<string, bool>();
        /// <summary>アバターの元の Prefab(Prefab のインスタンスでなければ null)</summary>
        public GameObject avatarPrefab;
    }

    public enum AvmpVerdict
    {
        Base,
        Common,
        Shared,
        Individual,
    }

    /// <summary>候補の Prefab の中の、子 Module にする部分。</summary>
    public class ScannedPart
    {
        /// <summary>Prefab のルートからのパス(アバター本体の部分なら、アバターのルートからのパス)</summary>
        public string path;
        /// <summary>variantId → その scene で表示しているか</summary>
        public readonly Dictionary<string, bool> shown = new Dictionary<string, bool>();
        /// <summary>子 Module を作るか</summary>
        public bool create = true;
    }

    /// <summary>scene をまたいで同一とみなした候補(移行先 Module 1つ分)。</summary>
    public class IntegrationCandidate
    {
        public string name;
        public AvmpGimmickKind kind;
        public AvmpVerdict verdict;
        /// <summary>同じ名前キーで中身が違うものが他にある</summary>
        public bool conflict;
        /// <summary>名前キーでつながったかたまりの番号。衝突している候補同士は同じ番号</summary>
        public int cluster;
        /// <summary>variantId → その scene でのギミック</summary>
        public readonly Dictionary<string, ScannedGimmick> members = new Dictionary<string, ScannedGimmick>();
        /// <summary>衣装の Prefab の、子 Module にする部分(なければ空)</summary>
        public readonly List<ScannedPart> parts = new List<ScannedPart>();
        public ScannedGimmick Representative
        {
            get
            {
                foreach (var m in members.Values) return m;
                return null;
            }
        }
    }

    public class IntegrationResult
    {
        public readonly List<SceneScan> scenes = new List<SceneScan>();
        public readonly List<IntegrationCandidate> candidates = new List<IntegrationCandidate>();
        /// <summary>全体への注記(Base の判定基準など)</summary>
        public readonly List<string> notes = new List<string>();
        /// <summary>元の Prefab の FX をそのまま使っている為に Base を判定しなかったとき、その FX(未改変と確認できれば Base FX にできる)</summary>
        public UnityEngine.RuntimeAnimatorController unverifiedBaseFx;
        /// <summary>Base を判定できなかったか(notes に理由がある)</summary>
        public bool baseUndetermined;
        /// <summary>scene によって表示・非表示が違う、アバター本体の部分(子 Module にする候補)</summary>
        public readonly List<ScannedPart> avatarParts = new List<ScannedPart>();
        /// <summary>アバター本体の部分をまとめる親 Module の名前</summary>
        public string avatarPartsName = "";
        /// <summary>アバター本体の部分をまとめる親が参照する、元のアバターの Prefab</summary>
        public GameObject avatarPrefab;
    }
}
