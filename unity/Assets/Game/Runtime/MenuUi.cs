using System.Collections.Generic;
using System.Linq;
using PinballRpg.Core;
using PinballRpg.Data;
using UnityEngine;
using UnityEngine.UI;
using static PinballRpg.Runtime.UiKit;

namespace PinballRpg.Runtime
{
    /// Menus in uGUI on a 720-wide virtual canvas: Home, Summon, Collection and Party.
    /// Menus are mostly static, so each screen is rebuilt from scratch when its state
    /// changes (a tab, a pull, a party edit) and nothing is redrawn per frame.
    /// Data and actions go through GameRoot; this class only builds widgets and routes taps.
    /// Disabling the component (during a fight) hides the canvas.
    public class MenuUi : MonoBehaviour
    {
        enum Screen { Home, Summon, Collection, Party, Daily, Settings }

        public GameRoot Root;

        Screen current = Screen.Home;
        List<PullOutcome> lastPull;
        CharacterDef detail;
        readonly List<string> partyDraft = new List<string>();
        float toastTimer;
        float quitArmed;
        int viewStage;

        RectTransform canvas, page, overlay;
        Text glimmerText, toastText;
        GameObject toastBox;
        readonly List<Image> tabImages = new List<Image>();
        Text dailyTabLabel;
        int shownGlimmer = int.MinValue;

        static readonly Color TabOn = new Color(1f, 0.85f, 0.4f);

        void Start() => EnsureBuilt();

        void OnEnable()
        {
            if (canvas == null) return;
            canvas.gameObject.SetActive(true);
            viewStage = Root.SelectedStage;   // may have moved on after a first clear
            Rebuild();   // glimmer, party and clears may have changed during the fight
        }

        void OnDisable()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        void Update()
        {
            if (canvas == null || Root == null || Root.Profile == null) return;
            if (Root.Profile.glimmer != shownGlimmer)
            {
                shownGlimmer = Root.Profile.glimmer;
                glimmerText.text = $"Glimmer  {shownGlimmer}";
            }
            if (quitArmed > 0f) quitArmed -= Time.unscaledDeltaTime;
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f) toastBox.SetActive(false);
            }
        }

        /// Android back button: close the open detail, else go to Home, else quit on a second press.
        public void Back()
        {
            if (detail != null) { detail = null; Rebuild(); return; }
            if (current != Screen.Home) { Go(Screen.Home); return; }
            if (quitArmed > 0f) { Application.Quit(); return; }
            quitArmed = 2f;
            Toast("Press back again to quit.");
        }

        void Toast(string text)
        {
            toastText.text = text;
            toastBox.SetActive(true);
            toastBox.transform.SetAsLastSibling();
            toastTimer = 2.5f;
        }

        // ---- frame ----------------------------------------------------------------

        void EnsureBuilt()
        {
            if (canvas != null || Root == null || Root.Profile == null) return;
            // Its own root object, so the canvas is hidden and shown with the menu, not with GameRoot.
            canvas = MakeCanvas(null, "MenuCanvas", 0);
            var background = MakeImage(canvas, "Background", new Color(0.07f, 0.08f, 0.12f));
            Stretch(background.rectTransform);

            var title = MakeText(canvas, "Title", "Pinball RPG", 26, TextAnchor.UpperLeft, FontStyle.Bold);
            PlaceTop(title.rectTransform, 30, 24, 400, 40);
            glimmerText = MakeText(canvas, "Glimmer", "", 26, TextAnchor.UpperRight, FontStyle.Bold);
            PlaceTop(glimmerText.rectTransform, 420, 24, 270, 40);

            page = MakeRect(canvas, "Page");
            PlaceBand(page, 20, 20, 80, 120);

            string[] tabs = { "Home", "Summon", "Collection", "Party", "Daily", "Settings" };
            float tw = (W - 40) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var s = (Screen)i;
                var b = MakeButton(canvas, "Tab" + tabs[i], tabs[i], 16, () => { Sfx.Play(Sfx.Cue.Click, 0.5f, 0f); Go(s); });
                PlaceBottom((RectTransform)b.transform, 20 + i * tw, 20, tw - 8, 90);
                tabImages.Add((Image)b.targetGraphic);
                if (s == Screen.Daily) dailyTabLabel = b.GetComponentInChildren<Text>();
            }

            toastBox = MakeImage(canvas, "Toast", Panel).gameObject;
            PlaceBottom((RectTransform)toastBox.transform, 60, 140, W - 120, 60);
            toastText = MakeText(toastBox.transform, "Text", "", 18, TextAnchor.MiddleCenter, wrap: true);
            Stretch(toastText.rectTransform);
            toastBox.SetActive(false);

            overlay = MakeRect(canvas, "Overlay");
            Stretch(overlay);

            if (!enabled) canvas.gameObject.SetActive(false);
            viewStage = Root.SelectedStage;
            Rebuild();
        }

        void Go(Screen s)
        {
            current = s;
            detail = null;
            if (s == Screen.Daily) Root.RefreshDaily();   // the date may have rolled over
            if (s == Screen.Party)
            {
                partyDraft.Clear();
                partyDraft.AddRange(Root.Profile.party);
            }
            Rebuild();
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }

        void Rebuild()
        {
            if (canvas == null) return;
            Clear(page);
            Clear(overlay);
            for (int i = 0; i < tabImages.Count; i++)
                SetTint(tabImages[i].GetComponent<Button>(), (int)current == i ? TabOn : ButtonColor);
            // Rewards waiting are easy to miss from another tab: count them on the Daily tab.
            int ready = ClaimableDailies();
            if (dailyTabLabel != null) dailyTabLabel.text = ready > 0 ? $"Daily ({ready})" : "Daily";
            switch (current)
            {
                case Screen.Home: BuildHome(); break;
                case Screen.Summon: BuildSummon(); break;
                case Screen.Collection: BuildCollection(); break;
                case Screen.Party: BuildParty(); break;
                case Screen.Daily: BuildDaily(); break;
                case Screen.Settings: BuildSettings(); break;
            }
            if (detail != null) BuildDetail(detail);
        }

        // ---- screens ----------------------------------------------------------------

        void BuildHome()
        {
            int count = Root.Stages.Count;
            viewStage = Mathf.Clamp(viewStage, 0, count - 1);
            var stage = Root.Stages[viewStage];
            bool unlocked = Root.IsStageUnlocked(viewStage);
            bool cleared = Root.Profile.clearedStages.Contains(stage.id);

            // Stage picker: arrows browse every stage; locked ones can be seen but not played.
            var prev = MakeButton(page, "PrevStage", "<", 30, () => { viewStage--; Rebuild(); }, interactable: viewStage > 0);
            PlaceTop((RectTransform)prev.transform, 0, 20, 70, 60);
            var next = MakeButton(page, "NextStage", ">", 30, () => { viewStage++; Rebuild(); }, interactable: viewStage < count - 1);
            PlaceTop((RectTransform)next.transform, W - 40 - 70, 20, 70, 60);
            PlaceTop(MakeText(page, "Stage", stage.displayName, 36, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform,
                80, 10, W - 40 - 160, 50);
            PlaceTop(MakeText(page, "StageNumber", $"Stage {viewStage + 1}/{count}" + (cleared ? "  ·  cleared" : ""), 16,
                TextAnchor.MiddleCenter).rectTransform, 80, 58, W - 40 - 160, 22);
            string info = !unlocked ? $"Locked. Clear {Root.Stages[viewStage - 1].displayName} first."
                : cleared ? "Wins pay 300 to 450 glimmer."
                : $"First clear bonus: +{RewardRules.FirstClearBonus} glimmer";
            PlaceTop(MakeText(page, "Reward", info, 18, TextAnchor.MiddleCenter).rectTransform, 0, 90, W - 40, 30);

            PlaceTop(MakeText(page, "PartyTitle", "Party", 26, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform, 0, 140, W - 40, 34);
            var party = Root.PartyDefs();
            for (int i = 0; i < party.Count; i++)
                MakeCard(page, i * 230, 180, 210, party[i], Root.LimitBreakOf(party[i].id), owned: true, onTap: null);
            if (party.Count > 0) LeaderBadge(0, 180);

            int chosen = viewStage;
            var battle = MakeButton(page, "Battle", unlocked ? "BATTLE" : "LOCKED", 30, () =>
            {
                if (Root.SelectStage(chosen)) Root.StartBattle();
            }, interactable: unlocked, style: FontStyle.Bold);
            PlaceTop((RectTransform)battle.transform, 60, 500, W - 160, 130);
        }

        void BuildSummon()
        {
            var banner = Root.Banner;
            var pity = ProfileRules.PityFor(Root.Profile, banner.id);
            float aw = W - 40;
            PlaceTop(MakeText(page, "Banner", banner.displayName, 34, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 70, 10, aw - 140, 50);
            if (Root.Banners.Count > 1)
            {
                int at = Root.BannerIndex;
                var prev = MakeButton(page, "PrevBanner", "<", 30, () => { Root.ShowBanner(at - 1); lastPull = null; Rebuild(); }, interactable: at > 0);
                PlaceTop((RectTransform)prev.transform, 0, 5, 64, 60);
                var next = MakeButton(page, "NextBanner", ">", 30, () => { Root.ShowBanner(at + 1); lastPull = null; Rebuild(); },
                    interactable: at < Root.Banners.Count - 1);
                PlaceTop((RectTransform)next.transform, aw - 64, 5, 64, 60);
            }

            var featured = banner.featured.FirstOrDefault(c => c != null);
            if (featured != null)
            {
                PlaceTop(MakeRaw(page, "Featured", PortraitFactory.Get(featured), Color.white).rectTransform, aw / 2 - 130, 70, 260, 260);
                PlaceTop(MakeText(page, "FeaturedName", $"Featured: {featured.displayName}, {featured.role}", 18,
                    TextAnchor.MiddleCenter).rectTransform, 0, 335, aw, 30);
            }

            var rules = banner.Rules;
            PlaceTop(MakeText(page, "Rates",
                $"5-star 3%  ·  4-star 12%  ·  3-star 85%\n5-star guaranteed within {rules.HardPity - pity.pullsSinceTop} pulls  ·  10-pull: at least one 4-star",
                18, TextAnchor.MiddleCenter, wrap: true).rectTransform, 0, 370, aw, 60);

            bool canOne = Root.Profile.glimmer >= SummonRules.CostFor(1);
            bool canTen = Root.Profile.glimmer >= SummonRules.CostFor(ProfileRules.MultiPullSize);
            var one = MakeButton(page, "Summon1", $"Summon x1\n{SummonRules.CostFor(1)}", 20, () => DoSummon(1), interactable: canOne);
            PlaceTop((RectTransform)one.transform, 20, 440, aw / 2 - 30, 100);
            var ten = MakeButton(page, "Summon10", $"Summon x10\n{SummonRules.CostFor(ProfileRules.MultiPullSize)}", 20,
                () => DoSummon(ProfileRules.MultiPullSize), interactable: canTen);
            PlaceTop((RectTransform)ten.transform, aw / 2 + 10, 440, aw / 2 - 30, 100);

            if (lastPull == null) return;
            PlaceTop(MakeText(page, "ResultsTitle", "Results", 26, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform, 0, 555, aw, 30);
            const float cell = 128f;
            for (int i = 0; i < lastPull.Count; i++)
            {
                var o = lastPull[i];
                var c = Root.Character(o.UnitId);
                if (c == null) continue;
                float x = (i % 5) * (cell + 8), y = 590 + (i / 5) * (cell + 40);
                PlaceTop(MakeRaw(page, "Pull" + i, PortraitFactory.Get(c), Color.white).rectTransform, x, y, cell, cell);
                string tag = o.Kind == PullOutcomeKind.NewUnit ? "NEW!"
                    : o.Kind == PullOutcomeKind.LimitBreak ? $"LB {o.Value}"
                    : $"+{o.Value}";
                PlaceTop(MakeText(page, "PullTag" + i, $"{new string('*', o.Stars)} {tag}", 18, TextAnchor.MiddleCenter).rectTransform,
                    x, y + cell, cell, 36);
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
            Rebuild();
            int top = result.Max(r => r.Stars);
            Toast(top >= 5 ? "A 5-star answered the call!" : top == 4 ? "A 4-star joined you." : "New recruits arrived.");
        }

        void BuildCollection()
        {
            var all = Root.Roster.characters.Where(c => c != null).OrderByDescending(c => c.stars).ThenBy(c => c.displayName).ToList();
            int owned = all.Count(c => ProfileRules.Find(Root.Profile, c.id) != null);
            PlaceTop(MakeText(page, "Title", $"Collection  {owned}/{all.Count}", 26, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform,
                0, 0, W - 40, 34);

            const float cw = 210f, ch = 280f;
            const int perRow = 3;
            var content = MakeScroll(page, "Scroll", out _);
            PlaceBand((RectTransform)content.parent, 0, 0, 44, 0);
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                var unit = ProfileRules.Find(Root.Profile, c.id);
                MakeCard(content, (i % perRow) * (cw + 20), (i / perRow) * (ch + 20), cw, c, unit?.limitBreak ?? 0,
                    owned: unit != null, onTap: unit != null ? () => { detail = c; Rebuild(); } : (UnityEngine.Events.UnityAction)null);
            }
            SetContentHeight(content, Mathf.CeilToInt(all.Count / (float)perRow) * (ch + 20));
        }

        void BuildDaily()
        {
            float aw = W - 40;
            PlaceTop(MakeText(page, "Title", "Daily missions", 26, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform, 0, 0, aw, 34);
            PlaceTop(MakeText(page, "Hint", "New missions every day at midnight (local time).", 18, TextAnchor.UpperLeft).rectTransform,
                0, 36, aw, 26);
            var daily = Root.Profile.daily;
            if (daily?.missions == null) return;
            for (int i = 0; i < daily.missions.Count; i++)
            {
                var m = daily.missions[i];
                float y = 80 + i * 130;
                var row = MakeImage(page, "Mission" + i, Panel);
                PlaceTop(row.rectTransform, 0, y, aw, 116);
                PlaceTop(MakeText(row.transform, "What", DailyRules.Describe(m), 22, TextAnchor.UpperLeft, wrap: true).rectTransform,
                    20, 14, aw - 260, 56);
                PlaceTop(MakeText(row.transform, "Progress", $"{m.progress}/{m.target}   +{DailyRules.Reward} glimmer", 18,
                    TextAnchor.UpperLeft).rectTransform, 20, 74, aw - 260, 28);
                int index = i;
                string label = m.claimed ? "Claimed" : m.Done ? "Claim" : "In progress";
                var claim = MakeButton(row.transform, "Claim", label, 20, () =>
                {
                    int paid = Root.ClaimDaily(index);
                    if (paid > 0) Toast($"+{paid} glimmer");
                    Rebuild();
                }, interactable: m.Done && !m.claimed);
                PlaceTop((RectTransform)claim.transform, aw - 220, 18, 200, 80);
            }
            float by = 80 + daily.missions.Count * 130 + 10;
            string bonusLabel = daily.bonusClaimed ? "Bonus claimed" : $"All three done: +{DailyRules.BonusReward} glimmer";
            var bonus = MakeButton(page, "Bonus", bonusLabel, 22, () =>
            {
                int paid = Root.ClaimDaily(-1);
                if (paid > 0) Toast($"+{paid} glimmer");
                Rebuild();
            }, interactable: DailyRules.CanClaimBonus(Root.Profile), style: FontStyle.Bold);
            PlaceTop((RectTransform)bonus.transform, 0, by, aw, 90);
        }

        int ClaimableDailies()
        {
            var daily = Root.Profile.daily;
            if (daily?.missions == null) return 0;
            int n = daily.missions.Count(m => m.Done && !m.claimed);
            return n + (DailyRules.CanClaimBonus(Root.Profile) ? 1 : 0);
        }

        /// Party edits save as they happen, so leaving the tab never drops them. An empty party
        /// can't be saved; the last saved one stays until a character is added.
        void EditParty(System.Action change)
        {
            change();
            if (partyDraft.Count > 0) Root.SetParty(partyDraft);
            Rebuild();
        }

        /// "LEADER" tag on the top-left of a party card: slot 1 is the main ball.
        void LeaderBadge(float x, float y)
        {
            var badge = MakeImage(page, "Leader", new Color(1f, 0.82f, 0.3f, 0.95f));
            PlaceTop(badge.rectTransform, x + 6, y + 6, 92, 28);
            var label = MakeText(badge.transform, "Label", "LEADER", 16, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.color = new Color(0.15f, 0.1f, 0.05f);
            Stretch(label.rectTransform);
        }

        void BuildParty()
        {
            PlaceTop(MakeText(page, "Hint", "Slot 1 leads. Tap a slot to clear it, a hero to add. Saved as you go.", 18, TextAnchor.UpperLeft,
                wrap: true).rectTransform, 0, 0, W - 40, 34);
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                var c = i < partyDraft.Count ? Root.Character(partyDraft[i]) : null;
                if (c != null)
                {
                    MakeCard(page, i * 230, 44, 210, c, Root.LimitBreakOf(c.id), owned: true,
                        onTap: () => EditParty(() => partyDraft.RemoveAt(slot)));
                    if (i == 0) LeaderBadge(0, 44);
                }
                else
                {
                    var empty = MakeImage(page, "Empty" + i, Panel);
                    PlaceTop(empty.rectTransform, i * 230, 44, 210, 280);
                    Stretch(MakeText(empty.transform, "Label", "Empty", 20, TextAnchor.MiddleCenter).rectTransform);
                }
            }

            var ownedDefs = Root.Profile.units.Select(u => Root.Character(u.unitId)).Where(c => c != null)
                .OrderByDescending(c => c.stars).ThenBy(c => c.displayName).ToList();
            const float cell = 128f;
            var content = MakeScroll(page, "Scroll", out _);
            PlaceBand((RectTransform)content.parent, 0, 0, 340, partyDraft.Count == 0 ? 60 : 0);
            for (int i = 0; i < ownedDefs.Count; i++)
            {
                var c = ownedDefs[i];
                float x = (i % 5) * (cell + 8), y = (i / 5) * (cell + 44);
                bool inParty = partyDraft.Contains(c.id);
                var b = MakeTextureButton(content, "Unit" + i, PortraitFactory.Get(c), () =>
                {
                    if (partyDraft.Contains(c.id)) return;
                    if (partyDraft.Count < 3) EditParty(() => partyDraft.Add(c.id));
                    else Toast("The party is full. Tap a slot to clear it first.");
                }, inParty ? new Color(1f, 1f, 1f, 0.35f) : Color.white);
                PlaceTop((RectTransform)b.transform, x, y, cell, cell);
                PlaceTop(MakeText(content, "Name" + i, c.displayName, 18, TextAnchor.MiddleCenter).rectTransform, x, y + cell, cell, 40);
            }
            SetContentHeight(content, Mathf.CeilToInt(ownedDefs.Count / 5f) * (cell + 44));

            if (partyDraft.Count == 0)
                PlaceBottom(MakeText(page, "EmptyHint", "Add at least one character. Until then, fights use your last party.", 18,
                    TextAnchor.MiddleCenter, wrap: true).rectTransform, 0, 0, W - 40, 50);
        }

        void BuildSettings()
        {
            float aw = W - 40;
            PlaceTop(MakeText(page, "Title", "Settings", 40, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0, 10, aw, 50);

            PlaceTop(MakeText(page, "SoundLabel", "Sound", 26, TextAnchor.MiddleLeft).rectTransform, 20, 100, 300, 80);
            var sound = MakeButton(page, "Sound", GameSettings.SoundOn ? "ON" : "OFF", 26, () =>
            {
                GameSettings.SoundOn = !GameSettings.SoundOn;
                Sfx.Play(Sfx.Cue.Click, 0.6f, 0f);
                Rebuild();
            });
            PlaceTop((RectTransform)sound.transform, aw - 220, 100, 220, 80);

            PlaceTop(MakeText(page, "VolumeLabel", $"Volume  {Mathf.RoundToInt(GameSettings.Volume * 100)}%", 26,
                TextAnchor.MiddleLeft).rectTransform, 20, 200, 320, 80);
            var down = MakeButton(page, "VolumeDown", "-", 30, () => { GameSettings.Volume -= 0.1f; Sfx.Play(Sfx.Cue.Hit, 0.8f, 0f); Rebuild(); },
                interactable: GameSettings.Volume > 0.001f);
            PlaceTop((RectTransform)down.transform, aw - 220, 200, 100, 80);
            var up = MakeButton(page, "VolumeUp", "+", 30, () => { GameSettings.Volume += 0.1f; Sfx.Play(Sfx.Cue.Hit, 0.8f, 0f); Rebuild(); },
                interactable: GameSettings.Volume < 0.999f);
            PlaceTop((RectTransform)up.transform, aw - 100, 200, 100, 80);

            PlaceTop(MakeText(page, "DevLabel", "Developer stats in fights\n(FPS, stress tests)", 20, TextAnchor.MiddleLeft,
                wrap: true).rectTransform, 20, 300, 400, 80);
            var dev = MakeButton(page, "DevStats", GameSettings.DevStats ? "ON" : "OFF", 26, () =>
            {
                GameSettings.DevStats = !GameSettings.DevStats;
                Rebuild();
            });
            PlaceTop((RectTransform)dev.transform, aw - 220, 300, 220, 80);

            PlaceTop(MakeText(page, "Version", $"Version {Application.version}", 16, TextAnchor.MiddleCenter).rectTransform,
                0, 420, aw, 30);
        }

        // ---- widgets ----------------------------------------------------------------

        /// A character card at (x, y) in the parent, `width` wide and width + 70 tall.
        void MakeCard(Transform parent, float x, float y, float width, CharacterDef c, int limitBreak, bool owned,
                      UnityEngine.Events.UnityAction onTap)
        {
            var tint = owned ? Color.white : new Color(0.25f, 0.25f, 0.3f, 1f);
            var portrait = MakeTextureButton(parent, "Card_" + c.id, PortraitFactory.Get(c), onTap ?? (() => { }), tint);
            portrait.interactable = onTap != null;
            if (onTap == null)
            {
                // Not tappable, but keep the owned/locked tint instead of the disabled look.
                var colors = portrait.colors;
                colors.disabledColor = tint;
                portrait.colors = colors;
            }
            PlaceTop((RectTransform)portrait.transform, x, y, width, width);
            string name = owned ? $"{c.displayName}  Lv{Root.LevelOf(c.id)}" : "???";
            string stars = new string('*', c.stars) + (owned && limitBreak > 0 ? $"  LB{limitBreak}" : "");
            PlaceTop(MakeText(parent, "CardName", name, 18, TextAnchor.MiddleCenter).rectTransform, x, y + width, width, 30);
            var starText = MakeText(parent, "CardStars", stars, 18, TextAnchor.MiddleCenter);
            starText.color = PortraitFactory.RarityColor(c.stars);
            PlaceTop(starText.rectTransform, x, y + width + 28, width, 30);
        }

        void BuildDetail(CharacterDef c)
        {
            var dim = MakeImage(overlay, "Dim", new Color(0f, 0f, 0f, 0.85f), raycast: true);   // blocks taps behind
            Stretch(dim.rectTransform);
            var box = MakeImage(overlay, "Box", Panel);
            PlaceBand(box.rectTransform, 30, 30, 120, 160);
            float bw = W - 60;

            int lb = Root.LimitBreakOf(c.id);
            var unit = ProfileRules.Find(Root.Profile, c.id);
            float mult = ProfileRules.UnitStatMultiplier(unit);
            int level = Root.LevelOf(c.id), cap = LevelRules.MaxLevel(lb);
            string xpLine = level >= cap ? "max level (limit break raises the cap)"
                : $"XP {unit?.xp ?? 0}/{LevelRules.XpToNext(level)}";
            PlaceTop(MakeRaw(box.transform, "Portrait", PortraitFactory.Get(c), Color.white).rectTransform, bw / 2 - 160, 20, 320, 320);
            const float y = 350f;
            PlaceTop(MakeText(box.transform, "Name", c.displayName, 40, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform, 0, y, bw, 50);
            PlaceTop(MakeText(box.transform, "Meta",
                $"{new string('*', c.stars)}  {c.role}  ·  Lv {level}/{cap}  ·  LB {lb}/{ProfileRules.MaxLimitBreak}  ·  {xpLine}", 16,
                TextAnchor.MiddleCenter, wrap: true).rectTransform, 20, y + 50, bw - 40, 40);
            PlaceTop(MakeText(box.transform, "Stats",
                $"HP {Mathf.RoundToInt(c.maxHp * mult)}    Attack {c.attack * mult:0.#}    Gauge {c.skillGaugeNeed:0} hits\n" +
                $"Skill: {c.skill.displayName} ({SkillText(c.skill)})\n" +
                AbilityText("Ability", c.ability) + "\n" + AbilityText("Leader", c.leaderAbility), 20, TextAnchor.UpperLeft,
                wrap: true).rectTransform, 30, y + 95, bw - 60, 190);
            if (!string.IsNullOrEmpty(c.bio))
                PlaceTop(MakeText(box.transform, "Bio", c.bio, 16, TextAnchor.UpperLeft, wrap: true).rectTransform, 30, y + 290, bw - 60, 90);
            var close = MakeButton(box.transform, "Close", "Close", 20, () => { detail = null; Rebuild(); });
            PlaceBottom((RectTransform)close.transform, bw / 2 - 120, 20, 240, 80);
        }

        static string AbilityText(string label, AbilityDef a)
        {
            if (a == null || a.kind == AbilityKind.None) return $"{label}: none";
            string name = string.IsNullOrEmpty(a.displayName) ? "" : a.displayName + " ";
            return $"{label}: {name}({a.Describe()})";
        }

        static string SkillText(SkillDef s)
        {
            switch (s.kind)
            {
                case SkillKind.DamageAllEnemies: return $"{s.amount:0} damage to every enemy, ignores shields";
                case SkillKind.HealParty: return $"heals the party for {s.amount:0}";
                case SkillKind.StrikeStrongest: return $"{s.amount:0} damage to the toughest enemy, ignores shields";
                case SkillKind.Guard: return $"the party takes no damage for {s.duration:0.#}s";
                case SkillKind.Echo: return $"follower balls hit at full attack for {s.duration:0.#}s";
                case SkillKind.ComboSurge: return $"+{s.amount:0} combo";
                default: return $"top power multiplier for {s.duration:0.#}s";
            }
        }
    }
}
