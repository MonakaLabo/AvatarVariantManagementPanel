using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace MonakaLabo.AVMP.Editor.Integrate
{
    /// <summary>
    /// レイヤーやメニュー項目の「中身」を文字列化して指紋にする。アセットの GUID ではなく、
    /// animation が動かすパス・プロパティ・キー値で比較するので、コピーされた同内容のアセットは同一になる。
    /// </summary>
    public class AvmpFingerprint
    {
        readonly Dictionary<int, string> _motionCache = new Dictionary<int, string>();

        public static string Sha(string s)
        {
            using (var sha = SHA1.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").Substring(0, 16);
            }
        }

        static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        // ---------------- レイヤー ----------------

        public string Layer(AnimatorControllerLayer layer)
        {
            var sb = new StringBuilder();
            sb.Append("blend:").Append(layer.blendingMode).Append(";w:").Append(F(layer.defaultWeight)).Append(";");
            if (layer.syncedLayerIndex >= 0) sb.Append("synced:").Append(layer.syncedLayerIndex).Append(";");
            if (layer.stateMachine != null) StateMachine(layer.stateMachine, sb);
            return Sha(sb.ToString());
        }

        void StateMachine(AnimatorStateMachine sm, StringBuilder sb)
        {
            sb.Append("SM{default:").Append(sm.defaultState != null ? sm.defaultState.name : "").Append(";");
            foreach (var cs in sm.states.OrderBy(s => s.state.name))
            {
                var st = cs.state;
                sb.Append("S[").Append(st.name).Append("|m:").Append(Motion(st.motion))
                    .Append("|spd:").Append(F(st.speed)).Append(st.speedParameterActive ? "*" + st.speedParameter : "")
                    .Append(st.timeParameterActive ? "|t:" + st.timeParameter : "")
                    .Append("|wd:").Append(st.writeDefaultValues);
                foreach (var b in st.behaviours) Behaviour(b, sb);
                foreach (var t in st.transitions.OrderBy(TransitionKey)) Transition(t, sb);
                sb.Append("]");
            }
            foreach (var t in sm.anyStateTransitions.OrderBy(TransitionKey)) { sb.Append("ANY"); Transition(t, sb); }
            foreach (var t in sm.entryTransitions.OrderBy(TransitionKey)) { sb.Append("ENTRY"); Transition(t, sb); }
            foreach (var b in sm.behaviours) Behaviour(b, sb);
            foreach (var child in sm.stateMachines.OrderBy(c => c.stateMachine.name))
            {
                sb.Append("SUB:").Append(child.stateMachine.name);
                StateMachine(child.stateMachine, sb);
            }
            sb.Append("}");
        }

        static string TransitionKey(AnimatorTransitionBase t) =>
            (t.destinationState != null ? t.destinationState.name : t.destinationStateMachine != null ? "sm:" + t.destinationStateMachine.name : t.isExit ? "exit" : "")
            + string.Join(",", t.conditions.Select(c => $"{c.parameter}{c.mode}{F(c.threshold)}"));

        static void Transition(AnimatorTransitionBase t, StringBuilder sb)
        {
            sb.Append("T(").Append(TransitionKey(t));
            if (t is AnimatorStateTransition st)
            {
                sb.Append("|exit:").Append(st.hasExitTime).Append(F(st.exitTime)).Append("|dur:").Append(F(st.duration));
            }
            sb.Append(")");
        }

        static void Behaviour(StateMachineBehaviour b, StringBuilder sb)
        {
            if (b == null) return;
            sb.Append("B:").Append(b.GetType().Name);
            if (b is VRCAvatarParameterDriver d)
            {
                sb.Append(d.localOnly ? "(local)" : "");
                foreach (var p in d.parameters)
                {
                    sb.Append("(").Append(p.type).Append(p.name).Append("=").Append(F(p.value))
                        .Append(string.IsNullOrEmpty(p.source) ? "" : "<" + p.source).Append(")");
                }
            }
        }

        // ---------------- animation ----------------

        public string Motion(Motion m)
        {
            if (m == null) return "none";
            var id = m.GetInstanceID();
            if (_motionCache.TryGetValue(id, out var cached)) return cached;

            var sb = new StringBuilder();
            if (m is AnimationClip clip)
            {
                sb.Append("clip:loop=").Append(clip.isLooping).Append(";");
                foreach (var b in AnimationUtility.GetCurveBindings(clip).OrderBy(b => b.path + b.propertyName))
                {
                    sb.Append(b.path).Append("|").Append(b.type.Name).Append("|").Append(b.propertyName).Append(":");
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    if (curve != null) foreach (var k in curve.keys) sb.Append(F(k.time)).Append("=").Append(F(k.value)).Append(",");
                    sb.Append(";");
                }
                foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip).OrderBy(b => b.path + b.propertyName))
                {
                    sb.Append(b.path).Append("|").Append(b.type.Name).Append("|").Append(b.propertyName).Append(":");
                    foreach (var k in AnimationUtility.GetObjectReferenceCurve(clip, b))
                    {
                        var path = k.value != null ? AssetDatabase.GetAssetPath(k.value) + "#" + k.value.name : "null";
                        sb.Append(F(k.time)).Append("=").Append(path).Append(",");
                    }
                    sb.Append(";");
                }
            }
            else if (m is BlendTree bt)
            {
                sb.Append("bt:").Append(bt.blendType).Append(bt.blendParameter).Append(",").Append(bt.blendParameterY).Append(";");
                foreach (var c in bt.children)
                {
                    sb.Append("(").Append(Motion(c.motion)).Append("@").Append(F(c.threshold)).Append(",")
                        .Append(F(c.position.x)).Append(",").Append(F(c.position.y)).Append(c.directBlendParameter).Append(")");
                }
            }
            var hash = Sha(sb.ToString());
            _motionCache[id] = hash;
            return hash;
        }

        /// <summary>レイヤー内の animation が動かす対象("パス:プロパティ")。</summary>
        public static HashSet<string> AnimatedPaths(AnimatorControllerLayer layer)
        {
            var set = new HashSet<string>();
            void Motion(Motion m)
            {
                if (m is AnimationClip clip)
                {
                    foreach (var b in AnimationUtility.GetCurveBindings(clip)) set.Add($"{b.path}:{b.propertyName}");
                    foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip)) set.Add($"{b.path}:{b.propertyName}");
                }
                else if (m is BlendTree bt)
                {
                    foreach (var c in bt.children) Motion(c.motion);
                }
            }
            void Machine(AnimatorStateMachine sm)
            {
                foreach (var cs in sm.states) Motion(cs.state.motion);
                foreach (var child in sm.stateMachines) Machine(child.stateMachine);
            }
            if (layer.stateMachine != null) Machine(layer.stateMachine);
            return set;
        }

        // ---------------- メニュー ----------------

        public static string MenuControl(VRCExpressionsMenu.Control c) =>
            Sha($"{c.name}|{c.type}|{c.parameter?.name}|{F(c.value)}|"
                + string.Join(",", (c.subParameters ?? new VRCExpressionsMenu.Control.Parameter[0]).Select(p => p?.name))
                + "|" + (c.labels == null ? "" : string.Join(",", c.labels.Select(l => l.name))));

        // ---------------- レイヤーが使うパラメータ ----------------

        /// <summary>レイヤーが参照するパラメータ名(遷移条件、BlendTree、State のパラメータ、Parameter Driver)。</summary>
        public static HashSet<string> LayerParameters(AnimatorControllerLayer layer)
        {
            var set = new HashSet<string>();
            if (layer.stateMachine != null) CollectStateMachine(layer.stateMachine, set);
            set.Remove("");
            set.Remove(null);
            return set;
        }

        static void CollectStateMachine(AnimatorStateMachine sm, HashSet<string> set)
        {
            foreach (var cs in sm.states)
            {
                var st = cs.state;
                if (st.speedParameterActive) set.Add(st.speedParameter);
                if (st.timeParameterActive) set.Add(st.timeParameter);
                if (st.mirrorParameterActive) set.Add(st.mirrorParameter);
                if (st.cycleOffsetParameterActive) set.Add(st.cycleOffsetParameter);
                CollectMotion(st.motion, set);
                foreach (var b in st.behaviours) CollectBehaviour(b, set);
                foreach (var t in st.transitions) foreach (var c in t.conditions) set.Add(c.parameter);
            }
            foreach (var t in sm.anyStateTransitions) foreach (var c in t.conditions) set.Add(c.parameter);
            foreach (var t in sm.entryTransitions) foreach (var c in t.conditions) set.Add(c.parameter);
            foreach (var b in sm.behaviours) CollectBehaviour(b, set);
            foreach (var child in sm.stateMachines)
            {
                CollectStateMachine(child.stateMachine, set);
                foreach (var t in sm.GetStateMachineTransitions(child.stateMachine)) foreach (var c in t.conditions) set.Add(c.parameter);
            }
        }

        static void CollectMotion(Motion m, HashSet<string> set)
        {
            if (!(m is BlendTree bt)) return;
            set.Add(bt.blendParameter);
            if (bt.blendType != BlendTreeType.Simple1D && bt.blendType != BlendTreeType.Direct) set.Add(bt.blendParameterY);
            foreach (var c in bt.children)
            {
                if (bt.blendType == BlendTreeType.Direct) set.Add(c.directBlendParameter);
                CollectMotion(c.motion, set);
            }
        }

        static void CollectBehaviour(StateMachineBehaviour b, HashSet<string> set)
        {
            if (!(b is VRCAvatarParameterDriver d)) return;
            foreach (var p in d.parameters)
            {
                set.Add(p.name);
                set.Add(p.source);
            }
        }
    }
}
