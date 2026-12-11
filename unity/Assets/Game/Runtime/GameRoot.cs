using System.Linq;
using PinballRpg.Core;
using PinballRpg.Data;
using UnityEngine;

namespace PinballRpg.Runtime
{
    /// Entry point. Spawns itself into any scene that lacks one, so an empty
    /// scene is enough to play. Content comes from, in order: the `setup` field,
    /// Resources/CombatSetup.asset, or built-in defaults.
    public class GameRoot : MonoBehaviour
    {
        [SerializeField] CombatSetup setup;

        CombatDirector director;
        CombatHud hud;
        ProfileData profile;
        Camera cam;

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

            profile = ProfileStore.LoadOrCreate(() =>
                ProfileRules.NewProfile(setup.party.Where(c => c != null).Select(c => (c.id, c.stars))));

            SetupCamera();
            director = new GameObject("Combat").AddComponent<CombatDirector>();
            director.Begin(setup, c => ProfileRules.Find(profile, c.id)?.limitBreak ?? 0);
            director.Finished += OnFightFinished;
            var fx = director.gameObject.AddComponent<FxSystem>();
            fx.Init(cam);
            director.Fx = fx;
            var perf = director.gameObject.AddComponent<PerfMonitor>();
            perf.Fx = fx;
            perf.Director = director;
            hud = director.gameObject.AddComponent<CombatHud>();
            hud.Director = director;
            hud.Fx = fx;
            hud.Perf = perf;
            director.PowerInput.IsBlocked = hud.IsOverHud;
        }

        void OnFightFinished(CombatOutcome outcome)
        {
            string stageId = setup.stage.id;
            bool firstClear = outcome == CombatOutcome.Victory && !profile.clearedStages.Contains(stageId);
            float hpFraction = (float)director.Health.Current / director.Health.Max;
            int reward = RewardRules.ForFight(outcome, firstClear, hpFraction);
            ProfileRules.Earn(profile, reward);
            if (firstClear) profile.clearedStages.Add(stageId);
            ProfileStore.Save(profile);
            hud.ResultExtra = $"+{reward} glimmer{(firstClear ? " (first clear!)" : "")}   total {profile.glimmer}";
            Debug.Log($"[profile] reward={reward} first_clear={firstClear} glimmer={profile.glimmer}");
        }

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
            cam.transform.position = new Vector3(PxSpace.FieldWidth * PxSpace.Scale / 2f, -PxSpace.FieldHeight * PxSpace.Scale / 2f, -10f);
        }

        void Update()
        {
            // Keep the full field width visible on tall phones.
            if (cam != null)
                cam.orthographicSize = Mathf.Max(PxSpace.FieldHeight * PxSpace.Scale / 2f,
                    PxSpace.FieldWidth * PxSpace.Scale / 2f / cam.aspect);
        }
    }
}
