using System;
using System.Collections.Generic;
using System.Reflection;
using HutongGames.PlayMaker;
using Modding;
using UnityEngine;

namespace FlyRange
{
    [Serializable]
    public class GlobalSettings
    {
        public bool ShowRangeBox = true;
        public bool ShowAnchor = true;
        public bool ShowHitbox = true;
        public bool ShowHud = true;
        public bool ShowEdgeRange = true;
        public bool UseChinese = true;

        public float BoxHalfSize = 1.045f;
        public float LineWidth = 0.07f;
        public float AnchorSize = 0.18f;

        public float MovingR = 0.62f, MovingG = 0.22f, MovingB = 0.95f;
        public float StaticR = 0.55f, StaticG = 0.78f, StaticB = 1.00f;
        public float AnchorR = 1.00f, AnchorG = 0.85f, AnchorB = 0.30f;
        public float HitboxR = 1.00f, HitboxG = 0.28f, HitboxB = 0.28f;
        // 边缘范围（碰撞箱外缘能到达的最远处）
        public float EdgeR = 1.00f, EdgeG = 0.62f, EdgeB = 0.20f;

        public float MoveThreshold = 0.06f;
        public float NetMoveThreshold = 0.20f;
        public string ToggleKeyHitboxAnchor = "F7";
        public string ToggleKeyRange = "F8";
        public string ToggleKeyHud = "F6";
        public string ToggleKeyEdge = "F9";
    }

    public class FlyRange : Mod, IGlobalSettings<GlobalSettings>, IMenuMod
    {
        public override string GetVersion() { return "1.0.6"; }

        internal static GlobalSettings GS = new GlobalSettings();
        public void OnLoadGlobal(GlobalSettings s) { if (s != null) GS = s; }
        public GlobalSettings OnSaveGlobal() { return GS; }

        internal static FlyRange Instance;

        private class Marks
        {
            public LineRenderer Range;
            public LineRenderer Anchor;
            public LineRenderer Hitbox;
            public LineRenderer Edge;
        }

        private GameObject _root;
        private GameObject _hudGo;
        private readonly Dictionary<string, Vector3> _anchor = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, Marks> _marks = new Dictionary<string, Marks>();
        private readonly Dictionary<string, Vector3> _last = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, float> _speed = new Dictionary<string, float>();
        private readonly Dictionary<string, Vector3> _refPos = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, float> _refTime = new Dictionary<string, float>();
        private KeyCode _keyHA = KeyCode.F7;
        private KeyCode _keyRange = KeyCode.F8;
        private KeyCode _keyHud = KeyCode.F6;
        private KeyCode _keyEdge = KeyCode.F9;
        private bool _wasDownHA, _wasDownRange, _wasDownHud, _wasDownEdge;
        private bool _showHA = true;
        private bool _showRange = true;
        private bool _showHud = true;
        private bool _showEdge = true;
        private float _t;
        private string _scene = "";

        private int _countMoving, _countStatic;
        private float _avgSpeed;
        private string _sceneLabel = "";

        private static Font _cnFont;
        internal static Font CnFont()
        {
            if (_cnFont == null)
            {
                try
                {
                    _cnFont = Font.CreateDynamicFontFromOSFont(
                        new string[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial Unicode MS" }, 14);
                }
                catch { }
            }
            return _cnFont;
        }

        public FlyRange() { Instance = this; }

        public override void Initialize()
        {
            _root = new GameObject("FlyRangeRoot");
            UnityEngine.Object.DontDestroyOnLoad(_root);

            _hudGo = new GameObject("FlyRangeHud");
            UnityEngine.Object.DontDestroyOnLoad(_hudGo);
            _hudGo.AddComponent<HudDrawer>();

            ParseKeys();
            ModHooks.HeroUpdateHook += OnUpdate;
            LogInfo("FlyRange 1.0.6 | keys: hud=" + _keyHud + " ha=" + _keyHA + " range=" + _keyRange + " edge=" + _keyEdge);
        }

        private void ParseKeys()
        {
            try { _keyHA = (KeyCode)Enum.Parse(typeof(KeyCode), GS.ToggleKeyHitboxAnchor, true); } catch { _keyHA = KeyCode.F7; }
            try { _keyRange = (KeyCode)Enum.Parse(typeof(KeyCode), GS.ToggleKeyRange, true); } catch { _keyRange = KeyCode.F8; }
            try { _keyHud = (KeyCode)Enum.Parse(typeof(KeyCode), GS.ToggleKeyHud, true); } catch { _keyHud = KeyCode.F6; }
            try { _keyEdge = (KeyCode)Enum.Parse(typeof(KeyCode), GS.ToggleKeyEdge, true); } catch { _keyEdge = KeyCode.F9; }
        }

        private static Type _hcType;
        private static PropertyInfo _hcInstance;
        private static bool _heroProbed;

        internal static bool HeroAlive()
        {
            if (!_heroProbed)
            {
                _heroProbed = true;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { _hcType = asm.GetType("HeroController", false); } catch { }
                    if (_hcType != null) break;
                }
                if (_hcType != null)
                    _hcInstance = _hcType.GetProperty("instance",
                        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            }
            if (_hcInstance == null) return true;
            try { return _hcInstance.GetValue(null, null) != null; }
            catch { return true; }
        }

        private void LogInfo(string msg)
        {
            try { Modding.Logger.Log("[FlyRange] " + msg); } catch { }
        }

        private void OnUpdate()
        {

            float now = Time.time;
            if (now - _t < 0.35f) return;
            float dt = Mathf.Max(now - _t, 0.01f);
            _t = now;

            if (_root == null) return;

            GameManager gm = GameManager.instance;
            if (gm == null) { ClearStats(); return; }

            if (!HeroAlive())
            {
                // 主菜单 / 角色未生成：清掉统计，避免 HUD 显示上一局的数字
                ClearStats();
                ClearAll();
                _scene = "";
                return;
            }

            string scene = "?";
            try { scene = gm.GetSceneNameString(); } catch { }

            bool palace = scene != null && scene.IndexOf("White_Palace", StringComparison.OrdinalIgnoreCase) >= 0;
            if (scene != _scene)
            {
                _scene = scene;
                ClearAll();
            }
            _sceneLabel = scene;

            _dirty = false;
            if (!palace)
            {
                _countMoving = 0;
                _countStatic = 0;
                _avgSpeed = 0f;
                return;
            }

            GameObject[] objs;
            try { objs = UnityEngine.Object.FindObjectsOfType<GameObject>(); }
            catch { return; }

            int moving = 0, still = 0, speedCnt = 0;
            float speedSum = 0f;

            for (int i = 0; i < objs.Length; i++)
            {
                GameObject go = objs[i];
                if (go == null) continue;
                string n = go.name;
                if (n == null || n.IndexOf("White Palace Fly", StringComparison.Ordinal) != 0) continue;

                // 已被击破的傀儡位置会大幅变化（击飞/下落/死亡动画），
                // 速度算法会把它误判成「在移动」，所以直接排除
                HealthManager hm = go.GetComponent<HealthManager>();
                if (hm != null && (hm.isDead || hm.hp <= 0)) continue;

                Vector3 p = go.transform.position;
                if (!_anchor.ContainsKey(n)) _anchor[n] = AnchorOf(go, p);

                if (_last.ContainsKey(n))
                {
                    float d = (p - _last[n]).magnitude;
                    float prev = _speed.ContainsKey(n) ? _speed[n] : 0f;
                    _speed[n] = Mathf.Max(prev * 0.9f, d / dt);
                }
                _last[n] = p;

                float spd = _speed.ContainsKey(n) ? _speed[n] : 0f;

                // 静止傀儡有微小抖动（瞬时速度 0.02 以下），移动傀儡约 0.16。
                // 单看任一指标都会误判，这里要求「瞬时速度」或「净位移」至少一个明显超阈值。
                if (!_refPos.ContainsKey(n) || Time.time - _refTime[n] >= 1f)
                {
                    _refPos[n] = p;
                    _refTime[n] = Time.time;
                }
                float netMove = (p - _refPos[n]).magnitude;

                // 优先用 FSM 的 Stationary（True = 站桩不动）；读不到才退回速度判断
                bool? stat = ReadStationary(go);
                bool moves = stat.HasValue
                    ? !stat.Value
                    : (spd > GS.MoveThreshold || netMove > GS.NetMoveThreshold);
                if (moves) { moving++; speedSum += spd; speedCnt++; }
                else still++;

                Marks m;
                if (!_marks.TryGetValue(n, out m) || m == null || m.Range == null)
                {
                    m = CreateMarks(n);
                    _marks[n] = m;
                }

                Color body = moves
                    ? new Color(GS.MovingR, GS.MovingG, GS.MovingB, 1f)
                    : new Color(GS.StaticR, GS.StaticG, GS.StaticB, 1f);

                bool rangeOn = GS.ShowRangeBox && _showRange;
                m.Range.enabled = rangeOn;
                if (rangeOn) DrawRect(m.Range, _anchor[n], GS.BoxHalfSize, GS.BoxHalfSize, body);

                bool anchorOn = GS.ShowAnchor && _showHA;
                m.Anchor.enabled = anchorOn;
                if (anchorOn)
                    DrawRect(m.Anchor, _anchor[n], GS.AnchorSize, GS.AnchorSize,
                             new Color(GS.AnchorR, GS.AnchorG, GS.AnchorB, 1f));

                // 边缘范围：中心范围再外扩半个碰撞箱，只对会动的傀儡有意义
                bool edgeOn = GS.ShowEdgeRange && _showEdge && moves;
                if (m.Edge != null)
                {
                    m.Edge.enabled = edgeOn;
                    if (edgeOn)
                    {
                        Vector2 esz, eoff;
                        bool edgeLocal;
                        if (TryGetCollider(go, out esz, out eoff, out edgeLocal))
                        {
                            Vector3 esc = go.transform.lossyScale;
                            float ehw = GS.BoxHalfSize + esz.x * Mathf.Abs(esc.x) * 0.5f;
                            float ehh = GS.BoxHalfSize + esz.y * Mathf.Abs(esc.y) * 0.5f;
                            DrawRect(m.Edge, _anchor[n], ehw, ehh,
                                     new Color(GS.EdgeR, GS.EdgeG, GS.EdgeB, 1f));
                        }
                        else m.Edge.enabled = false;
                    }
                }

                bool hitOn = GS.ShowHitbox && _showHA;
                m.Hitbox.enabled = hitOn;
                if (hitOn)
                {
                    Vector2 size, off;
                    bool isLocalOffset;
                    if (TryGetCollider(go, out size, out off, out isLocalOffset))
                    {
                        Vector3 sc = go.transform.lossyScale;
                        float w = size.x * Mathf.Abs(sc.x) * 0.5f;
                        float h = size.y * Mathf.Abs(sc.y) * 0.5f;
                        // BoxCollider2D.offset 是局部坐标，要乘缩放；
                        // Collider2D.bounds 算出的偏移已经是世界坐标，不能再乘
                        Vector3 c = isLocalOffset
                            ? go.transform.position + new Vector3(off.x * sc.x, off.y * sc.y, 0f)
                            : go.transform.position + new Vector3(off.x, off.y, 0f);
                        DrawRect(m.Hitbox, c, w, h,
                                 new Color(GS.HitboxR, GS.HitboxG, GS.HitboxB, 1f));
                    }
                    else m.Hitbox.enabled = false;
                }
            }

            _countMoving = moving;
            _countStatic = still;
            _avgSpeed = speedCnt > 0 ? speedSum / speedCnt : 0f;
        }

        private void ClearStats()
        {
            _countMoving = 0;
            _countStatic = 0;
            _avgSpeed = 0f;
            _sceneLabel = "";
        }

        internal void HandleToggle()
        {
            bool dHA = false, dRange = false, dHud = false, dEdge = false;
            try
            {
                dHA = Input.GetKeyDown(_keyHA);
                dRange = Input.GetKeyDown(_keyRange);
                dHud = Input.GetKeyDown(_keyHud);
                dEdge = Input.GetKeyDown(_keyEdge);
            }
            catch { return; }

            if (dHA && !_wasDownHA)
            {
                _showHA = !_showHA;
                LogInfo("hitbox+anchor " + (_showHA ? "ON" : "OFF"));
            }
            _wasDownHA = dHA;

            if (dRange && !_wasDownRange)
            {
                _showRange = !_showRange;
                LogInfo("range " + (_showRange ? "ON" : "OFF"));
            }
            _wasDownRange = dRange;

            if (dHud && !_wasDownHud)
            {
                _showHud = !_showHud;
                LogInfo("hud " + (_showHud ? "ON" : "OFF") + " (key=" + _keyHud + ")");
            }
            _wasDownHud = dHud;

            if (dEdge && !_wasDownEdge)
            {
                _showEdge = !_showEdge;
                LogInfo("edge range " + (_showEdge ? "ON" : "OFF") + " (key=" + _keyEdge + ")");
            }
            _wasDownEdge = dEdge;

        }

        private Vector3 AnchorOf(GameObject go, Vector3 fallback)
        {
            try
            {
                PlayMakerFSM fsm = go.GetComponent<PlayMakerFSM>();
                if (fsm != null && fsm.FsmVariables != null)
                {
                    var v = fsm.FsmVariables.GetFsmVector3("Start Pos");
                    if (v != null && v.Value != Vector3.zero) return v.Value;
                }
            }
            catch { }
            return fallback;
        }

        // 傀儡的 FSM「Control」里有个 Stationary 布尔，就是它是否会游荡。
        // 这是静态属性，直接读比用速度推算可靠得多。
        private static bool? ReadStationary(GameObject go)
        {
            try
            {
                PlayMakerFSM[] fsms = go.GetComponents<PlayMakerFSM>();
                for (int i = 0; i < fsms.Length; i++)
                {
                    PlayMakerFSM fsm = fsms[i];
                    if (fsm == null || fsm.FsmVariables == null) continue;
                    FsmBool v = fsm.FsmVariables.GetFsmBool("Stationary");
                    if (v != null) return v.Value;
                }
            }
            catch { }
            return null;
        }

        private bool TryGetCollider(GameObject go, out Vector2 size, out Vector2 off, out bool localOffset)
        {
            size = Vector2.zero;
            off = Vector2.zero;
            localOffset = true;
            try
            {
                BoxCollider2D bc = go.GetComponent<BoxCollider2D>();
                if (bc != null)
                {
                    size = bc.size;
                    off = bc.offset;
                    return true;
                }
                Collider2D any = go.GetComponent<Collider2D>();
                if (any != null)
                {
                    Bounds b = any.bounds;
                    size = new Vector2(b.size.x, b.size.y);
                    off = new Vector2(b.center.x - go.transform.position.x,
                                      b.center.y - go.transform.position.y);
                    localOffset = false;   // bounds 得到的是世界偏移
                    return true;
                }
            }
            catch { }
            return false;
        }

        private Marks CreateMarks(string key)
        {
            Marks m = new Marks();
            m.Range = MakeLine("range_" + key);
            m.Anchor = MakeLine("anchor_" + key);
            m.Hitbox = MakeLine("hitbox_" + key);
            m.Edge = MakeLine("edge_" + key);
            return m;
        }

        private LineRenderer MakeLine(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 5;
            lr.loop = false;
            lr.numCornerVertices = 2;
            lr.startWidth = GS.LineWidth;
            lr.endWidth = GS.LineWidth;
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh != null) lr.material = new Material(sh);
            lr.sortingOrder = 32000;
            try { lr.sortingLayerName = "Default"; } catch { }
            return lr;
        }

        private void DrawRect(LineRenderer lr, Vector3 c, float hw, float hh, Color col)
        {
            lr.startColor = col;
            lr.endColor = col;
            lr.startWidth = GS.LineWidth;
            lr.endWidth = GS.LineWidth;
            float z = c.z - 0.5f;
            lr.SetPosition(0, new Vector3(c.x - hw, c.y - hh, z));
            lr.SetPosition(1, new Vector3(c.x + hw, c.y - hh, z));
            lr.SetPosition(2, new Vector3(c.x + hw, c.y + hh, z));
            lr.SetPosition(3, new Vector3(c.x - hw, c.y + hh, z));
            lr.SetPosition(4, new Vector3(c.x - hw, c.y - hh, z));
        }

        private bool _dirty;

        internal void ClearIfDirty()
        {
            if (_marks.Count == 0 && _anchor.Count == 0) return;
            ClearAll();
            ClearStats();
            _scene = "";
            if (!_dirty) { _dirty = true; LogInfo("cleared (left gameplay)"); }
        }

        internal void ClearAll()
        {
            foreach (KeyValuePair<string, Marks> kv in _marks)
            {
                DestroyLine(kv.Value.Range);
                DestroyLine(kv.Value.Anchor);
                DestroyLine(kv.Value.Hitbox);
                DestroyLine(kv.Value.Edge);
            }
            _marks.Clear();
            _anchor.Clear();
            _last.Clear();
            _speed.Clear();
            _refPos.Clear();
            _refTime.Clear();
        }

        private void DestroyLine(LineRenderer lr)
        {
            if (lr == null) return;
            // Material 是 new 出来的，不随 GameObject 销毁，必须手动释放
            try
            {
                if (lr.material != null) UnityEngine.Object.Destroy(lr.material);
            }
            catch { }
            UnityEngine.Object.Destroy(lr.gameObject);
        }

        private class HudDrawer : MonoBehaviour
        {
            private void Update()
            {
                FlyRange mod = FlyRange.Instance;
                if (mod == null) return;

                // 按键放在 MonoBehaviour.Update：每帧一次，不受 OnGUI 多趟调用影响
                mod.HandleToggle();

                // 离开游戏（回主菜单 / 过场）时清掉残留标记：
                // HeroUpdateHook 在这些状态下不触发，必须在 Update 里兜底
                if (!FlyRange.HeroAlive())
                {
                    mod.ClearIfDirty();
                    return;
                }

            }

            private void OnGUI()
            {
                FlyRange mod = FlyRange.Instance;
                if (mod == null) return;

                if (!FlyRange.HeroAlive()) return;

                // 总开关：面板隐藏时不画任何东西
                if (!mod._showHud || !GS.ShowHud) return;

                // 注意：不要写 GUI.skin.font = cn，那会改掉全局 GUI 字体，影响其他 mod。
                // 只给下面这几个 GUIStyle 单独指定字体即可。
                Font cn = FlyRange.CnFont();

                GUIStyle box = new GUIStyle(GUI.skin.box);
                if (cn != null) box.font = cn;
                GUIStyle title = new GUIStyle(GUI.skin.label);
                GUIStyle line = new GUIStyle(GUI.skin.label);
                title.fontSize = 18;
                title.fontStyle = FontStyle.Bold;
                title.normal.textColor = new Color(0.62f, 0.80f, 1f);
                line.fontSize = 14;
                line.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
                if (cn != null) { title.font = cn; line.font = cn; }

                bool zh = GS.UseChinese;
                string sScene = (zh ? "场景：" : "scene: ") + (mod._sceneLabel ?? "?");
                string sCount = zh
                    ? ("总数 " + (mod._countMoving + mod._countStatic)
                       + "    移动 " + mod._countMoving
                       + "    静止 " + mod._countStatic)
                    : ("total " + (mod._countMoving + mod._countStatic)
                       + "    moving " + mod._countMoving
                       + "    stationary " + mod._countStatic);
                string sSpeed = zh
                    ? ("平均速度 " + mod._avgSpeed.ToString("F2") + " 单位/秒")
                    : ("avg speed " + mod._avgSpeed.ToString("F2") + " units/s");
                string sNone = zh
                    ? "当前场景没有傀儡（白宫以外不扫描）"
                    : "no flies in this scene (only scans White Palace)";
                string sKeys = zh
                    ? "F6 HUD    F7 碰撞箱    F8 范围框    F9 边缘范围"
                    : "F6 HUD    F7 hitbox    F8 range    F9 edge range";
                string sTitle = zh ? "白宫傀儡标记" : "WHITE PALACE FLIES";
                string onTxt = zh ? "开" : "on";
                string offTxt = zh ? "关" : "off";

                float needW = 0f;
                needW = Mathf.Max(needW, title.CalcSize(new GUIContent(sTitle)).x);
                needW = Mathf.Max(needW, line.CalcSize(new GUIContent(sScene)).x);
                needW = Mathf.Max(needW, line.CalcSize(new GUIContent(sCount)).x);
                needW = Mathf.Max(needW, line.CalcSize(new GUIContent(sSpeed)).x);
                needW = Mathf.Max(needW, line.CalcSize(new GUIContent(sNone)).x);
                needW = Mathf.Max(needW, line.CalcSize(new GUIContent(sKeys)).x);

                float w = 900f;
                float h = 220f;

                GUI.Box(new Rect(14f, 14f, w, h), GUIContent.none, box);
                GUI.Label(new Rect(26f, 18f, w - 20f, 34f), sTitle, title);

                bool hasFlies = mod._countMoving + mod._countStatic > 0;
                if (hasFlies)
                {
                    GUI.Label(new Rect(26f, 56f, w - 20f, 26f), sScene, line);
                    GUI.Label(new Rect(26f, 82f, w - 20f, 26f), sCount, line);
                    GUI.Label(new Rect(26f, 108f, w - 20f, 26f), sSpeed, line);
                }
                else
                {
                    GUI.Label(new Rect(26f, 56f, w - 20f, 26f), sNone, line);
                }

                string on = "<color=#6ee7a0>" + onTxt + "</color>";
                string off = "<color=#8a8a8a>" + offTxt + "</color>";
                GUI.Label(new Rect(26f, 140f, w - 20f, 26f),
                    (zh ? "范围框 " : "range ")
                    + (mod._showRange ? onTxt : offTxt)
                    + (zh ? "   边缘 " : "   edge ")
                    + (mod._showEdge ? onTxt : offTxt)
                    + (zh ? "   出生点 " : "   anchor ")
                    + (mod._showHA ? onTxt : offTxt)
                    + (zh ? "   碰撞箱 " : "   hitbox ")
                    + (mod._showHA ? onTxt : offTxt), line);
                GUI.Label(new Rect(26f, 168f, w - 20f, 26f), sKeys, line);
            }
        }

        public bool ToggleButtonInsideMenu { get { return false; } }

        public List<IMenuMod.MenuEntry> GetMenuData(IMenuMod.MenuEntry? toggleButtonEntry)
        {
            List<IMenuMod.MenuEntry> list = new List<IMenuMod.MenuEntry>();

            list.Add(new IMenuMod.MenuEntry
            {
                Name = "Language / 语言",
                Values = new string[] { "中文", "English" },
                Description = "HUD language / HUD 显示语言",
                Saver = delegate (int i) { GS.UseChinese = i == 0; },
                Loader = delegate { return GS.UseChinese ? 0 : 1; },
            });

            list.Add(new IMenuMod.MenuEntry
            {
                Name = "Range box",
                Values = new string[] { "off", "on" },
                Description = "Birth point +/- 1.045 box",
                Saver = delegate (int i) { GS.ShowRangeBox = i == 1; },
                Loader = delegate { return GS.ShowRangeBox ? 1 : 0; },
            });

            list.Add(new IMenuMod.MenuEntry
            {
                Name = "Anchor dot",
                Values = new string[] { "off", "on" },
                Description = "Mark the birth point",
                Saver = delegate (int i) { GS.ShowAnchor = i == 1; },
                Loader = delegate { return GS.ShowAnchor ? 1 : 0; },
            });

            list.Add(new IMenuMod.MenuEntry
            {
                Name = "Hitbox",
                Values = new string[] { "off", "on" },
                Description = "Draw the collider outline",
                Saver = delegate (int i) { GS.ShowHitbox = i == 1; },
                Loader = delegate { return GS.ShowHitbox ? 1 : 0; },
            });

            list.Add(new IMenuMod.MenuEntry
            {
                Name = "Screen stats",
                Values = new string[] { "off", "on" },
                Description = "Count and average speed panel",
                Saver = delegate (int i) { GS.ShowHud = i == 1; },
                Loader = delegate { return GS.ShowHud ? 1 : 0; },
            });

            float[] sizes = new float[] { 0.8f, 0.9f, 1.0f, 1.045f, 1.2f, 1.4f };
            list.Add(new IMenuMod.MenuEntry
            {
                Name = "Box size",
                Values = new string[] { "0.8", "0.9", "1.0", "1.045", "1.2", "1.4" },
                Description = "Half side length of the range box",
                Saver = delegate (int i) { GS.BoxHalfSize = sizes[i]; },
                Loader = delegate
                {
                    int best = 0;
                    for (int i = 1; i < sizes.Length; i++)
                        if (Mathf.Abs(sizes[i] - GS.BoxHalfSize) < Mathf.Abs(sizes[best] - GS.BoxHalfSize)) best = i;
                    return best;
                },
            });

            float[] widths = new float[] { 0.03f, 0.05f, 0.07f, 0.10f, 0.14f };
            list.Add(new IMenuMod.MenuEntry
            {
                Name = "Line width",
                Values = new string[] { "0.03", "0.05", "0.07", "0.10", "0.14" },
                Description = "Outline thickness",
                Saver = delegate (int i) { GS.LineWidth = widths[i]; },
                Loader = delegate
                {
                    int best = 0;
                    for (int i = 1; i < widths.Length; i++)
                        if (Mathf.Abs(widths[i] - GS.LineWidth) < Mathf.Abs(widths[best] - GS.LineWidth)) best = i;
                    return best;
                },
            });

            return list;
        }

        public void OnExitMenu() { }
    }
}
