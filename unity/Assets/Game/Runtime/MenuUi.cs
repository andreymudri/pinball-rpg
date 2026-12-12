using System.Collections.Generic;
using System.Linq;
using PinballRpg.Core;
using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Placeholder IMGUI menus on a 720-wide virtual canvas: Home, Summon, Collection
    /// and Party. Data and actions go through GameRoot; this class only draws and routes taps.
    public class MenuUi : MonoBehaviour
    {
        enum Screen { Home, Summon, Collection, Party }

        public GameRoot Root;

        Screen current = Screen.Home;
        List<PullOutcome> lastPull;
        CharacterDef detail;
        readonly List<string> partyDraft = new List<string>();
        string toast;
        float toastTimer;
        Vector2 scroll;

        float Scale => UnityEngine.Screen.width / PxSpace.FieldWidth;
        float Height => UnityEngine.Screen.height / Scale;
        const float W = PxSpace.FieldWidth;

        GUIStyle h1, h2, body, small, button, bigButton, centered;

        void Toast(string text)
        {
            toast = text;
            toastTimer = 2.5f;
        }

        void Update()
        {
            toastTimer = Mathf.Max(0f, toastTimer - Time.deltaTime);
        }

        void BuildStyles()
        {
            if (h1 != null) return;
            h1 = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            h2 = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            button = new GUIStyle(GUI.skin.button) { fontSize = 20 };
            bigButton = new GUIStyle(GUI.skin.button) { fontSize = 30, fontStyle = FontStyle.Bold };
            centered = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = true };
        }

        // Only GUI.* calls are used, so skip IMGUI's extra Layout pass every event.
        void Awake() => useGUILayout = false;

        void OnGUI()
        {
            if (Root == null || Root.Profile == null) return;
            BuildStyles();
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * Scale);
            float h = Height;

            // Top bar
            GUI.Label(new Rect(30, 24, 400, 40), "Pinball RPG", h2);
            GUI.Label(new Rect(420, 24, 270, 40), $"Glimmer  {Root.Profile.glimmer}", new GUIStyle(h2) { alignment = TextAnchor.UpperRight });

            var area = new Rect(20, 80, W - 40, h - 80 - 120);
            switch (current)
            {
                case Screen.Home: DrawHome(area); break;
                case Screen.Summon: DrawSummon(area); break;
                case Screen.Collection: DrawCollection(area); break;
                case Screen.Party: DrawParty(area); break;
            }

            // Bottom navigation
            string[] tabs = { "Home", "Summon", "Collection", "Party" };
            float tw = (W - 40) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var prev = GUI.color;
                if ((int)current == i) GUI.color = new Color(1f, 0.85f, 0.4f);
                if (GUI.Button(new Rect(20 + i * tw, h - 110, tw - 8, 90), tabs[i], button)) Go((Screen)i);
                GUI.color = prev;
            }

            if (toastTimer > 0f)
            {
                GUI.Box(new Rect(60, h - 200, W - 120, 60), "");
                GUI.Label(new Rect(60, h - 200, W - 120, 60), toast, centered);
            }

            if (detail != null) DrawDetail(detail, h);
        }

        void Go(Screen s)
        {
            current = s;
            detail = null;
            scroll = Vector2.zero;
            if (s == Screen.Party)
            {
                partyDraft.Clear();
                partyDraft.AddRange(Root.Profile.party);
            }
        }

        // ---- screens ------------------------------------------------------------

        void DrawHome(Rect a)
        {
            var stage = Root.Setup.stage;
            bool cleared = Root.Profile.clearedStages.Contains(stage.id);
            GUI.Label(new Rect(a.x, a.y + 20, a.width, 60), stage.displayName, h1);
            GUI.Label(new Rect(a.x, a.y + 80, a.width, 30),
                cleared ? "Cleared. Wins pay 300 to 450 glimmer." : $"First clear bonus: +{RewardRules.FirstClearBonus} glimmer",
                centered);

            GUI.Label(new Rect(a.x, a.y + 140, a.width, 34), "Party", h2);
            var party = Root.PartyDefs();
            for (int i = 0; i < party.Count; i++)
                DrawCard(new Rect(a.x + i * 230, a.y + 180, 210, 280), party[i], Root.LimitBreakOf(party[i].id), owned: true);

            if (GUI.Button(new Rect(a.x + 60, a.y + 500, a.width - 120, 130), "BATTLE", bigButton))
                Root.StartBattle();
        }

        void DrawSummon(Rect a)
        {
            var banner = Root.Banner;
            var pity = ProfileRules.PityFor(Root.Profile, banner.id);
            GUI.Label(new Rect(a.x, a.y + 10, a.width, 50), banner.displayName, h1);

            var featured = banner.featured.FirstOrDefault(c => c != null);
            if (featured != null)
            {
                GUI.DrawTexture(new Rect(a.x + a.width / 2 - 130, a.y + 70, 260, 260), PortraitFactory.Get(featured));
                GUI.Label(new Rect(a.x, a.y + 335, a.width, 30), $"Featured: {featured.displayName}, {featured.role}", centered);
            }

            var rules = banner.Rules;
            GUI.Label(new Rect(a.x, a.y + 370, a.width, 60),
                $"5-star 3%  ·  4-star 12%  ·  3-star 85%\n5-star guaranteed within {rules.HardPity - pity.pullsSinceTop} pulls  ·  10-pull: at least one 4-star",
                centered);

            bool canOne = Root.Profile.glimmer >= SummonRules.CostFor(1);
            bool canTen = Root.Profile.glimmer >= SummonRules.CostFor(ProfileRules.MultiPullSize);
            GUI.enabled = canOne;
            if (GUI.Button(new Rect(a.x + 20, a.y + 440, a.width / 2 - 30, 100), $"Summon x1\n{SummonRules.CostFor(1)}", button))
                DoSummon(1);
            GUI.enabled = canTen;
            if (GUI.Button(new Rect(a.x + a.width / 2 + 10, a.y + 440, a.width / 2 - 30, 100), $"Summon x10\n{SummonRules.CostFor(10)}", button))
                DoSummon(ProfileRules.MultiPullSize);
            GUI.enabled = true;

            if (lastPull != null)
            {
                GUI.Label(new Rect(a.x, a.y + 555, a.width, 30), "Results", h2);
                const float cell = 128f;
                for (int i = 0; i < lastPull.Count; i++)
                {
                    var o = lastPull[i];
                    var c = Root.Character(o.UnitId);
                    if (c == null) continue;
                    var r = new Rect(a.x + (i % 5) * (cell + 8), a.y + 590 + (i / 5) * (cell + 40), cell, cell);
                    GUI.DrawTexture(r, PortraitFactory.Get(c));
                    string tag = o.Kind == PullOutcomeKind.NewUnit ? "NEW!"
                        : o.Kind == PullOutcomeKind.LimitBreak ? $"LB {o.Value}"
                        : $"+{o.Value}";
                    GUI.Label(new Rect(r.x, r.yMax, cell, 36), $"{new string('*', o.Stars)} {tag}", centered);
                }
            }
        }

        void DoSummon(int count)
        {
            var result = Root.Summon(count);
            if (result == null)
            {
                Toast("Not enough glimmer. Win fights to earn more.");
                return;
            }
            lastPull = result;
            int top = result.Max(r => r.Stars);
            Toast(top >= 5 ? "A 5-star answered the call!" : top == 4 ? "A 4-star joined you." : "New recruits arrived.");
        }

        void DrawCollection(Rect a)
        {
            var all = Root.Roster.characters.Where(c => c != null).OrderByDescending(c => c.stars).ThenBy(c => c.displayName).ToList();
            int owned = all.Count(c => ProfileRules.Find(Root.Profile, c.id) != null);
            GUI.Label(new Rect(a.x, a.y, a.width, 34), $"Collection  {owned}/{all.Count}", h2);

            const float cw = 210f, ch = 280f;
            int perRow = 3;
            int rows = Mathf.CeilToInt(all.Count / (float)perRow);
            var view = new Rect(0, 0, a.width - 20, rows * (ch + 20));
            scroll = GUI.BeginScrollView(new Rect(a.x, a.y + 44, a.width, a.height - 44), scroll, view);
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                var unit = ProfileRules.Find(Root.Profile, c.id);
                var r = new Rect((i % perRow) * (cw + 20), (i / perRow) * (ch + 20), cw, ch);
                if (DrawCard(r, c, unit?.limitBreak ?? 0, owned: unit != null) && unit != null) detail = c;
            }
            GUI.EndScrollView();
        }

        void DrawParty(Rect a)
        {
            GUI.Label(new Rect(a.x, a.y, a.width, 34), "Party (tap a slot to clear it, tap a character to add)", body);
            for (int i = 0; i < 3; i++)
            {
                var r = new Rect(a.x + i * 230, a.y + 44, 210, 280);
                if (i < partyDraft.Count)
                {
                    var c = Root.Character(partyDraft[i]);
                    if (c != null && DrawCard(r, c, Root.LimitBreakOf(c.id), owned: true)) partyDraft.RemoveAt(i);
                }
                else
                {
                    GUI.Box(r, "Empty");
                }
            }

            var ownedDefs = Root.Profile.units.Select(u => Root.Character(u.unitId)).Where(c => c != null)
                .OrderByDescending(c => c.stars).ThenBy(c => c.displayName).ToList();
            const float cell = 128f;
            var view = new Rect(0, 0, a.width - 20, Mathf.CeilToInt(ownedDefs.Count / 5f) * (cell + 44));
            scroll = GUI.BeginScrollView(new Rect(a.x, a.y + 340, a.width, a.height - 460), scroll, view);
            for (int i = 0; i < ownedDefs.Count; i++)
            {
                var c = ownedDefs[i];
                var r = new Rect((i % 5) * (cell + 8), (i / 5) * (cell + 44), cell, cell);
                bool inParty = partyDraft.Contains(c.id);
                var prev = GUI.color;
                if (inParty) GUI.color = new Color(1, 1, 1, 0.35f);
                if (GUI.Button(r, PortraitFactory.Get(c)) && !inParty)
                {
                    if (partyDraft.Count < 3) partyDraft.Add(c.id);
                    else Toast("The party is full. Tap a slot to clear it first.");
                }
                GUI.color = prev;
                GUI.Label(new Rect(r.x, r.yMax, cell, 40), c.displayName, centered);
            }
            GUI.EndScrollView();

            GUI.enabled = partyDraft.Count > 0;
            if (GUI.Button(new Rect(a.x + 60, a.yMax - 110, a.width - 120, 100), "Save party", bigButton))
                Toast(Root.SetParty(partyDraft) ? "Party saved." : "That party isn't valid.");
            GUI.enabled = true;
        }

        // ---- widgets ------------------------------------------------------------

        /// A character card. Returns true when tapped.
        bool DrawCard(Rect r, CharacterDef c, int limitBreak, bool owned)
        {
            var prev = GUI.color;
            if (!owned) GUI.color = new Color(0.25f, 0.25f, 0.3f, 1f);
            bool clicked = GUI.Button(new Rect(r.x, r.y, r.width, r.width), PortraitFactory.Get(c));
            GUI.color = prev;
            string name = owned ? c.displayName : "???";
            string stars = new string('*', c.stars) + (owned && limitBreak > 0 ? $"  LB{limitBreak}" : "");
            GUI.Label(new Rect(r.x, r.y + r.width, r.width, 30), name, centered);
            GUI.Label(new Rect(r.x, r.y + r.width + 28, r.width, 30), stars, new GUIStyle(centered) { normal = { textColor = PortraitFactory.RarityColor(c.stars) } });
            return clicked;
        }

        void DrawDetail(CharacterDef c, float h)
        {
            var box = new Rect(30, 120, W - 60, h - 280);
            var prev = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.85f);
            GUI.DrawTexture(new Rect(0, 0, W, h), SpriteFactory.White);
            GUI.color = prev;
            GUI.Box(box, "");

            int lb = Root.LimitBreakOf(c.id);
            float mult = ProfileRules.StatMultiplier(lb);
            GUI.DrawTexture(new Rect(box.x + box.width / 2 - 160, box.y + 20, 320, 320), PortraitFactory.Get(c));
            float y = box.y + 350;
            GUI.Label(new Rect(box.x, y, box.width, 50), c.displayName, h1);
            GUI.Label(new Rect(box.x, y + 50, box.width, 30), $"{new string('*', c.stars)}  {c.role}  ·  Limit break {lb}/{ProfileRules.MaxLimitBreak}", centered);
            GUI.Label(new Rect(box.x + 30, y + 95, box.width - 60, 120),
                $"HP {Mathf.RoundToInt(c.maxHp * mult)}    Attack {c.attack * mult:0.#}    Gauge {c.skillGaugeNeed:0} hits\n" +
                $"Skill: {c.skill.displayName} ({SkillText(c.skill)})", body);
            if (!string.IsNullOrEmpty(c.bio))
                GUI.Label(new Rect(box.x + 30, y + 190, box.width - 60, 90), c.bio, small);
            if (GUI.Button(new Rect(box.x + box.width / 2 - 120, box.yMax - 100, 240, 80), "Close", button))
                detail = null;
        }

        static string SkillText(SkillDef s)
        {
            switch (s.kind)
            {
                case SkillKind.DamageAllEnemies: return $"{s.amount:0} damage to every enemy, ignores shields";
                case SkillKind.HealParty: return $"heals the party for {s.amount:0}";
                default: return $"top power multiplier for {s.duration:0.#}s";
            }
        }
    }
}
