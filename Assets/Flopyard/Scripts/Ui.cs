using System;
using System.Collections.Generic;
using UnityEngine;

namespace Flopyard
{
    // The menus. Unity draws them, but presses come from Pointers, so both input systems and pinching behave the same.
    // All sizes are for a 390 wide phone and get scaled.
    public class Ui
    {
        struct Button { public Rect Box; public Action Act; public bool Scrolls; public string Key; }

        static readonly Color Bg = new Color(0.08f, 0.086f, 0.086f, 0.9f), Solid = new Color(0.098f, 0.106f, 0.106f), Cell = new Color(0.149f, 0.161f, 0.161f), Text = new Color(0.84f, 0.84f, 0.81f), Dim = new Color(0.6f, 0.62f, 0.595f), Mark = new Color(0.85f, 0.71f, 0.13f), Red = new Color(0.7f, 0.21f, 0.17f);
        static readonly string[][] Tools =
        {
            new[] { "grab", "Grab", "Drag anything. Let go mid-swing to throw it." }, new[] { "pan", "Camera", "Drag to look around. Pinch or scroll to zoom." }, new[] { "punch", "Punch", "Tap next to something to knock it away." },
            new[] { "blast", "Blast", "Tap for an instant explosion." }, new[] { "fire", "Fire", "Hold to set things alight. Metal and stone do not burn." }, new[] { "cut", "Cut", "Swipe across limbs, ropes or welds." },
            new[] { "weld", "Weld", "Tap two things to stick them together." }, new[] { "tie", "Tie rope", "Tap two things to tie a rope between them." }, new[] { "pin", "Pin", "Tap something to fix it in the air. Tap again to free it." },
            new[] { "fan", "Fan", "Hold to blow things away from your finger." }, new[] { "magnet", "Magnet", "Hold to pull everything in." }, new[] { "erase", "Erase", "Tap or drag over things to remove them." },
            new[] { "heal", "Heal", "Hold on a character to close wounds and bring them back." },
            new[] { "p-crescent", "Crescent", "Spirit Art. Swipe to send a flying slash that way." }, new[] { "p-well", "Hollow star", "Spirit Art. Hold to pull everything in, let go and it bursts." }, new[] { "p-bolt", "Skyfall bolt", "Spirit Art. Tap to call down lightning." },
            new[] { "p-quake", "Heel stomp", "Spirit Art. Tap and the floor throws everything up." }, new[] { "p-still", "Stillness", "Spirit Art. Hold and nothing inside the circle can move." }, new[] { "p-ember", "Ember rain", "Spirit Art. Tap to drop burning bombs from above." },
            new[] { "team1", "Red team", "Tap characters to put them on Red." }, new[] { "team2", "Blue team", "Tap characters to put them on Blue." }, new[] { "team3", "Green team", "Tap characters to put them on Green." }, new[] { "team4", "Yellow team", "Tap characters to put them on Yellow." }, new[] { "team0", "No team", "Tap characters to take them out of the fight." }
        };
        static readonly string[][] Tabs = { new[] { "pals", "People" }, new[] { "things", "Objects" }, new[] { "weapons", "Weapons" }, new[] { "boom", "Bombs" }, new[] { "build", "Walls" } };

        readonly Yard yard; readonly List<Button> buttons = new List<Button>();
        readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
        string page = "", tab = "pals", note = ""; float noteT, scroll, content, askT;
        int pressId = int.MinValue; Vector2 pressAt, pressNow; float pressScroll; bool moved; Rect sheet, clip; bool inSheet;
        readonly Dictionary<int, string> keys = new Dictionary<int, string>();
        public bool Held(string key) { return keys.ContainsValue(key); }

        public Ui(Yard y) { yard = y; }
        public float Scale { get { return Mathf.Max(0.5f, Mathf.Min(Screen.width / 390f, Screen.height / 620f)); } }
        float W { get { return Screen.width / Scale; } }
        float H { get { return Screen.height / Scale; } }
        float TopPad { get { return (Screen.height - Screen.safeArea.yMax) / Scale; } }
        float BottomPad { get { return Screen.safeArea.yMin / Scale; } }
        bool Open { get { return page != ""; } }
        public void Note(string t) { note = t; noteT = Time.unscaledTime + 3.2f; }
        Vector2 ToUi(Vector2 screen) { return new Vector2(screen.x / Scale, (Screen.height - screen.y) / Scale); }

        // ---- presses ----
        // Returns true when the press belongs to a menu, so the hall never sees it.
        public bool Press(int id, Vector2 screen)
        {
            Vector2 p = ToUi(screen);
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                Button b = buttons[i]; if (!b.Box.Contains(p) || (b.Scrolls && !clip.Contains(p))) continue;
                if (b.Key != null) { keys[id] = b.Key; if (b.Act != null) b.Act(); return true; }
                break;
            }
            bool bars = p.y < TopPad + 52f || p.y > H - BottomPad - 64f || (yard.Selected != null && !Open && p.y > H - BottomPad - 118f);
            if (!bars && !Open) return false;
            pressId = id; pressAt = pressNow = p; pressScroll = scroll; moved = false; inSheet = Open && sheet.Contains(p); return true;
        }
        public void Drag(int id, Vector2 screen)
        {
            if (id != pressId) return;
            pressNow = ToUi(screen); if (Vector2.Distance(pressNow, pressAt) > 10f) moved = true;
            if (moved && inSheet) scroll = Mathf.Clamp(pressScroll + pressAt.y - pressNow.y, 0f, Mathf.Max(0f, content - clip.height));
        }
        public void Release(int id)
        {
            if (keys.Remove(id)) return;
            if (id != pressId) return;
            pressId = int.MinValue; if (moved) return;
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                Button b = buttons[i]; if (b.Key != null || !b.Box.Contains(pressAt) || (b.Scrolls && !clip.Contains(pressAt))) continue;
                b.Act(); return;
            }
            if (Open && !inSheet) page = "";
        }

        // ---- drawing ----
        GUIStyle Style(int size, bool bold, TextAnchor anchor, bool wrap)
        {
            int key = size * 100 + (int)anchor * 4 + (bold ? 2 : 0) + (wrap ? 1 : 0); GUIStyle s;
            if (!styles.TryGetValue(key, out s)) { s = new GUIStyle { font = GUI.skin.font, fontSize = size, alignment = anchor, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, wordWrap = wrap, clipping = TextClipping.Clip }; s.normal.textColor = Color.white; styles[key] = s; }
            return s;
        }
        void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
        void Say(Rect r, string t, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, bool bold = false, bool wrap = false) { GUI.color = c; GUI.Label(r, t, Style(size, bold, a, wrap)); GUI.color = Color.white; }
        void Add(Rect r, Action act, bool scrolls = false, string key = null) { buttons.Add(new Button { Box = r, Act = act, Scrolls = scrolls, Key = key }); }

        public void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f)); buttons.Clear();
            Top(); if (!Open) Message(); if (Open) Sheet(); else { if (yard.Selected != null) ActionBar(); if (yard.Driving != null) DrivePad(); Score(); } Dock();
        }

        void Top()
        {
            Fill(new Rect(0, 0, W, TopPad + 52f), Bg); bool ask = Time.unscaledTime < askT;
            string[] names = { "Undo", yard.Paused ? "Play" : "Pause", yard.Speed >= 1f ? "1x" : yard.Speed >= 0.5f ? "1/2" : "1/5", ask ? "Sure?" : "Clear", "Home", "Menu" };
            Action[] acts = { yard.Undo, () => { yard.Paused = !yard.Paused; yard.SetSpeed(); }, () => { yard.Speed = yard.Speed >= 1f ? 0.5f : yard.Speed >= 0.5f ? 0.2f : 1f; yard.SetSpeed(); }, () => { if (Time.unscaledTime < askT) { askT = 0f; yard.Clear(); } else askT = Time.unscaledTime + 2.2f; }, yard.GoHome, () => Toggle("menu") };
            float w = W / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                Rect r = new Rect(i * w, TopPad, w, 52f); bool on = (i == 1 && yard.Paused) || (i == 2 && yard.Speed < 1f) || (i == 5 && page == "menu");
                if (i == 3 && ask) Fill(r, Red); Say(r, names[i], 15, on ? Mark : Text, TextAnchor.MiddleCenter, on); Add(r, acts[i]);
            }
        }

        void Message()
        {
            string t;
            if (Time.unscaledTime < noteT) t = note;
            else if (string.IsNullOrEmpty(yard.Tool)) t = "Placing: " + NameOf(yard.Item) + ". Tap to place, hold to carry.";
            else { t = ""; foreach (string[] q in Tools) if (q[0] == yard.Tool) t = q[1] + ". " + q[2]; }
            Rect r = new Rect(12f, TopPad + 58f, W - 24f, 44f); Say(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), t, 15, new Color(0, 0, 0, 0.8f), TextAnchor.UpperLeft, false, true); Say(r, t, 15, Color.white, TextAnchor.UpperLeft, false, true);
        }

        string NameOf(string id) { CharacterRow c; ItemRow i; return yard.Art.Characters.TryGetValue(id, out c) ? c.name : yard.Art.Items.TryGetValue(id, out i) ? i.name : id; }
        string IconOf(string id) { return yard.Art.Characters.ContainsKey(id) ? id + "/head-a/" : "item/" + id; }

        void ActionBar()
        {
            float y = H - BottomPad - 118f; Fill(new Rect(0, y, W, 54f), Bg); string use = yard.UseLabel(); float right = W;
            if (use != null) { Rect u = new Rect(W - 104f, y, 104f, 54f); Fill(u, Held("use") ? Color.Lerp(Red, Color.white, 0.3f) : Red); Say(u, use, 18, Color.white, TextAnchor.MiddleCenter, true); Add(u, yard.UseDown, false, "use"); right -= 104f; }
            Rect d = new Rect(right - 62f, y, 62f, 54f); Say(d, "Delete", 13, Text); Add(d, () => { if (yard.Selected != null) yard.Remove(yard.Selected); }); right -= 62f;
            if (yard.Selected is Thing) { Rect t = new Rect(right - 62f, y, 62f, 54f); Say(t, "Rotate", 13, Text); Add(t, yard.Turn); right -= 62f; }
            string status = yard.SelectedStatus();
            Say(new Rect(12f, y + 7f, right - 14f, 20f), yard.SelectedName(), 15, Color.white, TextAnchor.MiddleLeft, true); Say(new Rect(12f, y + 26f, right - 14f, 22f), status, 12, Dim, TextAnchor.UpperLeft);
        }

        void DrivePad()
        {
            float y = H - BottomPad - (yard.Selected != null ? 118f : 64f) - 72f, w = (W - 24f) / 4f; string[] ids = { "left", "right", "jump", "leave" }, names = { "Left", "Right", "Jump", "Leave" };
            for (int i = 0; i < 4; i++)
            {
                Rect r = new Rect(6f + i * (w + 4f), y, w, 66f); bool on = Held(ids[i]); Fill(r, on ? Text : Bg); Say(r, names[i], 17, on ? Color.black : Text, TextAnchor.MiddleCenter, true);
                if (i == 3) Add(r, () => { yard.Driving = null; }, false, "leave"); else Add(r, null, false, ids[i]);
            }
        }
        void Score()
        {
            float x = 12f; int sides = 0, alive = 0, last = 0; int[] seen = new int[5]; foreach (Ragdoll d in yard.Dolls) if (d != null) seen[d.Team]++;
            for (int t = 1; t <= 4; t++)
            {
                if (seen[t] == 0) continue;
                int n = yard.Count(t); sides++; if (n > 0) { alive++; last = t; }
                Rect r = new Rect(x, TopPad + 102f, 78f, 26f); Fill(r, Bg); Fill(new Rect(r.x, r.y, 4f, r.height), Fighter.Colors[t]); Say(r, Fighter.Names[t] + " " + n, 14, Color.white, TextAnchor.MiddleCenter, true); x += 82f;
            }
            if (sides > 1 && alive == 1) { Rect r = new Rect(12f, TopPad + 132f, 160f, 30f); Fill(r, Fighter.Colors[last]); Say(r, Fighter.Names[last] + " wins", 16, Color.black, TextAnchor.MiddleCenter, true); }
        }

        void Dock()
        {
            float y = H - BottomPad - 64f, w = W / 5f; Fill(new Rect(0, y, W, 64f + BottomPad), new Color(0.082f, 0.09f, 0.09f)); string tool = "Tools"; bool other = yard.Tool != "" && yard.Tool != "grab"; if (other) foreach (string[] q in Tools) if (q[0] == yard.Tool) tool = q[1];
            string[] names = { "Items", NameOf(yard.Item), "Grab", tool, "Play" }; bool[] on = { page == "items", !Open && yard.Tool == "", !Open && yard.Tool == "grab", Open ? page == "tools" : other, page == "maps" };
            Action[] acts = { () => Toggle("items"), () => { page = ""; yard.Choose(null, ""); }, () => { page = ""; yard.Choose(null, "grab"); }, () => Toggle("tools"), () => Toggle("maps") };
            for (int i = 0; i < 5; i++)
            {
                Rect r = new Rect(i * w, y, w, 64f); if (on[i]) { Fill(r, Cell); Fill(new Rect(r.x, r.y, r.width, 3f), Mark); }
                if (i == 1) { yard.Art.DrawIcon(new Rect(r.x + 8f, r.y + 7f, r.width - 16f, 32f), IconOf(yard.Item)); Say(new Rect(r.x + 2f, r.y + 40f, r.width - 4f, 18f), names[i], 12, Color.white); }
                else Say(r, names[i], 16, on[i] ? Color.white : Text, TextAnchor.MiddleCenter, on[i]);
                Add(r, acts[i]);
            }
        }
        void Toggle(string p) { page = page == p ? "" : p; scroll = 0f; }

        void Sheet()
        {
            float bottom = H - BottomPad - 64f, h = Mathf.Min(bottom * 0.72f, 600f), head = page == "items" ? 44f : 0f; sheet = new Rect(0, bottom - h, W, h); Fill(sheet, Solid); Fill(new Rect(0, sheet.y, W, 1f), new Color(0.23f, 0.25f, 0.24f));
            if (page == "items")
            {
                float w = W / Tabs.Length;
                for (int i = 0; i < Tabs.Length; i++) { string id = Tabs[i][0]; Rect r = new Rect(i * w, sheet.y, w, 44f); bool on = tab == id; if (on) { Fill(r, Cell); Fill(new Rect(r.x, r.yMax - 3f, r.width, 3f), Mark); } Say(r, Tabs[i][1], 14, on ? Color.white : Dim); Add(r, () => { tab = id; scroll = 0f; }); }
            }
            clip = new Rect(0, sheet.y + head, W, h - head); GUI.BeginGroup(clip); float y = 8f - scroll;
            if (page == "items") y = Items(y); else if (page == "tools") y = ToolList(y); else if (page == "maps") y = Maps(y); else y = Menu(y);
            GUI.EndGroup(); content = y + scroll + 8f; scroll = Mathf.Clamp(scroll, 0f, Mathf.Max(0f, content - clip.height));
        }
        Rect Abs(Rect local) { return new Rect(local.x + clip.x, local.y + clip.y, local.width, local.height); }
        bool Visible(Rect r) { return r.yMax > 0f && r.y < clip.height; }

        float Items(float y)
        {
            List<string> ids = new List<string>();
            if (tab == "pals") foreach (CharacterRow c in yard.Art.Data.characters) ids.Add(c.id); else foreach (ItemRow i in yard.Art.Data.items) if (i.tab == tab) ids.Add(i.id);
            int cols = Mathf.Max(4, Mathf.FloorToInt((W - 16f) / 96f)); float w = (W - 16f - (cols - 1) * 3f) / cols;
            for (int k = 0; k < ids.Count; k++)
            {
                string id = ids[k]; Rect r = new Rect(8f + (k % cols) * (w + 3f), y + (k / cols) * 99f, w, 96f); if (!Visible(r)) continue;
                Fill(r, Cell); if (yard.Item == id && yard.Tool == "") Fill(new Rect(r.x, r.y, r.width, 3f), Mark);
                yard.Art.DrawIcon(new Rect(r.x + 8f, r.y + 8f, r.width - 16f, 54f), IconOf(id)); Say(new Rect(r.x + 2f, r.y + 64f, r.width - 4f, 30f), NameOf(id), 13, Text, TextAnchor.MiddleCenter, false, true); Add(Abs(r), () => { yard.Choose(id, ""); page = ""; }, true);
            }
            return y + ((ids.Count + cols - 1) / cols) * 99f;
        }
        float Row(float y, string title, string text, bool on, Action act)
        {
            Rect r = new Rect(8f, y, W - 16f, 58f);
            if (Visible(r)) { Fill(r, Cell); if (on) Fill(new Rect(r.x, r.y, 4f, r.height), Mark); Say(new Rect(r.x + 14f, r.y + 7f, r.width - 24f, 20f), title, 16, Color.white, TextAnchor.MiddleLeft, true); Say(new Rect(r.x + 14f, r.y + 27f, r.width - 24f, 28f), text, 13, Dim, TextAnchor.UpperLeft, false, true); if (act != null) Add(Abs(r), act, true); }
            return y + 61f;
        }
        float ToolList(float y) { foreach (string[] t in Tools) { string id = t[0]; y = Row(y, t[1], t[2], yard.Tool == id, () => { yard.Choose(null, id); page = ""; }); } return y; }
        float Menu(float y)
        {
            y = Row(y, "Gore: " + (yard.Fx.Gore ? "on" : "off"), "Blood, wounds and lost limbs.", yard.Fx.Gore, () => { yard.Fx.Gore = !yard.Fx.Gore; if (!yard.Fx.Gore) yard.Fx.Wipe(); PlayerPrefs.SetInt("flopyard-gore", yard.Fx.Gore ? 1 : 0); });
            y = Row(y, "Sound: " + (yard.Sound.On ? "on" : "off"), "Everything is synthesized.", yard.Sound.On, () => { yard.Sound.On = !yard.Sound.On; PlayerPrefs.SetInt("flopyard-sound", yard.Sound.On ? 1 : 0); });
            y = Row(y, "Shooting", "Hold a gun and press Fire. Or hold it, then touch the target with a second finger.", false, null);
            y = Row(y, "Looking around", "Pinch to zoom and move. A pinch never places or triggers anything.", false, null);
            return Row(y, "Wrecking a building", "Break the walls at the bottom. Whatever lost its support falls.", false, null);
        }
        float Maps(float y)
        {
            y = Row(y, "Split into two teams", "Left half Red, right half Blue. They start fighting.", false, () => { page = ""; yard.SplitTeams(); });
            y = Row(y, "Give everyone a blade or club", "Bears, zombies and mummies use their hands.", false, () => { page = ""; yard.ArmEveryone(false); });
            y = Row(y, "Give everyone a gun", "Fighters also pick weapons up off the floor.", false, () => { page = ""; yard.ArmEveryone(true); });
            y = Row(y, "Fighting: " + (yard.Fighting ? "on" : "off"), "Pause the fight without clearing teams.", yard.Fighting, () => { yard.Fighting = !yard.Fighting; });
            y = Row(y, "Water: " + Water.Names[yard.Water.Setting], "Tap to raise it. After Flood it drains.", yard.Water.Setting > 0, () => { yard.Water.Setting = (yard.Water.Setting + 1) % Water.Names.Length; });
            foreach (MapRow m in yard.Art.Data.maps)
            {
                MapRow map = m; Rect r = new Rect(8f, y, W - 16f, 112f); y += 115f; if (!Visible(r)) continue;
                Fill(r, Cell); Say(new Rect(r.x + 14f, r.y, 120f, r.height), m.name, 17, Color.white, TextAnchor.MiddleLeft, true, true); Add(Abs(r), () => { page = ""; yard.LoadMap(map); }, true);
                float left = 1e9f, right = -1e9f, top = 1f; foreach (PlacedRow p in m.items) { left = Mathf.Min(left, p.x - 60f); right = Mathf.Max(right, p.x + 60f); top = Mathf.Max(top, p.y + 40f); }
                Rect a = new Rect(r.x + 140f, r.y + 8f, r.width - 150f, r.height - 16f); float k = Mathf.Min(a.width / (right - left), a.height / top), mid = (left + right) / 2f;
                foreach (PlacedRow p in m.items) // a small plan of the building
                {
                    ItemRow i; bool thing = yard.Art.Items.TryGetValue(p.id, out i); float w = thing ? i.w : 20f, h = thing ? i.h : 90f;
                    Color c = !thing ? new Color(0.45f, 0.6f, 0.72f) : i.mat == "brick" || i.mat == "tile" ? new Color(0.5f, 0.3f, 0.24f) : i.mat == "wood" || i.mat == "straw" ? new Color(0.58f, 0.46f, 0.28f) : i.mat == "pane" ? new Color(0.66f, 0.77f, 0.78f) : i.IsBlock ? new Color(0.52f, 0.53f, 0.5f) : new Color(0.35f, 0.37f, 0.37f);
                    Fill(new Rect(a.center.x + (p.x - mid - w / 2f) * k, a.yMax - (p.y + h / 2f) * k, Mathf.Max(1f, w * k), Mathf.Max(1f, h * k)), c);
                }
            }
            return y;
        }
    }
}
