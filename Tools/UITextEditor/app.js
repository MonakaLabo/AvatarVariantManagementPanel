// AVMP 画面の文の書き換えツール。data.js(build_data.py が作る)を読み、書いた内容はブラウザに自動で保存する。
"use strict";

const DATA = window.UITEXT_DATA;
const UNITS = DATA.units;
const BY_ID = new Map(UNITS.map(u => [u.id, u]));
// Claude の下書き(drafts.js)。無い ID は「変えなくてよさそう」
const DRAFTS = window.UITEXT_DRAFTS || {};
const HAS_DRAFTS = Object.keys(DRAFTS).length > 0;
const PIECE_TO_UNIT = new Map();
for (const u of UNITS) for (const p of u.pieces) if (!PIECE_TO_UNIT.has(p)) PIECE_TO_UNIT.set(p, u.id);

const STORE_KEY = "avmp-uitext-v1";
const STATUS_LABEL = { todo: "まだ", done: "書いた", keep: "変えない", hold: "保留" };

// ======================================================================= 保存
let state = load();
function load() {
  try {
    const s = JSON.parse(localStorage.getItem(STORE_KEY) || "{}");
    return {
      entries: s.entries || {},
      rules: s.rules || [],
      current: s.current || UNITS[0].id,
      fileFilter: s.fileFilter || "",
      previewWidth: s.previewWidth || 360,
      previewDark: s.previewDark !== false,
      timeLog: s.timeLog || [],
      work: s.work || { total: 0, days: {} },
    };
  } catch (e) { return { entries: {}, rules: [], current: UNITS[0].id, fileFilter: "", previewWidth: 360, previewDark: true, timeLog: [], work: { total: 0, days: {} } }; }
}
let saveTimer = null;
function save() {
  clearTimeout(saveTimer);
  saveTimer = setTimeout(() => {
    localStorage.setItem(STORE_KEY, JSON.stringify(state));
    $("#saved").textContent = "保存しました " + new Date().toLocaleTimeString("ja-JP");
  }, 250);
}
function entry(id) { return state.entries[id] || { status: "todo", text: "", memo: "" }; }
function setEntry(id, patch) {
  const e = Object.assign({}, entry(id), patch, { at: Date.now() });
  state.entries[id] = e;
  save();
}

// ======================================================================= 小物
const $ = s => document.querySelector(s);
const esc = s => String(s).replace(/[&<>"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
const fileGroup = f => f.split("/").slice(0, -1).join("/");
const fileName = f => f.split("/").pop();

/** {…} の印(入れ子を数える)を取り出す。 */
function placeholders(s) {
  const out = [];
  let depth = 0, cur = "";
  for (let i = 0; i < s.length; i++) {
    const c = s[i];
    if (c === "{" && s[i + 1] === "{" && depth === 0) { i++; continue; }
    if (c === "}" && s[i + 1] === "}" && depth === 0) { i++; continue; }
    if (c === "{") { if (depth === 0) cur = ""; depth++; if (depth === 1) { cur = "{"; continue; } }
    if (depth > 0) cur += c;
    if (c === "}" && depth > 0) { depth--; if (depth === 0) out.push(cur); }
  }
  return out;
}
/** 表示用の長さ({…} は 3 字、\n は 0 字として数える)。 */
function visibleLength(s) {
  let t = s;
  for (const p of placeholders(s)) t = t.replace(p, "…");
  return t.replace(/\\n/g, "").length;
}
/** 元の文の見た目({…} を印に、\n を改行に)。 */
function renderText(s, marks) {
  let html = "";
  let i = 0;
  const ph = placeholders(s);
  let rest = s;
  for (const p of ph) {
    const at = rest.indexOf(p);
    html += plain(rest.slice(0, at), marks) + `<span class="ph" title="ここに値が入ります">${esc(p)}</span>`;
    rest = rest.slice(at + p.length);
  }
  html += plain(rest, marks);
  return html;
  function plain(t, marks) {
    let h = esc(t).replace(/\\n/g, '<span class="nl">↵</span>\n').replace(/\\"/g, '"');
    for (const m of marks || []) if (m.text) h = h.split(esc(m.text)).join(`<mark class="${m.cls}">${esc(m.text)}</mark>`);
    return h;
  }
}
/** 書く欄では \n を本物の改行で見せ、保存するときに \n に戻す。 */
const toEdit = s => s.replace(/\\n/g, "\n");
const fromEdit = s => s.replace(/\r?\n/g, "\\n");
/** プレビュー用(\n を改行、{…} をそのまま)。 */
const previewText = s => s.replace(/\\n/g, "\n").replace(/\\"/g, '"');

// ======================================================================= チェック
const PARTICLE_DUP = /(を|の|に|は|が|で|と|て|へ|も|や|か)\1/g;
const WORD_DUP = /([一-鿿ァ-ヶーa-zA-Z]{2,})\1/g;
const FULLWIDTH_ALNUM = /[Ａ-Ｚａ-ｚ０-９]/g;

function checks(orig, text) {
  const res = [];
  if (!text) return res;
  // {…}
  const a = placeholders(orig), b = placeholders(text);
  const missing = a.filter(p => { const i = b.indexOf(p); if (i >= 0) { b.splice(i, 1); return false; } return true; });
  if (missing.length) res.push(["error", `値の印が足りません: ${missing.join("  ")}(消すときは相談して)`]);
  if (b.length) res.push(["error", `元にない値の印があります: ${b.join("  ")}`]);
  // 改行
  const n1 = (orig.match(/\\n/g) || []).length, n2 = (text.match(/\\n/g) || []).length;
  if (n1 !== n2) res.push(["info", `改行(\\n)の数が変わりました: ${n1} → ${n2}`]);
  // 衍字
  const dups = [...new Set((text.match(PARTICLE_DUP) || []).concat(text.match(WORD_DUP) || []))];
  if (dups.length) res.push(["error", `同じ字が続いています: ${dups.map(d => "「" + d + "」").join(" ")}(衍字?)`]);
  // 空白
  if (/^\s|\s$/.test(text)) res.push(["warn", "最初か最後に空白があります"]);
  if (/　/.test(text)) res.push(["warn", "全角スペースがあります"]);
  if (/ {2,}/.test(text) && !/ {2,}/.test(orig)) res.push(["info", "半角スペースが 2 つ続いています"]);
  if (FULLWIDTH_ALNUM.test(text)) res.push(["info", "全角の英数字があります"]);
  if (/[｡､｢｣･]/.test(text)) res.push(["warn", "半角の句読点・かっこ(｡､｢｣･)があります"]);
  // かっこ
  for (const [o, c] of [["(", ")"], ["(", ")"], ["「", "」"], ["『", "』"], ["[", "]"]]) {
    const no = text.split(o).length - 1, nc = text.split(c).length - 1;
    if (no !== nc) { res.push(["warn", `かっこの数が合いません: ${o} ${no} 個、${c} ${nc} 個`]); break; }
  }
  // 長さ
  const l1 = visibleLength(orig), l2 = visibleLength(text);
  if (l2 > l1 * 1.5 && l2 - l1 > 8) res.push(["warn", `元より長くなりました: ${l1} → ${l2} 字(ボタンや見出しなら、はみ出すかも)`]);
  // 句点
  const e1 = /。$/.test(orig.replace(/\\n$/, "")), e2 = /。$/.test(text.replace(/\\n$/, ""));
  if (e1 !== e2) res.push(["info", e1 ? "元は「。」で終わっていますが、書いた文は終わっていません" : "元は「。」で終わっていませんが、書いた文は終わっています"]);
  // 表記ルール
  for (const r of state.rules) if (r.from && text.includes(r.from)) res.push(["warn", `表記ルール: 「${r.from}」→「${r.to}」`]);
  return res;
}
const worst = list => list.some(c => c[0] === "error") ? "error" : list.some(c => c[0] === "warn") ? "warn" : null;

// ======================================================================= 並び・絞り込み
const baseKind = k => k.startsWith("文の中で使う短い文(") ? k.slice("文の中で使う短い文(".length, -1) : k;
const KIND_LIST = [...new Set(UNITS.map(u => baseKind(u.kind)))];
function filtered() {
  const q = $("#search").value.trim();
  const sf = $("#statusFilter").value;
  const kf = $("#kindFilter").value;
  let list = UNITS.filter(u => {
    if (state.fileFilter && u.file !== state.fileFilter) return false;
    const e = entry(u.id);
    if (sf === "warn") { if (!worst(checks(u.text, e.text))) return false; }
    else if (sf === "draft") { if (!DRAFTS[u.id] || !["todo", "hold"].includes(e.status)) return false; }
    else if (sf && e.status !== sf) return false;
    if (kf && !u.kind.includes(kf)) return false;
    if (q && !(u.text.includes(q) || (e.text || "").includes(q) || u.id.includes(q))) return false;
    return true;
  });
  const order = $("#orderSel").value;
  if (order === "short") list = list.slice().sort((a, b) => visibleLength(a.text) - visibleLength(b.text));
  if (order === "similar") list = similarOrder(list);
  return list;
}

// ======================================================================= 似た文
const NORM = new Map(UNITS.map(u => [u.id, u.text.replace(/\{[^}]*\}/g, "").replace(/\\n/g, "")]));
const GRAMS = new Map(UNITS.map(u => [u.id, grams(NORM.get(u.id))]));
function grams(s) { const g = new Set(); for (let i = 0; i < s.length - 1; i++) g.add(s.slice(i, i + 2)); return g; }
function sim(a, b) {
  const A = GRAMS.get(a), B = GRAMS.get(b);
  if (!A.size || !B.size) return 0;
  let n = 0; for (const g of A) if (B.has(g)) n++;
  return n / (A.size + B.size - n);
}
function similarTo(id, k = 8) {
  return UNITS.filter(u => u.id !== id).map(u => [u, sim(id, u.id)]).filter(x => x[1] > 0.18).sort((a, b) => b[1] - a[1]).slice(0, k);
}
function similarOrder(list) {
  const left = new Set(list.map(u => u.id)), out = [];
  for (const u of list) {
    if (!left.has(u.id)) continue;
    left.delete(u.id); out.push(u);
    for (const v of list) if (left.has(v.id) && sim(u.id, v.id) > 0.3) { left.delete(v.id); out.push(v); }
  }
  return out;
}

// ======================================================================= 画面: ファイル一覧
function progressOf(units) {
  const c = { todo: 0, done: 0, keep: 0, hold: 0 };
  for (const u of units) c[entry(u.id).status]++;
  return c;
}
function barHtml(c, total) {
  const w = k => (100 * c[k] / Math.max(1, total)).toFixed(2) + "%";
  return `<div class="done" style="width:${w("done")};background:var(--green)"></div><div style="width:${w("keep")};background:#2e7d3c"></div><div style="width:${w("hold")};background:var(--orange)"></div>`;
}
function renderFiles() {
  const files = [...new Set(UNITS.map(u => u.file))];
  let html = "";
  const all = progressOf(UNITS);
  html += fileRow("", "すべてのファイル", UNITS, all, true);
  let group = null;
  for (const f of files) {
    const g = fileGroup(f);
    if (g !== group) { group = g; html += `<div class="fgroup">${esc(g)}</div>`; }
    const us = UNITS.filter(u => u.file === f);
    html += fileRow(f, fileName(f), us, progressOf(us));
  }
  $("#files").innerHTML = html;
  for (const el of document.querySelectorAll(".file")) el.onclick = () => {
    state.fileFilter = el.dataset.file;
    const list = filtered();
    if (list.length && !list.some(u => u.id === state.current)) state.current = (list.find(u => entry(u.id).status === "todo") || list[0]).id;
    save(); renderAll();
  };
}
function fileRow(f, name, us, c, isAll) {
  const finished = c.done + c.keep;
  const on = state.fileFilter === f ? " on" : "";
  const complete = !isAll && finished === us.length ? " complete" : "";
  return `<div class="file${on}${complete}${isAll ? " all" : ""}" data-file="${esc(f)}">
    <div class="name"><span>${esc(name)}</span><span class="count">${finished} / ${us.length}</span></div>
    <div class="bar">${barHtml(c, us.length)}</div></div>`;
}

// ======================================================================= 画面: 全体の進み具合
function renderOverall() {
  const c = progressOf(UNITS), total = UNITS.length;
  $("#overallBar").innerHTML = barHtml(c, total);
  const pct = (100 * (c.done + c.keep) / total).toFixed(1);
  $("#overallText").textContent = `全体 ${pct}%  ・  書いた ${c.done}  ・  変えない ${c.keep}  ・  保留 ${c.hold}  ・  まだ ${c.todo}  (全 ${total})` + eta(c);
}
function eta(c) {
  const log = state.timeLog.slice(-40).filter(x => x.ms > 1500 && x.ms < 15 * 60 * 1000);
  if (log.length < 5 || !c.todo) return "";
  const avg = log.reduce((a, x) => a + x.ms, 0) / log.length;
  const h = (avg * (c.todo + c.hold)) / 3600000;
  return `  ・  このペースだと残り約 ${h < 1 ? Math.round(h * 60) + " 分" : h.toFixed(1) + " 時間"}`;
}

// ======================================================================= 画面: 1 項目
let openedAt = Date.now();
function current() { return BY_ID.get(state.current) || UNITS[0]; }

function renderCard() {
  const u = current();
  const e = entry(u.id);
  const list = filtered();
  const idx = list.findIndex(x => x.id === u.id);
  const pieces = u.pieces.length > 1 ? `<div class="note">コードでは ${u.pieces.length} つに分かれている文(${u.pieces.join(", ")})をまとめて出しています。1 つの文として書いてください。分けるのは置き換えのときにやります。</div>` : "";
  const inner = u.inner && u.inner.length ? `<div class="note">この文の中で使う短い文: ${u.inner.map(i => `<a data-go="${PIECE_TO_UNIT.get(i) || i}">${i}「${esc((BY_ID.get(PIECE_TO_UNIT.get(i)) || {}).text || "")}」</a>`).join("、")}(別の項目として書けます)</div>` : "";
  const used = u.usedIn && u.usedIn.length ? `<div class="note">この短い文を使っている文: ${u.usedIn.map(i => `<a data-go="${PIECE_TO_UNIT.get(i) || i}">${i}</a>`).join("、")}</div>` : "";
  const others = u.at.length > 1 ? `(ほか ${u.at.length - 1} か所: ${u.at.slice(1).map(esc).join(", ")})` : "";
  const rulesMarks = state.rules.filter(r => r.from).map(r => ({ text: r.from, cls: "rule-hit" }));

  $("#card").innerHTML = `
    <div class="head">
      <span class="uid">${u.id}</span>
      <span class="badge status-${e.status}">${STATUS_LABEL[e.status]}</span>
      <span class="badge">${esc(u.kind)}</span>
      <span class="pos">${idx >= 0 ? `${idx + 1} / ${list.length}` : "(絞り込みの外)"}</span>
    </div>
    <div class="where">${esc(u.where)}</div>
    <div class="kind">${esc(u.kind)}${u.method ? `  ・  コードの場所: ${esc(u.method)}` : ""}</div>
    <div class="loc">${esc(u.file)}:${u.line} ${others}</div>

    <div class="block">
      <h3>元の文 <span class="right">${visibleLength(u.text)} 字</span></h3>
      <div class="orig">${renderText(u.text)}</div>
      ${pieces}${inner}${used}
    </div>
    ${draftBlock(u, e)}

    <div class="block">
      <h3>書き換えた文 <span class="right len" id="lenInfo"></span></h3>
      <textarea id="newText" spellcheck="false" placeholder="ここに書く。改行は Enter でそのまま。値の印 {…} は残してね">${esc(toEdit(e.text || ""))}</textarea>
      <div class="row">
        <button id="copyOrig" title="Alt+C">元の文を写す</button>
        <button id="keepBtn" title="Alt+N">変えない</button>
        <button id="holdBtn" title="Alt+H">保留</button>
        <span class="grow"></span>
        <button id="prevBtn" title="Ctrl+Shift+Enter">◀ 前へ</button>
        <button id="nextBtn" class="primary" title="Ctrl+Enter">次へ ▶</button>
      </div>
      <div class="row"><input id="memo" placeholder="メモ(私への伝言など。書き出しに入ります)" value="${esc(e.memo || "")}"></div>
      <div class="checks" id="checks"></div>
    </div>

    <div class="block">
      <h3>見た目の試し(Unity に近い形)
        <span class="right prevctl">幅 <input type="range" id="pw" min="160" max="720" step="10" value="${state.previewWidth}"> <span id="pwv">${state.previewWidth}px</span>
        <label><input type="checkbox" id="pd" ${state.previewDark ? "checked" : ""}> 暗いテーマ</label></span></h3>
      <div class="prevgrid">
        <div><h4>元</h4><div class="unity${state.previewDark ? " dark" : ""}" style="width:${state.previewWidth}px">${preview(u, u.text)}</div></div>
        <div><h4>書いた文</h4><div class="unity${state.previewDark ? " dark" : ""}" id="prevNew" style="width:${state.previewWidth}px"></div></div>
      </div>
    </div>

    <div class="block">
      <h3>コード(どこに出るかの手がかり。黄色の行に文がある)</h3>
      <pre class="code">${u.code.lines.map((l, i) => {
        const n = u.code.from + i;
        return `<div class="${u.code.mark.includes(n) ? "mark" : ""}"><span class="ln">${n}</span>${esc(l)}</div>`;
      }).join("")}</pre>
    </div>`;

  const ta = $("#newText");
  const update = () => {
    setEntry(u.id, { text: fromEdit(ta.value) });
    renderChecks(u, fromEdit(ta.value));
    autoGrow(ta);
  };
  ta.addEventListener("input", update);
  autoGrow(ta);
  renderChecks(u, fromEdit(ta.value));
  $("#memo").addEventListener("input", ev => setEntry(u.id, { memo: ev.target.value }));
  $("#copyOrig").onclick = copyOriginal;
  if ($("#copyDraft")) $("#copyDraft").onclick = copyDraft;
  $("#keepBtn").onclick = () => mark("keep");
  $("#holdBtn").onclick = () => mark("hold");
  $("#prevBtn").onclick = () => go(-1);
  $("#nextBtn").onclick = () => next();
  $("#pw").oninput = ev => { state.previewWidth = +ev.target.value; save(); for (const el of document.querySelectorAll(".unity")) el.style.width = state.previewWidth + "px"; $("#pwv").textContent = state.previewWidth + "px"; };
  $("#pd").onchange = ev => { state.previewDark = ev.target.checked; save(); for (const el of document.querySelectorAll(".unity")) el.classList.toggle("dark", state.previewDark); };
  for (const a of document.querySelectorAll("#card [data-go]")) a.onclick = () => jump(a.dataset.go);
  ta.focus();
  ta.setSelectionRange(ta.value.length, ta.value.length);
  openedAt = Date.now();
}

function renderChecks(u, text) {
  const list = checks(u.text, text);
  const box = $("#checks");
  if (!text) box.innerHTML = `<div class="check info">まだ何も書いていません。空のまま進むと「まだ」のまま残ります(そのままでいいなら「変えない」)。</div>`;
  else box.innerHTML = list.length ? list.map(([lv, m]) => `<div class="check ${lv}">${esc(m)}</div>`).join("") : `<div class="check ok">気になるところはありません</div>`;
  $("#lenInfo").textContent = text ? `${visibleLength(text)} 字(元 ${visibleLength(u.text)} 字)` : "";
  $("#prevNew").innerHTML = text ? preview(u, text) : `<span style="opacity:.6">(まだ書いていない)</span>`;
}

function preview(u, s) {
  const t = esc(previewText(s));
  switch (u.cls) {
    case "button": return `<span class="u-button">${t}</span>`;
    case "helpbox": return `<div class="u-help">${t}</div>`;
    case "tooltip": return `<span class="u-tip">${t}</span>`;
    case "dialog": return `<div class="u-dialog"><b>AVMP</b>${t}</div>`;
    case "menu": return `<div class="u-menu"><div>…</div><div class="hl">${t}</div><div>…</div></div>`;
    case "log": return `<div class="u-log">${t}</div>`;
    case "undo": return `<span class="u-undo">元に戻す ${t}</span>`;
    case "header": return `<div class="u-bold">${t}</div>`;
    default: return `<div class="u-label">${t}</div>`;
  }
}
function autoGrow(ta) { ta.style.height = "auto"; ta.style.height = Math.max(90, ta.scrollHeight + 4) + "px"; }

// ======================================================================= 動かす
function logTime() {
  const ms = Date.now() - openedAt;
  state.timeLog.push({ id: state.current, ms });
  if (state.timeLog.length > 200) state.timeLog.shift();
}
function next() {
  const u = current();
  const ta = $("#newText");
  const text = ta ? fromEdit(ta.value) : entry(u.id).text;
  const e = entry(u.id);
  let status = e.status;
  if (text) status = status === "hold" ? "hold" : "done";
  if (!text && status === "done") status = "todo";
  setEntry(u.id, { text, status });
  logTime();
  go(+1);
}
function mark(status) {
  const ta = $("#newText");
  setEntry(current().id, { status, text: status === "keep" ? "" : (ta ? fromEdit(ta.value) : "") });
  logTime();
  go(+1);
}
function go(delta) {
  const list = filtered();
  let idx = list.findIndex(u => u.id === state.current);
  if (idx < 0) idx = delta > 0 ? -1 : list.length;
  const n = list[idx + delta];
  if (!n) { renderAll(); return; }
  state.current = n.id;
  save();
  renderAll();
}
function jump(id) {
  if (!BY_ID.has(id)) return;
  state.current = id;
  const u = BY_ID.get(id);
  if (state.fileFilter && state.fileFilter !== u.file) state.fileFilter = "";
  save(); renderAll();
}
// 下書き: 元の文との違いに印を付けて出す。まだ・保留のときだけ
function draftBlock(u, e) {
  if (!HAS_DRAFTS || !["todo", "hold"].includes(e.status)) return "";
  const d = DRAFTS[u.id];
  if (!d) return `<div class="block draft none"><h3>下書き(Claude)</h3><div class="note" style="margin:0">変えなくてよさそう(Alt+N で「変えない」)</div></div>`;
  return `<div class="block draft"><h3>下書き(Claude) <span class="right">${visibleLength(d)} 字 ・ 黄色 = 元から変えた所</span></h3>
    <div class="orig">${diffHtml(u.text, d)}</div>
    <div class="row"><button id="copyDraft" title="Alt+D">下書きを写す</button></div></div>`;
}
function diffHtml(a, b) {
  // 文字単位の LCS。b のうち a に無い所に印を付ける
  const n = a.length, m = b.length;
  const dp = Array.from({ length: n + 1 }, () => new Uint16Array(m + 1));
  for (let i = n - 1; i >= 0; i--) for (let j = m - 1; j >= 0; j--) dp[i][j] = a[i] === b[j] ? dp[i + 1][j + 1] + 1 : Math.max(dp[i + 1][j], dp[i][j + 1]);
  let i = 0, j = 0, html = "", run = "", runChg = false;
  const flush = () => { if (run) html += runChg ? `<span class="dchg">${draftText(run)}</span>` : draftText(run); run = ""; };
  const push = (ch, chg) => { if (chg !== runChg) { flush(); runChg = chg; } run += ch; };
  while (j < m) {
    if (i < n && a[i] === b[j]) { push(b[j], false); i++; j++; }
    else if (i < n && dp[i + 1][j] >= dp[i][j + 1]) i++;
    else { push(b[j], true); j++; }
  }
  flush();
  return html;
}
const draftText = t => esc(t).replace(/\\n/g, '<span class="nl">↵</span>\n').replace(/\\"/g, '"');
function copyDraft() {
  const d = DRAFTS[current().id];
  const ta = $("#newText");
  if (!d || !ta) return;
  if (ta.value && !confirm("書いた文を、下書きで置き換えますか?")) return;
  ta.value = toEdit(d);
  ta.dispatchEvent(new Event("input"));
  ta.focus();
}
function copyOriginal() {
  const ta = $("#newText");
  if (ta.value && !confirm("書いた文を、元の文で置き換えますか?")) return;
  ta.value = toEdit(current().text);
  ta.dispatchEvent(new Event("input"));
  ta.focus();
}

document.addEventListener("keydown", ev => {
  if (!$("#dialog").classList.contains("hidden")) { if (ev.key === "Escape") closeDialog(); return; }
  if (ev.ctrlKey && ev.key === "Enter") { ev.preventDefault(); if (ev.shiftKey) go(-1); else next(); return; }
  if (ev.altKey && !ev.ctrlKey) {
    const k = ev.key.toLowerCase();
    if (k === "n") { ev.preventDefault(); mark("keep"); }
    else if (k === "h") { ev.preventDefault(); mark("hold"); }
    else if (k === "c") { ev.preventDefault(); copyOriginal(); }
    else if (k === "d") { ev.preventDefault(); copyDraft(); }
  }
});

// ======================================================================= 右の欄
let tab = "list";
let termSel = "";
function renderSide() {
  for (const b of document.querySelectorAll(".tabs button")) b.classList.toggle("on", b.dataset.tab === tab);
  const body = $("#tabBody");
  if (tab === "list") body.innerHTML = sideList();
  if (tab === "similar") body.innerHTML = sideSimilar();
  if (tab === "terms") body.innerHTML = sideTerms();
  if (tab === "rules") body.innerHTML = sideRules();
  if (tab === "stats") body.innerHTML = sideStats();
  for (const el of body.querySelectorAll("[data-go]")) el.onclick = () => jump(el.dataset.go);
  bindSide(body);
  const on = body.querySelector(".item.on");
  if (on) on.scrollIntoView({ block: "nearest" });
}
function itemHtml(u, extra = "") {
  const e = entry(u.id);
  const w = worst(checks(u.text, e.text));
  return `<div class="item${u.id === state.current ? " on" : ""}" data-go="${u.id}">
    <div class="t"><span class="dot ${e.status}"></span>${esc(previewText(u.text))}</div>
    ${e.text ? `<div class="n">→ ${esc(previewText(e.text))}</div>` : ""}
    <div class="meta"><span>${u.id}</span><span>${STATUS_LABEL[e.status]}</span>${w ? `<span style="color:var(--${w === "error" ? "red" : "orange"})">● 注意</span>` : ""}${extra}</div></div>`;
}
function sideList() {
  const list = filtered();
  return `<div class="side-h">${state.fileFilter ? esc(fileName(state.fileFilter)) : "すべて"}(絞り込み後 ${list.length} 件)</div>` + list.map(u => itemHtml(u)).join("");
}
function sideSimilar() {
  const u = current();
  const sims = similarTo(u.id);
  if (!sims.length) return `<div class="side-h">似た文はありません</div>`;
  return `<div class="side-h">「${esc(NORM.get(u.id).slice(0, 18))}…」に似た文</div>
    <div class="note" style="margin:0 0 8px">ほかで書いた言い回しを揃えたいときに。</div>` +
    sims.map(([v, s]) => itemHtml(v, `<span>似ている度 ${(s * 100).toFixed(0)}%</span>`)).join("");
}
const TERMS = ["scene", "Module", "Family", "Prefab", "共通", "個別", "入れる", "外す", "生成", "再生成", "編集用 scene", "元の scene", "上書き", "パラメータ", "メニュー", "FX", "レイヤー", "ビルド", "アップロード", "検証", "統合", "履歴", "ロールバック", "バックアップ", "Blueprint ID", "bits", "同期", "Slot", "Base", "インスタンス", "設定", "確認", "見つかりません", "できません", "してください"];
function sideTerms() {
  const counts = TERMS.map(t => [t, UNITS.filter(u => u.text.includes(t)).length]).filter(x => x[1] > 0);
  let html = `<div class="side-h">用語(元の文に出てくる回数)</div><div class="chips">` +
    counts.map(([t, n]) => `<span class="chip${t === termSel ? " on" : ""}" data-term="${esc(t)}">${esc(t)} ${n}</span>`).join("") + `</div>
    <div class="row"><input id="termInput" placeholder="ほかの言葉で探す" value="${esc(TERMS.includes(termSel) ? "" : termSel)}" style="flex:1;padding:5px;background:#0f1319;color:var(--text);border:1px solid var(--line);border-radius:6px"></div>`;
  if (termSel) {
    const hits = UNITS.filter(u => u.text.includes(termSel) && entry(u.id).text);
    const notYet = UNITS.filter(u => u.text.includes(termSel) && !entry(u.id).text).length;
    html += `<div class="side-h">「${esc(termSel)}」を含む元の文を、どう書いたか(${hits.length} 件、まだ ${notYet} 件)</div>`;
    html += hits.map(u => `<div class="item" data-go="${u.id}"><div class="t">${renderText(u.text, [{ text: termSel, cls: "term" }])}</div><div class="n">→ ${renderText(entry(u.id).text)}</div><div class="meta">${u.id}</div></div>`).join("");
  }
  return html;
}
const VARIANTS = [["よい", "良い"], ["できる", "出来る"], ["ください", "下さい"], ["とき", "時"], ["こと", "事"], ["ため", "為"], ["など", "等"], ["ない", "無い"], ["ある", "有る"], ["分かる", "わかる", "判る"], ["すべて", "全て"], ["いったん", "一旦"], ["まだ", "未だ"], ["もう一度", "もういちど", "再度"], ["見つかりません", "見つからない"], ["scene", "シーン"], ["Module", "モジュール"], ["Prefab", "プレハブ"], ["ビルド", "Build"], ["…", "..."], ["(", "("], [")", ")"], ["・", "/"]];
function countIn(from) {
  let n = 0, items = 0;
  if (!from) return { n, items };
  for (const u of UNITS) { const t = entry(u.id).text; if (!t) continue; const k = t.split(from).length - 1; if (k) { n += k; items++; } }
  return { n, items };
}
function replaceAll(pairs) {
  let n = 0;
  for (const u of UNITS) {
    const e = entry(u.id);
    if (!e.text) continue;
    let t = e.text;
    for (const [a, b] of pairs) t = t.split(a).join(b);
    if (t !== e.text) { state.entries[u.id] = Object.assign({}, e, { text: t }); n++; }
  }
  save(); renderAll();
  return n;
}
function sideRules() {
  const written = UNITS.map(u => entry(u.id).text).filter(Boolean);
  let html = `<div class="side-h">自分の表記ルール</div>
    <div class="note" style="margin:0 0 8px">左の言葉が書いた文に出てくると、注意と赤い印が出ます。</div>`;
  state.rules.forEach((r, i) => {
    html += `<div class="rule"><input data-rule="${i}" data-k="from" value="${esc(r.from)}"> → <input data-rule="${i}" data-k="to" value="${esc(r.to)}"> <button data-del="${i}">×</button></div>`;
  });
  html += `<button id="addRule">+ ルールを足す</button>`;
  html += `<div class="side-h">表記の揺れ(書いた文の中で、両方使っているもの)</div>`;
  let any = false;
  for (const v of VARIANTS) {
    const counts = v.map(w => [w, written.filter(t => t.includes(w)).length]);
    if (counts.filter(c => c[1] > 0).length < 2) continue;
    any = true;
    html += `<div class="var"><div class="pair">${counts.map(([w, n]) => `<span><b>${esc(w)}</b> ${n} 件</span>`).join("")}</div>
      <div class="row">${counts.map(([w]) => `<button data-prefer="${esc(w)}" data-group="${esc(v.join("|"))}">「${esc(w)}」に揃える(ルールにする)</button>`).join("")}</div></div>`;
  }
  if (!any) html += `<div class="note">今のところ揺れはありません。</div>`;
  const half = { n: ["｡", "､", "｢", "｣", "･"].reduce((a, ch) => a + countIn(ch).n, 0) };
  html += `<div class="side-h">書いた文をまとめて置き換える</div>
    <div class="note" style="margin:0 0 8px">書いた文(すべてのファイル)の中の字をまとめて置き換えます。元の文は変わりません。</div>
    <button id="fixHalf"${half.n ? "" : " disabled"}>半角の ｡､｢｣･ を全角の 。、「」・ にする(${half.n} か所)</button>
    <div class="rule" style="margin-top:8px"><input id="repFrom" placeholder="この字を"> → <input id="repTo" placeholder="この字に"></div>
    <div class="row"><span id="repCount" class="note" style="margin:0"></span> <button id="repDo">置き換える</button></div>`;
  return html;
}
function sideStats() {
  const c = progressOf(UNITS);
  const total = UNITS.length;
  const byKind = {};
  for (const u of UNITS) {
    const k = baseKind(u.kind);
    byKind[k] = byKind[k] || { n: 0, f: 0 };
    byKind[k].n++;
    if (["done", "keep"].includes(entry(u.id).status)) byKind[k].f++;
  }
  const chars = UNITS.reduce((a, u) => a + (entry(u.id).text ? visibleLength(entry(u.id).text) : 0), 0);
  const warnN = UNITS.filter(u => worst(checks(u.text, entry(u.id).text))).length;
  return `<div class="side-h">全体</div><div class="big">${(100 * (c.done + c.keep) / total).toFixed(1)}%</div>
    <div class="stat"><span>書いた</span><b>${c.done}</b></div>
    <div class="stat"><span>変えない</span><b>${c.keep}</b></div>
    <div class="stat"><span>保留</span><b>${c.hold}</b></div>
    <div class="stat"><span>まだ</span><b>${c.todo}</b></div>
    <div class="stat"><span>注意があるもの</span><b>${warnN}</b></div>
    <div class="stat"><span>書いた字数</span><b>${chars.toLocaleString()} 字</b></div>
    <div class="side-h">作業した時間</div>
    <div class="stat"><span>合計</span><b>${hms(state.work.total)}</b></div>
    <div class="stat"><span>今回(開いてから)</span><b>${hms(sessionMs)}</b></div>
    ${state.work.total > 60000 && (c.done + c.keep) ? `<div class="stat"><span>1 項目あたり</span><b>${hms(state.work.total / (c.done + c.keep))}</b></div>` : ""}
    ${Object.entries(state.work.days).sort((a, b) => b[0].localeCompare(a[0])).slice(0, 14).map(([d, ms]) => `<div class="stat"><span>${d}</span><b>${hms(ms)}</b></div>`).join("")}
    <div class="note">このタブが前に出ていて、最後に操作してから ${IDLE_MIN} 分以内の時間だけ数えます。</div>
    <div class="side-h">種類ごと(済 / 全部)</div>` +
    Object.entries(byKind).sort((a, b) => b[1].n - a[1].n).map(([k, v]) => `<div class="stat"><span>${esc(k)}</span><b>${v.f} / ${v.n}</b></div>`).join("");
}
function bindSide(body) {
  for (const ch of body.querySelectorAll("[data-term]")) ch.onclick = () => { termSel = termSel === ch.dataset.term ? "" : ch.dataset.term; renderSide(); };
  const ti = body.querySelector("#termInput");
  if (ti) ti.onchange = () => { termSel = ti.value.trim(); renderSide(); };
  for (const inp of body.querySelectorAll("[data-rule]")) inp.oninput = () => { state.rules[+inp.dataset.rule][inp.dataset.k] = inp.value; save(); renderChecks(current(), fromEdit($("#newText").value)); };
  for (const b of body.querySelectorAll("[data-del]")) b.onclick = () => { state.rules.splice(+b.dataset.del, 1); save(); renderSide(); renderChecks(current(), fromEdit($("#newText").value)); };
  const add = body.querySelector("#addRule");
  if (add) add.onclick = () => { state.rules.push({ from: "", to: "" }); save(); renderSide(); };
  for (const b of body.querySelectorAll("[data-prefer]")) b.onclick = () => {
    const to = b.dataset.prefer;
    for (const from of b.dataset.group.split("|")) if (from !== to && !state.rules.some(r => r.from === from)) state.rules.push({ from, to });
    save(); renderSide(); renderChecks(current(), fromEdit($("#newText").value));
  };
  const fh = body.querySelector("#fixHalf");
  if (fh) fh.onclick = () => {
    if (!confirm("書いた文の中の半角の ｡､｢｣･ を、全角の 。、「」・ に置き換えます。よろしいですか?")) return;
    const n = replaceAll([["｡", "。"], ["､", "、"], ["｢", "「"], ["｣", "」"], ["･", "・"]]);
    alert(`${n} 項目を置き換えました。`);
  };
  const rf = body.querySelector("#repFrom"), rt = body.querySelector("#repTo"), rc = body.querySelector("#repCount");
  if (rf) {
    const upd = () => { const c = countIn(rf.value); rc.textContent = rf.value ? `${c.items} 項目・${c.n} か所` : ""; };
    rf.oninput = upd; upd();
    body.querySelector("#repDo").onclick = () => {
      const c = countIn(rf.value);
      if (!rf.value || !c.n) return;
      if (!confirm(`書いた文の中の「${rf.value}」を「${rt.value}」に置き換えます(${c.items} 項目・${c.n} か所)。よろしいですか?`)) return;
      const n = replaceAll([[rf.value, rt.value]]);
      alert(`${n} 項目を置き換えました。`);
    };
  }
}
for (const b of document.querySelectorAll(".tabs button")) b.onclick = () => { tab = b.dataset.tab; renderSide(); };

// ======================================================================= 書き出し
function exportUnits(units) {
  let out = [], cur = null;
  for (const u of units) {
    const e = entry(u.id);
    if (u.file !== cur) { cur = u.file; out.push(`\n## ${u.file}\n`); }
    const label = u.pieces.length > 1 ? `${u.id}(${u.pieces.join("+")} をまとめた文)` : u.id;
    out.push(`### ${label}  ${u.kind}  \`${u.file}:${u.line}\`${u.at.length > 1 ? `(ほか ${u.at.length - 1} か所)` : ""}`);
    out.push(`状態: ${STATUS_LABEL[e.status]}`);
    out.push(`元: ${u.text}`);
    out.push(`新: ${e.status === "keep" ? "" : (e.text || "")}`);
    if (e.memo) out.push(`メモ: ${e.memo}`);
    const w = checks(u.text, e.text).filter(c => c[0] === "error");
    if (w.length) out.push(`注意: ${w.map(c => c[1]).join(" / ")}`);
    out.push("");
  }
  return out.join("\n");
}
function toCsv(units) {
  const q = s => `"${String(s || "").replace(/"/g, '""')}"`;
  const rows = [["id", "pieces", "status", "file", "line", "kind", "orig", "new", "memo"].join(",")];
  for (const u of units) {
    const e = entry(u.id);
    rows.push([u.id, u.pieces.join("+"), STATUS_LABEL[e.status], u.file, u.line, u.kind, u.text, e.status === "keep" ? "" : e.text, e.memo].map(q).join(","));
  }
  return "﻿" + rows.join("\r\n");
}
function openExport() {
  const files = [...new Set(UNITS.map(u => u.file))];
  const curFile = state.fileFilter || current().file;
  $("#dialogBox").innerHTML = `<h2>書き出す</h2>
    <div class="opts">
      <label>範囲 <select id="exScope">
        <option value="file">ファイル: ${esc(fileName(curFile))}</option>
        <option value="all">すべて</option>
        ${files.map(f => `<option value="f:${esc(f)}">${esc(f)}</option>`).join("")}
      </select></label>
      <label>形 <select id="exFmt"><option value="md">md(渡す用)</option><option value="csv">CSV</option><option value="json">まるごと(作業の控え)</option></select></label>
      <label><input type="checkbox" id="exOnly" checked> まだ・保留も入れる</label>
    </div>
    <div id="exWarn"></div>
    <textarea id="exOut" readonly></textarea>
    <div class="row"><button id="exCopy" class="primary">コピー</button><button id="exSave">ファイルに保存</button>
      <span class="grow"></span><button id="imBtn">控えから読み込む…</button><input type="file" id="imFile" accept=".json" class="hidden"><button id="exClose">閉じる</button></div>`;
  $("#dialog").classList.remove("hidden");
  const refresh = () => {
    const sc = $("#exScope").value;
    let us = sc === "all" ? UNITS : UNITS.filter(u => u.file === (sc === "file" ? curFile : sc.slice(2)));
    const pending = us.filter(u => ["todo", "hold"].includes(entry(u.id).status));
    const errors = us.filter(u => worst(checks(u.text, entry(u.id).text)) === "error");
    $("#exWarn").innerHTML = (pending.length ? `<div class="check warn">まだ・保留が ${pending.length} 件あります。</div>` : `<div class="check ok">この範囲は全部済みです。</div>`) +
      (errors.length ? `<div class="check error">エラーの注意が ${errors.length} 件あります(${errors.slice(0, 6).map(u => u.id).join(", ")}${errors.length > 6 ? " …" : ""})。</div>` : "");
    if (!$("#exOnly").checked) us = us.filter(u => !["todo", "hold"].includes(entry(u.id).status));
    const fmt = $("#exFmt").value;
    $("#exOut").value = fmt === "md" ? exportUnits(us) : fmt === "csv" ? toCsv(us) : JSON.stringify({ tool: "avmp-uitext", savedAt: new Date().toISOString(), state }, null, 1);
  };
  for (const id of ["#exScope", "#exFmt", "#exOnly"]) $(id).onchange = refresh;
  refresh();
  $("#exCopy").onclick = () => { navigator.clipboard.writeText($("#exOut").value); $("#exCopy").textContent = "コピーしました"; };
  $("#exSave").onclick = () => {
    const fmt = $("#exFmt").value, sc = $("#exScope").value;
    const name = (sc === "all" ? "all" : fileName(sc === "file" ? curFile : sc.slice(2)).replace(/\.cs$/, "")) ;
    const ext = fmt === "md" ? "md" : fmt === "csv" ? "csv" : "json";
    const blob = new Blob([$("#exOut").value], { type: "text/plain;charset=utf-8" });
    const a = document.createElement("a");
    a.href = URL.createObjectURL(blob);
    a.download = fmt === "json" ? `UIText_backup_${new Date().toISOString().slice(0, 16).replace(/[:T]/g, "")}.json` : `UIText_${name}.${ext}`;
    a.click();
  };
  $("#imBtn").onclick = () => $("#imFile").click();
  $("#imFile").onchange = ev => {
    const f = ev.target.files[0]; if (!f) return;
    f.text().then(t => {
      const j = JSON.parse(t);
      if (!j.state || !confirm("今の作業を、この控えの内容で置き換えますか?")) return;
      state = Object.assign(load(), j.state); save(); closeDialog(); renderAll();
    });
  };
  $("#exClose").onclick = closeDialog;
}
function closeDialog() { $("#dialog").classList.add("hidden"); const ta = $("#newText"); if (ta) ta.focus(); }
$("#exportBtn").onclick = openExport;
$("#dialog").onclick = ev => { if (ev.target.id === "dialog") closeDialog(); };

// ======================================================================= 起動
$("#kindFilter").innerHTML += KIND_LIST.map(k => `<option>${esc(k)}</option>`).join("");
for (const id of ["#statusFilter", "#kindFilter", "#orderSel"]) $(id).onchange = () => { const l = filtered(); if (l.length && !l.some(u => u.id === state.current)) state.current = l[0].id; renderAll(); };
$("#search").oninput = () => { const l = filtered(); if (l.length && !l.some(u => u.id === state.current)) state.current = l[0].id; renderAll(); };

function renderAll() {
  renderFiles();
  renderOverall();
  renderCard();
  renderSide();
}
// ======================================================================= 作業時間(自動で数える)
// タブが前に出ていて、最後のキー・マウス操作から IDLE_MIN 分以内の間だけ 1 秒ずつ足す。
const IDLE_MIN = 3;
let lastInput = Date.now(), sessionMs = 0;
for (const ev of ["keydown", "mousedown", "mousemove", "wheel", "input"]) addEventListener(ev, () => { lastInput = Date.now(); }, { passive: true, capture: true });
function today() { const d = new Date(); return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`; }
function hms(ms) { const s = Math.floor(ms / 1000); return `${Math.floor(s / 3600)}:${String(Math.floor(s / 60) % 60).padStart(2, "0")}:${String(s % 60).padStart(2, "0")}`; }
function renderWork() {
  const active = document.visibilityState === "visible" && document.hasFocus() && Date.now() - lastInput < IDLE_MIN * 60000;
  const el = $("#workTime");
  el.textContent = `作業 ${hms(state.work.total)}  ・  今日 ${hms(state.work.days[today()] || 0)}`;
  el.classList.toggle("idle", !active);
  el.title = active ? "作業した時間を数えています" : `止まっています(タブが後ろにある/${IDLE_MIN} 分操作がない)`;
  return active;
}
let lastTick = Date.now(), workDirty = 0;
setInterval(() => {
  const now = Date.now(), dt = Math.min(now - lastTick, 5000); // スリープ明けなどの飛びは数えない
  lastTick = now;
  if (!renderWork()) return;
  state.work.total += dt; sessionMs += dt;
  state.work.days[today()] = (state.work.days[today()] || 0) + dt;
  if (++workDirty >= 10) { workDirty = 0; localStorage.setItem(STORE_KEY, JSON.stringify(state)); }
}, 1000);
addEventListener("pagehide", () => localStorage.setItem(STORE_KEY, JSON.stringify(state)));
addEventListener("visibilitychange", () => { if (document.visibilityState === "hidden") localStorage.setItem(STORE_KEY, JSON.stringify(state)); });

if (!BY_ID.has(state.current)) state.current = UNITS[0].id;
renderAll();
renderWork();
$("#saved").textContent = `データ: ${DATA.generated} 作成・${UNITS.length} 項目`;
