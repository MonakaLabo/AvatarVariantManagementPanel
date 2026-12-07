using System.Collections.Generic;
using UnityEngine;

namespace MonakaLabo.AVMP
{
    /// <summary>
    /// 編集用 scene の生成・再生成の履歴(Family ごと)。scene のファイルはコピーせず、操作の記録だけを持つ。
    /// ScriptableObject なので、クラスと同じ名前のファイルに置く(違うと Unity がアセットとスクリプトを結び付けられず、開き直すと読めなくなる)。
    /// </summary>
    public class AvmpHistory : ScriptableObject
    {
        public List<AvmpHistoryEntry> entries = new List<AvmpHistoryEntry>();
    }
}
