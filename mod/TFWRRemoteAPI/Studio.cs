using System.Collections.Generic;
using UnityEngine;

namespace TFWRRemoteAPI
{
    /// <summary>Teaching aids drawn over the farm: live numbers on plants and a trail of visited tiles.</summary>
    internal static class Studio
    {
        public static bool Labels, Trail, HideTimer;

        private static readonly Color[] Palette =
        {
            Hex(0xF5C518), Hex(0x4FC3F7), Hex(0xFF7F6B), Hex(0xA6F07A), Hex(0xC792EA), Hex(0xFFA94D), Hex(0x64E0C6), Hex(0xFF8FC7)
        };
        private static readonly Dictionary<Vector2Int, KeyValuePair<int, int>> Visits = new Dictionary<Vector2Int, KeyValuePair<int, int>>();
        private static readonly Dictionary<int, Vector2Int> Last = new Dictionary<int, Vector2Int>();
        private static Simulation _trailSim;
        private static Texture2D _disc;
        private static GUIStyle _style;
        private static LeaderboardManager _lb;

        private static Color Hex(int v) { return new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f); }

        public static void SetTrail(bool on) { Trail = on; Visits.Clear(); Last.Clear(); }

        public static void Update(MainSim mainSim)
        {
            if (_lb == null) _lb = mainSim.leaderboardManager;
            if (_lb != null && Compat.LeaderboardTimeText != null)
            {
                var t = Compat.LeaderboardTimeText.GetValue(_lb) as Behaviour;
                if (t != null && t.enabled == HideTimer) t.enabled = !HideTimer;
            }
            if (!Trail) return;
            var sim = GameBridge.GetActiveSim(mainSim);
            if (sim == null || sim.farm == null) return;
            if (sim != _trailSim) { _trailSim = sim; Visits.Clear(); Last.Clear(); }
            var drones = sim.farm.drones;
            for (int i = 0; i < drones.Count; i++)
            {
                var d = drones[i];
                if (d == null) { Last.Remove(i); continue; }
                Vector2Int prev;
                if (Last.TryGetValue(i, out prev) && prev == d.pos) continue;
                Last[i] = d.pos;
                KeyValuePair<int, int> v;
                Visits.TryGetValue(d.pos, out v);
                Visits[d.pos] = new KeyValuePair<int, int>(i, v.Value + 1);
            }
        }

        private static bool Project(MainSim m, float x, float y, out Vector2 p)
        {
            Vector3 s = m.mainCamera.WorldToScreenPoint(m.SceneScaler.TransformPoint(new Vector3(-x, y, 0f)));
            p = new Vector2(s.x, Screen.height - s.y);
            return s.z > 0f;
        }

        public static void Draw()
        {
            if (Event.current.type != EventType.Repaint || (!Labels && !Trail)) return;
            var m = MainSim.Inst;
            if (m == null || m.mainCamera == null || GameBridge.IsMenuOpen(m)) return;
            var sim = GameBridge.GetActiveSim(m);
            if (sim == null || sim.farm == null) return;
            var grid = sim.farm.grid;
            int n = grid.WorldSize.x, h = grid.WorldSize.y;
            if (_disc == null) MakeDisc();
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };

            for (int y = h - 1; y >= 0; y--)
            for (int x = 0; x < n; x++)
            {
                Vector2 c, r;
                if (!Project(m, x, y, out c) || !Project(m, x + 1, y, out r)) continue;
                float tile = Mathf.Abs(r.x - c.x);
                KeyValuePair<int, int> v;
                if (Trail && Visits.TryGetValue(new Vector2Int(x, y), out v))
                {
                    Color col = Palette[v.Key % Palette.Length];
                    col.a = v.Value > 1 ? 0.95f : 0.6f;
                    float s = tile * (v.Value > 1 ? 0.42f : 0.32f);
                    GUI.color = col;
                    GUI.DrawTexture(new Rect(c.x - s / 2, c.y - s / 2, s, s), _disc);
                    GUI.color = Color.white;
                }
                if (!Labels) continue;
                var e = grid.CellAt(x, y).entity;
                string text = null;
                Color tc = Color.white;
                var cactus = e as Cactus;
                if (cactus != null && Compat.CactusSize != null)
                {
                    text = Compat.CactusSize.GetValue(cactus).ToString();
                    if (cactus.Harvestable && Compat.CactusIsSorted != null && (bool)Compat.CactusIsSorted.Invoke(cactus, new object[] { false })) tc = Hex(0xA6F07A);
                }
                else if (e is Sunflower && Compat.SunflowerPetals != null)
                {
                    text = Compat.SunflowerPetals.GetValue(e).ToString();
                    tc = Hex(0xFFE27A);
                }
                else if (e is DeadPumpkin) { text = "dead"; tc = Hex(0xFF7F6B); }
                if (text == null) continue;
                Vector2 b;
                Project(m, x, y - 0.27f, out b);
                float w = tile * (text.Length > 2 ? 0.72f : 0.46f), ht = tile * 0.36f;
                var box = new Rect(b.x - w / 2, b.y - ht / 2, w, ht);
                GUI.color = new Color(0.07f, 0.09f, 0.11f, 0.78f);
                GUI.DrawTexture(box, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, GUI.color, 0, ht * 0.35f);
                GUI.color = Color.white;
                _style.fontSize = Mathf.Max(8, Mathf.RoundToInt(tile * (text.Length > 2 ? 0.24f : 0.32f)));
                _style.normal.textColor = tc;
                GUI.Label(new Rect(box.x - 20, box.y - 20, box.width + 40, box.height + 40), text, _style);
            }
        }

        private static void MakeDisc()
        {
            const int S = 64;
            _disc = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
                    _disc.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(31f - d)));
                }
            _disc.Apply();
        }
    }
}
