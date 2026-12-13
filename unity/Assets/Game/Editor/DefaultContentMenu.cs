using PinballRpg.Data;
using UnityEditor;
using UnityEngine;

namespace PinballRpg.EditorTools
{
    /// PinballRpg > Create Default Content: saves the built-in characters, enemies,
    /// stage and tuning as editable assets. GameRoot loads Resources/CombatSetup automatically.
    public static class DefaultContentMenu
    {
        const string ContentDir = "Assets/Game/Content";
        const string SetupPath = "Assets/Game/Resources/CombatSetup.asset";

        [MenuItem("PinballRpg/Create Default Content")]
        static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<CombatSetup>(SetupPath) != null)
            {
                Debug.LogWarning($"[PinballRpg] {SetupPath} already exists; not overwriting it. Delete it first to regenerate.");
                return;
            }

            EnsureFolder("Assets/Game", "Content");
            EnsureFolder(ContentDir, "Characters");
            EnsureFolder(ContentDir, "Enemies");
            EnsureFolder("Assets/Game", "Resources");

            var setup = DefaultContent.Create(out var enemies);
            foreach (var e in enemies) AssetDatabase.CreateAsset(e, $"{ContentDir}/Enemies/{e.name}.asset");
            foreach (var st in setup.stages) AssetDatabase.CreateAsset(st, $"{ContentDir}/{st.name}.asset");
            foreach (var c in setup.roster.characters) AssetDatabase.CreateAsset(c, $"{ContentDir}/Characters/{c.name}.asset");
            AssetDatabase.CreateAsset(setup.roster, $"{ContentDir}/Roster.asset");
            AssetDatabase.CreateAsset(setup.banner, $"{ContentDir}/{setup.banner.name}.asset");
            foreach (var b in setup.banners) AssetDatabase.CreateAsset(b, $"{ContentDir}/{b.name}.asset");
            setup.tuning.name = "PhysicsTuning";
            AssetDatabase.CreateAsset(setup.tuning, $"{ContentDir}/PhysicsTuning.asset");
            AssetDatabase.CreateAsset(setup, SetupPath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = setup;
            Debug.Log($"[PinballRpg] Default content saved under {ContentDir} and {SetupPath}.");
        }

        [MenuItem("PinballRpg/Reset Profile (delete save)")]
        static void ResetProfile()
        {
            PinballRpg.Runtime.ProfileStore.Delete();
            Debug.Log("[PinballRpg] Profile deleted; a new one is created on next Play.");
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
