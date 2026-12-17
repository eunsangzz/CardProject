#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class ArmorySetupEditor
{
    private const string SourcePrefabPath = "Assets/Prefab/Prefab/Forge.prefab";
    private const string ArmoryPrefabPath = "Assets/Prefab/Prefab/Armory.prefab";

    private static readonly string[] ScenePaths =
    {
        "Assets/Scenes/Tuto.unity"
    };

    static ArmorySetupEditor()
    {
        EditorApplication.delayCall += InstallOnEditorLoad;
    }

    [MenuItem("Tools/Card Project/Install Armory")]
    public static void InstallArmory()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ArmorySetup] Exit Play Mode before installing.");
            return;
        }

        if (HasDirtyOpenScene())
        {
            Debug.LogWarning("[ArmorySetup] Save open scenes before installing the Armory.");
            return;
        }

        var armoryPrefab = EnsureArmoryPrefab();
        if (armoryPrefab == null) return;

        var previousSetup = EditorSceneManager.GetSceneManagerSetup();

        try
        {
            foreach (string scenePath in ScenePaths)
            {
                if (!File.Exists(scenePath)) continue;
                InstallIntoScene(scenePath, armoryPrefab);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArmorySetup] Armory prefab installation complete.");
        }
        finally
        {
            if (previousSetup != null && previousSetup.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
        }
    }

    private static void InstallOnEditorLoad()
    {
        if (EditorApplication.isCompiling ||
            EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (IsInstallationComplete()) return;
        InstallArmory();
    }

    private static GameObject EnsureArmoryPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ArmoryPrefabPath) == null)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath) == null)
            {
                Debug.LogError($"[ArmorySetup] Source prefab not found: {SourcePrefabPath}");
                return null;
            }

            if (!AssetDatabase.CopyAsset(SourcePrefabPath, ArmoryPrefabPath))
            {
                Debug.LogError("[ArmorySetup] Failed to copy the Forge prefab.");
                return null;
            }
        }

        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ArmoryPrefabPath);
        try
        {
            bool changed = prefabRoot.name != "Armory";
            prefabRoot.name = "Armory";

            var identity = prefabRoot.GetComponent<CardIdentity>();
            if (identity == null)
            {
                identity = prefabRoot.AddComponent<CardIdentity>();
                changed = true;
            }

            if (identity.cardId != CardId.Armory)
            {
                identity.InitializeNew(CardId.Armory);
                changed = true;
            }

            if (changed)
            {
                EndingAssetsBuilder.ApplyCard(prefabRoot, CardId.Armory);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ArmoryPrefabPath);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        return AssetDatabase.LoadAssetAtPath<GameObject>(ArmoryPrefabPath);
    }

    private static bool IsInstallationComplete()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ArmoryPrefabPath) == null)
            return false;

        foreach (string scenePath in ScenePaths)
        {
            if (!File.Exists(scenePath)) continue;

            string sceneText = File.ReadAllText(scenePath);
            string guid = AssetDatabase.AssetPathToGUID(ArmoryPrefabPath);
            if (!sceneText.Contains(guid)) return false;
        }

        return true;
    }

    private static bool HasDirtyOpenScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
                return true;
        }

        return false;
    }

    private static void InstallIntoScene(string scenePath, GameObject armoryPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        bool changed = false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (CardFactory factory in root.GetComponentsInChildren<CardFactory>(true))
                changed |= EnsureFactoryEntry(factory, armoryPrefab);
        }

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static bool EnsureFactoryEntry(CardFactory factory, GameObject armoryPrefab)
    {
        var serializedFactory = new SerializedObject(factory);
        SerializedProperty entries = serializedFactory.FindProperty("entries");

        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("id").intValue != (int)CardId.Armory) continue;

            SerializedProperty prefabProperty = entry.FindPropertyRelative("prefab");
            if (prefabProperty.objectReferenceValue == armoryPrefab) return false;

            prefabProperty.objectReferenceValue = armoryPrefab;
            serializedFactory.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        int newIndex = entries.arraySize;
        entries.InsertArrayElementAtIndex(newIndex);
        SerializedProperty newEntry = entries.GetArrayElementAtIndex(newIndex);
        newEntry.FindPropertyRelative("id").intValue = (int)CardId.Armory;
        newEntry.FindPropertyRelative("prefab").objectReferenceValue = armoryPrefab;
        serializedFactory.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

}
#endif
