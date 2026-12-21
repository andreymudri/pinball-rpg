using System.Collections.Generic;
using System.Linq;
using PinballRpg.Core;
using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// App shell. Spawns itself into any scene that lacks one, so an empty scene is
    /// enough to play. Owns content, the player profile and the camera, shows the
    /// menus, and creates or destroys a fight on demand.
    /// Content comes from, in order: the `setup` field, Resources/CombatSetup.asset,
    /// or built-in defaults. Loaded assets are never modified at runtime.
    public class GameRoot : MonoBehaviour
    {
        [SerializeField] CombatSetup setup;

        public CombatSetup Setup => setup;
        public RosterDef Roster { get; private set; }
        /// Every summon banner, in Summon-screen order; `Banner` is the one being viewed.
        public List<BannerDef> Banners { get; private set; }
        public int BannerIndex { get; private set; }
        public BannerDef Banner => Banners[BannerIndex];

        public void ShowBanner(int index) => BannerIndex = Mathf.Clamp(index, 0, Banners.Count - 1);
        public ProfileData Profile { get; private set; }
        public bool InBattle => director != null;
        /// Stages in play order: the setup's list, or just its single stage.
        public List<StageDef> Stages { get; private set; }
        public int SelectedStage { get; private set; }
        public StageDef CurrentStage => Stages[SelectedStage];
        StageDef fightStage;
        bool advanceOnHome;

        const int ControlsHintFights = 3;
        readonly IRandom rng = new SystemRandom();
        CombatDirector director;
        CombatHud hud;
        MenuUi menu;
        Camera cam;
        Vector3 camHome;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoSpawn()
        {
            if (FindAnyObjectByType<GameRoot>() != null) return;
            new GameObject("GameRoot").AddComponent<GameRoot>();
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 120f;

            if (setup == null) setup = Resources.Load<CombatSetup>("CombatSetup");
            if (setup == null) setup = DefaultContent.Create();
            if (!IsValid(setup, out string why))
            {
                Debug.LogError($"[GameRoot] Combat setup '{setup.name}' is invalid: {why}. Using built-in defaults.");
                setup = DefaultContent.Create();
            }
            // Setups saved before the roster existed: fall back to the built-in roster and banner.
            Roster = setup.roster != null ? setup.roster : DefaultContent.Roster();
            Banners = new List<BannerDef> { setup.banner != null ? setup.banner : DefaultContent.Banner(Roster) };
            if (setup.banners != null)
                foreach (var b in setup.banners)
                    if (b != null && !Banners.Contains(b)) Banners.Add(b);

            Profile = ProfileStore.LoadOrCreate(() =>
                ProfileRules.NewProfile(setup.party.Where(c => c != null).Select(c => (c.id, c.stars))));

            RefreshDaily();

            Stages = setup.stages != null ? setup.stages.Where(st => st != null && st.waves.Count > 0).ToList() : new List<StageDef>();
            if (Stages.Count == 0) Stages.Add(setup.stage);
            SelectedStage = StageRules.FurthestUnlocked(StageIds(), Profile.clearedStages);

            SetupCamera();
            Sfx.Init(gameObject);
            menu = gameObject.AddComponent<MenuUi>();
            menu.Root = this;
        }

        // ---- menu actions ------------------------------------------------------

        public CharacterDef Character(string id) => Roster.Find(id);

        public int LimitBreakOf(string id) => ProfileRules.Find(Profile, id)?.limitBreak ?? 0;

        public int LevelOf(string id) => Mathf.Max(1, ProfileRules.Find(Profile, id)?.level ?? 1);

        public List<CharacterDef> PartyDefs() =>
            Profile.party.Select(Character).Where(c => c != null).ToList();

        /// Returns null if the player can't afford it.
        public List<PullOutcome> Summon(int count)
        {
            var byStars = new Dictionary<int, IReadOnlyList<string>>();
            foreach (int s in Banner.Rules.Stars) byStars[s] = Roster.IdsWithStars(s);
            var result = SummonRules.Summon(Profile, Banner.id, Banner.Rules,
                s => byStars.TryGetValue(s, out var ids) ? ids : null, Banner.FeaturedIds(), rng, count);
            if (result != null)
            {
                ProfileStore.Save(Profile);
                Debug.Log($"[summon] {count}x -> {string.Join(", ", result.Select(r => $"{r.UnitId}({r.Stars}*,{r.Kind})"))} glimmer={Profile.glimmer}");
            }
            return result;
        }

        /// Starts today's missions if the local date changed since they were made.
        public void RefreshDaily()
        {
            if (DailyRules.Refresh(Profile, DailyRules.DayKey(System.DateTime.Now))) ProfileStore.Save(Profile);
        }

        /// Pays a finished daily mission (index), or the all-three bonus (index -1). Returns the glimmer paid.
        public int ClaimDaily(int index)
        {
            int paid = index < 0 ? DailyRules.ClaimBonus(Profile) : DailyRules.Claim(Profile, index);
            if (paid > 0) ProfileStore.Save(Profile);
            return paid;
        }

        public List<string> StageIds() => Stages.Select(st => st.id).ToList();

        public bool IsStageUnlocked(int index) => StageRules.IsUnlocked(StageIds(), index, Profile.clearedStages);

        public bool SelectStage(int index)
        {
            if (!IsStageUnlocked(index)) return false;
            SelectedStage = index;
            return true;
        }

        public bool SetParty(IList<string> ids)
        {
            if (!ProfileRules.TrySetParty(Profile, ids)) return false;
            ProfileStore.Save(Profile);
            return true;
        }

        public void StartBattle()
        {
            if (director != null) return;
            var party = PartyDefs();
            if (party.Count == 0) party = setup.party.Where(c => c != null).ToList();

            // A runtime-only setup, so the loaded asset is never modified.
            var fight = ScriptableObject.CreateInstance<CombatSetup>();
            fight.name = "RuntimeFight";
            fight.tuning = setup.tuning;
            fightStage = CurrentStage;
            fight.stage = fightStage;
            fight.party = party.ToArray();

            director = new GameObject("Combat").AddComponent<CombatDirector>();
            director.Begin(fight, c => ProfileRules.UnitStatMultiplier(ProfileRules.Find(Profile, c.id)));
            director.Finished += OnFightFinished;
            var fx = director.gameObject.AddComponent<FxSystem>();
            fx.Init(cam);
            director.Fx = fx;
            var perf = director.gameObject.AddComponent<PerfMonitor>();
            perf.Fx = fx;
            perf.Director = director;
            hud = director.gameObject.AddComponent<CombatHud>();
            hud.ShowDevStats = GameSettings.DevStats;
            // The controls are never explained anywhere else: show them in the first few fights.
            GameSettings.FightsStarted++;
            hud.ShowControlsHint = GameSettings.FightsStarted <= ControlsHintFights;
            hud.Director = director;
            hud.Fx = fx;
            hud.Perf = perf;
            hud.OnRetry = () => { EndBattle(); StartBattle(); };
            hud.OnHome = GoHome;
            director.PowerInput.IsBlocked = hud.IsOverHud;
            menu.enabled = false;
        }

        public void EndBattle()
        {
            if (director == null) return;
            director.ReleaseRuntimeAssets();
            Destroy(director.Setup);   // the RuntimeFight made in StartBattle, not the loaded asset
            Destroy(director.gameObject);
            director = null;
            hud = null;
            cam.transform.position = camHome;
            menu.enabled = true;
        }

        // Retry replays the same stage; going Home after a first clear moves the selection
        // to the newly unlocked stage.
        void GoHome()
        {
            // Select first: EndBattle re-enables the menu, which rebuilds from the selection.
            if (advanceOnHome) SelectedStage = StageRules.FurthestUnlocked(StageIds(), Profile.clearedStages);
            advanceOnHome = false;
            EndBattle();
        }

        void OnFightFinished(CombatOutcome outcome)
        {
            string stageId = fightStage.id;
            bool firstClear = outcome == CombatOutcome.Victory && !Profile.clearedStages.Contains(stageId);
            float hpFraction = (float)director.Health.Current / director.Health.Max;
            int reward = RewardRules.ForFight(outcome, firstClear, hpFraction);
            Sfx.Play(outcome == CombatOutcome.Victory ? Sfx.Cue.Victory : Sfx.Cue.Defeat, 0.9f, 0f);
            ProfileRules.Earn(Profile, reward);

            // Every party member in the fight gets the same XP.
            int xp = LevelRules.XpForFight(outcome, Stages.IndexOf(fightStage));
            var levelUps = new List<string>();
            foreach (var m in director.Party)
            {
                var unit = ProfileRules.Find(Profile, m.Def.id);
                int gained = LevelRules.AddXp(unit, xp);
                if (gained > 0) levelUps.Add($"{m.Def.displayName} Lv {unit.level}");
            }
            if (firstClear) Profile.clearedStages.Add(stageId);
            DailyRules.Refresh(Profile, DailyRules.DayKey(System.DateTime.Now));
            DailyRules.Record(Profile, new FightTally(outcome == CombatOutcome.Victory, director.Kills,
                director.SkillsUsed, director.Combo.Best));
            ProfileStore.Save(Profile);
            advanceOnHome |= firstClear;
            int next = Stages.IndexOf(fightStage) + 1;
            if (outcome == CombatOutcome.Victory && next < Stages.Count && IsStageUnlocked(next))
                hud.OnNext = () =>
                {
                    advanceOnHome = false;
                    EndBattle();
                    SelectStage(next);
                    StartBattle();
                };
            hud.ResultExtra = $"+{reward} glimmer{(firstClear ? " (first clear!)" : "")}   +{xp} XP" +
                              (levelUps.Count > 0 ? $"\nLevel up: {string.Join(", ", levelUps)}" : "");
            Debug.Log($"[profile] reward={reward} first_clear={firstClear} glimmer={Profile.glimmer}");
        }

        // ---- setup ------------------------------------------------------------

        static bool IsValid(CombatSetup s, out string why)
        {
            why = null;
            if (s.tuning == null) why = "no physics tuning";
            else if (s.stage == null) why = "no stage";
            else if (s.stage.waves.Count == 0) why = "stage has no waves";
            else if (s.party == null || System.Array.TrueForAll(s.party, c => c == null)) why = "party is empty";
            return why == null;
        }

        void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
            FrameField();
        }

        /// Fits the field between the combat HUD's bands for this screen shape (FieldFraming).
        void FrameField()
        {
            var framing = FieldFraming.For(cam.aspect);
            cam.orthographicSize = framing.OrthoSize(cam.aspect);
            camHome = framing.CameraPosition;
            cam.transform.position = camHome;
        }

        void Update()
        {
            // Between fights only: the fight's screen shake moves the camera around camHome.
            if (cam != null && director == null) FrameField();

            // Android back arrives as Escape with the legacy input manager.
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (hud != null) hud.Back();
                else if (menu != null && menu.enabled) menu.Back();
            }
        }
    }
}
