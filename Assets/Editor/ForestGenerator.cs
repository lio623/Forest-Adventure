using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

/// <summary>
/// 一键随机生成森林。
/// 用法：菜单 Tools > 森林。
/// 生成的树放在 Forest_Generated 下，地面装饰放在 ForestDecor_Generated 下，
/// 河岸装饰放在 RiverbankDecor_Generated 下，三者相互独立，
/// 可分别清除或 Ctrl+Z 撤销。
/// </summary>
public static class ForestGenerator
{
    const string GeneratedRootName = "Forest_Generated";
    const string DecorRootName = "ForestDecor_Generated";
    const string RiverbankRootName = "RiverbankDecor_Generated";
    const string FbxDir = "Assets/Models/nature-kit/Models/FBX format/";

    // 道路两侧留空范围：道路宽度约 5 米，这里再向外留 1.3 米
    const float RoadClearHalfWidth = 3.8f;

    // 河道及河岸范围（Z 轴），此范围内不生成树
    const float RiverZMin = 5.4f;
    const float RiverZMax = 10.6f;

    // 整片森林的 Z 轴范围
    const float ForestZMin = -28f;
    const float ForestZMax = 28f;

    // 地面装饰：离道路边缘更近一些，但不要铺到路面上
    const float DecorRoadClearHalfWidth = 2.9f;
    const float DecorY = 0.02f;

    // 河岸装饰：沿 RiverBank_A / RiverBank_B 顶面生成，避开桥和道路
    const float RiverbankMinAbsX = 3.2f;
    const float RiverbankMaxAbsX = 28.5f;
    const int RiverbankGrassPerZone = 15;

    // 靠近道路的一圈和更外侧的一圈
    const float InnerXMin = 4.0f;
    const float InnerXMax = 11.5f;
    const float OuterXMin = 12.5f;
    const float OuterXMax = 24.0f;

    // 树与树之间的最小距离
    const float InnerSpacing = 2.4f;
    const float OuterSpacing = 3.0f;

    // 缩放范围（现有树基本是 2 倍，这里保持相近风格）
    const float InnerScaleMin = 1.5f;
    const float InnerScaleMax = 2.2f;
    const float OuterScaleMin = 2.0f;
    const float OuterScaleMax = 2.9f;

    // 内圈：灌木、小树、中型树
    static readonly string[] InnerTreeNames =
    {
        "tree_pineSmallA", "tree_pineSmallB", "tree_simple", "tree_fat",
        "tree_oak", "tree_pineRoundB", "tree_default"
    };

    // 外圈：高大松树，作为背景
    static readonly string[] OuterTreeNames =
    {
        "tree_pineTallA", "tree_pineTallB", "tree_pineTallC",
        "tree_pineDefaultA", "tree_pineDefaultB", "tree_detailed", "tree_cone"
    };

    // 这些位置附近不要生成树（起点路牌、起点、终点）
    static readonly Vector2[] AvoidPoints =
    {
        new Vector2(3f, -23f),
        new Vector2(0f, -25f),
        new Vector2(0f, 25f)
    };
    static readonly float[] AvoidRadii = { 2.4f, 2.8f, 2.8f };

    // 地面装饰模型
    static readonly string[] GrassNames =
    {
        "grass", "grass_large", "grass_leafs", "grass_leafsLarge"
    };

    static readonly string[] FlowerNames =
    {
        "flower_redA", "flower_redB", "flower_redC",
        "flower_yellowA", "flower_yellowB", "flower_yellowC",
        "flower_purpleA", "flower_purpleB", "flower_purpleC"
    };

    static readonly string[] MushroomNames =
    {
        "mushroom_red", "mushroom_redGroup", "mushroom_redTall",
        "mushroom_tan", "mushroom_tanGroup", "mushroom_tanTall"
    };

    static readonly string[] SmallRockNames =
    {
        "rock_smallA", "rock_smallB", "rock_smallC", "rock_smallD",
        "rock_smallE", "rock_smallF", "rock_smallG", "rock_smallH",
        "rock_smallI", "rock_smallFlatA", "rock_smallFlatB", "rock_smallFlatC",
        "rock_smallTopA", "rock_smallTopB"
    };

    static readonly string[] LargeRockNames =
    {
        "rock_largeA", "rock_largeB", "rock_largeC",
        "rock_largeD", "rock_largeE", "rock_largeF",
        "rock_tallA", "rock_tallB", "rock_tallC", "rock_tallD",
        "rock_tallE", "rock_tallF", "rock_tallG", "rock_tallH",
        "rock_tallI", "rock_tallJ"
    };

    [MenuItem("Tools/森林/随机生成树林（标准 约72棵）")]
    static void GenerateStandard() => Generate(innerPerSide: 20, outerPerSide: 16);

    [MenuItem("Tools/森林/随机生成树林（稀疏 约36棵）")]
    static void GenerateSparse() => Generate(innerPerSide: 10, outerPerSide: 8);

    [MenuItem("Tools/森林/随机生成树林（茂密 约100棵）")]
    static void GenerateDense() => Generate(innerPerSide: 28, outerPerSide: 22);

    [MenuItem("Tools/森林/清除随机生成的树林")]
    static void ClearGenerated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("提示", "请先退出 Play 模式。", "确定");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        Transform oldRoot = FindGeneratedRoot(scene);
        if (oldRoot == null)
        {
            Debug.Log("[ForestGenerator] 场景里没有找到 " + GeneratedRootName + "。");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("清除随机生成的树林");
        Undo.DestroyObjectImmediate(oldRoot.gameObject);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ForestGenerator] 已清除 " + GeneratedRootName + "。");
    }

    [MenuItem("Tools/森林/一键随机生成草、花、石头、蘑菇")]
    static void GenerateGroundDecor()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("提示", "请先退出 Play 模式。", "确定");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
            return;

        List<GameObject> grassPrefabs = LoadPrefabs(GrassNames);
        List<GameObject> flowerPrefabs = LoadPrefabs(FlowerNames);
        List<GameObject> mushroomPrefabs = LoadPrefabs(MushroomNames);
        List<GameObject> smallRockPrefabs = LoadPrefabs(SmallRockNames);
        List<GameObject> largeRockPrefabs = LoadPrefabs(LargeRockNames);

        if (grassPrefabs.Count == 0 && flowerPrefabs.Count == 0 &&
            mushroomPrefabs.Count == 0 && smallRockPrefabs.Count == 0 &&
            largeRockPrefabs.Count == 0)
        {
            Debug.LogError(
                "[ForestGenerator] 没有找到任何地面装饰模型，请确认路径存在：\n" + FbxDir);
            return;
        }

        Random.InitState(unchecked(Environment.TickCount * 37 + 2026));

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("随机生成地面装饰");

        // 重复点击时只替换上一次生成的装饰，不动场景里手动放的东西
        Transform oldRoot = FindGeneratedRoot(scene, DecorRootName);
        if (oldRoot != null)
            Undo.DestroyObjectImmediate(oldRoot.gameObject);

        List<Vector2> treePositions = CollectExistingTreePositions(scene);
        List<Vector2> occupied = new List<Vector2>();

        GameObject root = new GameObject(DecorRootName);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(root, "随机生成地面装饰");

        int grassCount = PlaceDecorBand(
            root.transform, "Grass", grassPrefabs, occupied, treePositions,
            80, 2.9f, 11.0f, 0.45f, 1.2f, 2.0f, 0.4f);

        int flowerCount = PlaceDecorBand(
            root.transform, "Flowers", flowerPrefabs, occupied, treePositions,
            40, 2.9f, 10.0f, 0.7f, 1.0f, 1.7f, 0.4f);

        int mushroomCount = PlaceDecorBand(
            root.transform, "Mushrooms", mushroomPrefabs, occupied, treePositions,
            16, 3.2f, 11.0f, 1.0f, 1.0f, 1.8f, 0.5f);

        int smallRockCount = PlaceDecorBand(
            root.transform, "SmallRocks", smallRockPrefabs, occupied, treePositions,
            18, 2.9f, 11.0f, 1.3f, 1.4f, 2.5f, 0.8f);

        int largeRockCount = PlaceDecorBand(
            root.transform, "LargeRocks", largeRockPrefabs, occupied, treePositions,
            4, 4.0f, 15.0f, 2.5f, 1.0f, 1.6f, 1.5f);

        int created = grassCount + flowerCount + mushroomCount +
                      smallRockCount + largeRockCount;

        if (created == 0)
        {
            Undo.DestroyObjectImmediate(root);
            Undo.CollapseUndoOperations(undoGroup);
            Debug.LogWarning("[ForestGenerator] 没有成功生成任何地面装饰。");
            return;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        Debug.Log(string.Format(
            "[ForestGenerator] 地面装饰生成完成：草 {0}、花 {1}、蘑菇 {2}、小石头 {3}、大石头 {4}，对象在 {5} 下。",
            grassCount, flowerCount, mushroomCount, smallRockCount, largeRockCount, DecorRootName));
    }

    [MenuItem("Tools/森林/清除随机生成的地面装饰")]
    static void ClearGroundDecor()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("提示", "请先退出 Play 模式。", "确定");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        Transform oldRoot = FindGeneratedRoot(scene, DecorRootName);
        if (oldRoot == null)
        {
            Debug.Log("[ForestGenerator] 场景里没有找到 " + DecorRootName + "。");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("清除随机生成的地面装饰");
        Undo.DestroyObjectImmediate(oldRoot.gameObject);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ForestGenerator] 已清除 " + DecorRootName + "。");
    }

    [MenuItem("Tools/森林/河岸边生成草")]
    static void GenerateRiverbankDecor()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("提示", "请先退出 Play 模式。", "确定");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
            return;

        List<GameObject> grassPrefabs = LoadPrefabs(GrassNames);
        if (grassPrefabs.Count == 0)
        {
            Debug.LogError(
                "[ForestGenerator] 没有找到草的模型，请确认路径存在：\n" + FbxDir);
            return;
        }

        // 优先读取场景里 RiverBank_A / RiverBank_B 的实际包围盒，找不到时用默认值
        GetBankBounds(scene, out Bounds southBank, out Bounds northBank);

        Random.InitState(unchecked(Environment.TickCount * 41 + 2026));

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("生成河岸装饰");

        Transform oldRoot = FindGeneratedRoot(scene, RiverbankRootName);
        if (oldRoot != null)
            Undo.DestroyObjectImmediate(oldRoot.gameObject);

        List<Vector2> treePositions = CollectExistingTreePositions(scene);
        List<Vector2> occupied = new List<Vector2>();

        GameObject root = new GameObject(RiverbankRootName);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(root, "生成河岸装饰");

        Transform grassGroup = CreateGroup(root.transform, "Grass");

        int grassCount = 0;

        // 南岸、北岸，各生成左右两段；X 靠近桥的区域留空
        for (int bankIndex = 0; bankIndex < 2; bankIndex++)
        {
            Bounds bank = bankIndex == 0 ? southBank : northBank;

            for (int side = -1; side <= 1; side += 2)
            {
                grassCount += PlaceBankBand(
                    grassGroup, grassPrefabs, occupied, treePositions, bank, side,
                    RiverbankGrassPerZone, 0.55f, 1.0f, 1.8f, 0.01f, 0.4f);
            }
        }

        int created = grassCount;
        if (created == 0)
        {
            Undo.DestroyObjectImmediate(root);
            Undo.CollapseUndoOperations(undoGroup);
            Debug.LogWarning("[ForestGenerator] 没有成功生成河岸装饰。");
            return;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        Debug.Log(string.Format(
            "[ForestGenerator] 河岸装饰生成完成：草 {0}，对象在 {1} 下。",
            grassCount, RiverbankRootName));
    }

    [MenuItem("Tools/森林/清除河岸边的草")]
    static void ClearRiverbankDecor()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("提示", "请先退出 Play 模式。", "确定");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        Transform oldRoot = FindGeneratedRoot(scene, RiverbankRootName);
        if (oldRoot == null)
        {
            Debug.Log("[ForestGenerator] 场景里没有找到 " + RiverbankRootName + "。");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("清除河岸装饰");
        Undo.DestroyObjectImmediate(oldRoot.gameObject);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[ForestGenerator] 已清除 " + RiverbankRootName + "。");
    }

    static void Generate(int innerPerSide, int outerPerSide)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("提示", "请先退出 Play 模式。", "确定");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
            return;

        List<GameObject> innerPrefabs = LoadPrefabs(InnerTreeNames);
        List<GameObject> outerPrefabs = LoadPrefabs(OuterTreeNames);
        if (innerPrefabs.Count == 0 || outerPrefabs.Count == 0)
        {
            Debug.LogError(
                "[ForestGenerator] 没有找到树木模型，请确认路径存在：\n" + FbxDir);
            return;
        }

        Random.InitState(unchecked(Environment.TickCount * 31 + innerPerSide * 97 + outerPerSide));

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("随机生成树林");

        // 重复点击时先移除上一次生成的结果，不触碰场景里已有的树
        Transform oldRoot = FindGeneratedRoot(scene);
        if (oldRoot != null)
            Undo.DestroyObjectImmediate(oldRoot.gameObject);

        // 场景里已有的树也参与碰撞检测，避免新树和旧树重叠
        List<Vector2> occupied = CollectExistingTreePositions(scene);

        GameObject root = new GameObject(GeneratedRootName);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(root, "随机生成树林");

        int created = 0;

        // 左右两侧分别生成内圈和外圈
        for (int side = -1; side <= 1; side += 2)
        {
            created += PlaceBand(
                root.transform, innerPrefabs, occupied, side,
                InnerXMin, InnerXMax, innerPerSide,
                InnerSpacing, InnerScaleMin, InnerScaleMax);

            created += PlaceBand(
                root.transform, outerPrefabs, occupied, side,
                OuterXMin, OuterXMax, outerPerSide,
                OuterSpacing, OuterScaleMin, OuterScaleMax);
        }

        if (created == 0)
        {
            Undo.DestroyObjectImmediate(root);
            Undo.CollapseUndoOperations(undoGroup);
            Debug.LogWarning("[ForestGenerator] 没有成功生成任何树，请检查场景范围和避让设置。");
            return;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        Debug.Log(string.Format(
            "[ForestGenerator] 已生成 {0} 棵树（目标 {1} 棵），对象在 {2} 下。",
            created, (innerPerSide + outerPerSide) * 2, GeneratedRootName));
    }

    static List<GameObject> LoadPrefabs(string[] names)
    {
        List<GameObject> result = new List<GameObject>();
        foreach (string name in names)
        {
            string path = FbxDir + name + ".fbx";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
                result.Add(prefab);
            else
                Debug.LogWarning("[ForestGenerator] 找不到模型：" + path);
        }
        return result;
    }

    static int PlaceDecorBand(
        Transform parent,
        string groupName,
        List<GameObject> prefabs,
        List<Vector2> occupied,
        List<Vector2> treePositions,
        int count,
        float xMin,
        float xMax,
        float spacing,
        float scaleMin,
        float scaleMax,
        float treeClearRadius)
    {
        if (prefabs.Count == 0 || count <= 0)
            return 0;

        GameObject groupObject = new GameObject(groupName);
        groupObject.transform.SetParent(parent, false);
        groupObject.transform.localPosition = Vector3.zero;
        groupObject.transform.localRotation = Quaternion.identity;
        groupObject.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(groupObject, "随机生成地面装饰");

        int placed = 0;

        for (int i = 0; i < count; i++)
        {
            bool found = false;
            Vector2 position = Vector2.zero;

            for (int attempt = 0; attempt < 200; attempt++)
            {
                int side = Random.value < 0.5f ? -1 : 1;
                float x = Random.Range(xMin, xMax) * side;
                float z = Random.Range(ForestZMin, ForestZMax);

                // 不要生成在河道里
                if (z > RiverZMin && z < RiverZMax)
                    continue;

                Vector2 candidate = new Vector2(x, z);

                if (IsInDecorAvoidArea(candidate))
                    continue;

                if (IsTooClose(candidate, occupied, spacing))
                    continue;

                if (IsTooClose(candidate, treePositions, treeClearRadius))
                    continue;

                position = candidate;
                found = true;
                break;
            }

            if (!found)
                continue;

            GameObject prefab = prefabs[Random.Range(0, prefabs.Count)];
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, groupObject.transform) as GameObject;
            if (instance == null)
                continue;

            instance.transform.localPosition = new Vector3(position.x, DecorY, position.y);
            instance.transform.localRotation =
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            float scale = Random.Range(scaleMin, scaleMax);
            instance.transform.localScale = new Vector3(scale, scale, scale);

            Undo.RegisterCreatedObjectUndo(instance, "随机生成地面装饰");

            occupied.Add(position);
            placed++;
        }

        if (placed == 0)
            Undo.DestroyObjectImmediate(groupObject);

        return placed;
    }

    static bool IsTooClose(Vector2 candidate, List<Vector2> points, float radius)
    {
        if (radius <= 0f)
            return false;

        float radiusSqr = radius * radius;
        foreach (Vector2 point in points)
        {
            if ((candidate - point).sqrMagnitude < radiusSqr)
                return true;
        }
        return false;
    }

    static bool IsInDecorAvoidArea(Vector2 p)
    {
        // 不要生成在路面上，但可以贴近路边
        if (Mathf.Abs(p.x) < DecorRoadClearHalfWidth)
            return true;

        // 起点路牌、起点、终点附近留空，半径比树小一些
        for (int i = 0; i < AvoidPoints.Length; i++)
        {
            float radius = AvoidRadii[i] * 0.6f;
            if ((p - AvoidPoints[i]).sqrMagnitude < radius * radius)
                return true;
        }

        return false;
    }

    static Transform CreateGroup(Transform parent, string groupName)
    {
        GameObject group = new GameObject(groupName);
        group.transform.SetParent(parent, false);
        group.transform.localPosition = Vector3.zero;
        group.transform.localRotation = Quaternion.identity;
        group.transform.localScale = Vector3.one;
        Undo.RegisterCreatedObjectUndo(group, "生成河岸装饰");
        return group.transform;
    }

    static void GetBankBounds(Scene scene, out Bounds southBank, out Bounds northBank)
    {
        // 默认值对应当前场景的 RiverBank_A / RiverBank_B
        southBank = new Bounds(
            new Vector3(0f, 0.145f, 5.8f),
            new Vector3(60f, 0.09f, 0.3f));
        northBank = new Bounds(
            new Vector3(0f, 0.145f, 10.2f),
            new Vector3(60f, 0.09f, 0.3f));

        bool hasSouth = false;
        bool hasNorth = false;

        foreach (Renderer renderer in Resources.FindObjectsOfTypeAll<Renderer>())
        {
            if (renderer == null || renderer.gameObject.scene != scene)
                continue;

            if (renderer.gameObject.name == "RiverBank_A")
            {
                southBank = renderer.bounds;
                hasSouth = true;
            }
            else if (renderer.gameObject.name == "RiverBank_B")
            {
                northBank = renderer.bounds;
                hasNorth = true;
            }
        }

        if (!hasSouth)
            Debug.LogWarning("[ForestGenerator] 没找到 RiverBank_A，河岸生成使用默认南岸范围。");
        if (!hasNorth)
            Debug.LogWarning("[ForestGenerator] 没找到 RiverBank_B，河岸生成使用默认北岸范围。");
    }

    static int PlaceBankBand(
        Transform parent,
        List<GameObject> prefabs,
        List<Vector2> occupied,
        List<Vector2> treePositions,
        Bounds bank,
        int side,
        int count,
        float spacing,
        float scaleMin,
        float scaleMax,
        float yOffset,
        float treeClearRadius)
    {
        if (prefabs.Count == 0 || count <= 0)
            return 0;

        int placed = 0;

        for (int i = 0; i < count; i++)
        {
            bool found = false;
            Vector2 position = Vector2.zero;

            for (int attempt = 0; attempt < 200; attempt++)
            {
                float x = Random.Range(RiverbankMinAbsX, RiverbankMaxAbsX) * side;

                // 只在河岸立方体的顶面范围内生成
                float zMin = bank.min.z + 0.03f;
                float zMax = bank.max.z - 0.03f;
                if (zMax <= zMin)
                    continue;

                float z = Random.Range(zMin, zMax);
                Vector2 candidate = new Vector2(x, z);

                if (IsTooClose(candidate, occupied, spacing))
                    continue;

                if (IsTooClose(candidate, treePositions, treeClearRadius))
                    continue;

                position = candidate;
                found = true;
                break;
            }

            if (!found)
                continue;

            GameObject prefab = prefabs[Random.Range(0, prefabs.Count)];
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null)
                continue;

            // 站在河岸顶面上
            float y = bank.max.y + yOffset;
            instance.transform.position = new Vector3(position.x, y, position.y);
            instance.transform.rotation =
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            float scale = Random.Range(scaleMin, scaleMax);
            instance.transform.localScale = new Vector3(scale, scale, scale);

            Undo.RegisterCreatedObjectUndo(instance, "生成河岸装饰");

            occupied.Add(position);
            placed++;
        }

        return placed;
    }

    static int PlaceBand(
        Transform parent,
        List<GameObject> prefabs,
        List<Vector2> occupied,
        int side,
        float xMin,
        float xMax,
        int count,
        float spacing,
        float scaleMin,
        float scaleMax)
    {
        int placed = 0;

        for (int i = 0; i < count; i++)
        {
            bool found = false;
            Vector2 position = Vector2.zero;

            for (int attempt = 0; attempt < 200; attempt++)
            {
                float x = Random.Range(xMin, xMax) * side;
                float z = Random.Range(ForestZMin, ForestZMax);

                // 河道范围内不种树
                if (z > RiverZMin && z < RiverZMax)
                    continue;

                Vector2 candidate = new Vector2(x, z);

                if (IsInAvoidArea(candidate))
                    continue;

                bool tooClose = false;
                foreach (Vector2 other in occupied)
                {
                    if ((candidate - other).sqrMagnitude < spacing * spacing)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose)
                    continue;

                position = candidate;
                found = true;
                break;
            }

            if (!found)
                continue;

            GameObject prefab = prefabs[Random.Range(0, prefabs.Count)];
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null)
                continue;

            instance.transform.localPosition = new Vector3(position.x, 0f, position.y);
            instance.transform.localRotation =
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            float scale = Random.Range(scaleMin, scaleMax);
            instance.transform.localScale = new Vector3(scale, scale, scale);

            TryAddTreeCollider(instance);
            Undo.RegisterCreatedObjectUndo(instance, "随机生成树林");

            occupied.Add(position);
            placed++;
        }

        return placed;
    }

    static void TryAddTreeCollider(GameObject instance)
    {
        if (instance.GetComponentInChildren<Collider>() != null)
            return;

        CapsuleCollider capsule = instance.AddComponent<CapsuleCollider>();
        capsule.direction = 1;
        capsule.center = new Vector3(0f, 0.6f, 0f);
        capsule.radius = 0.3f;
        capsule.height = 1.2f;
    }

    static bool IsInAvoidArea(Vector2 p)
    {
        // 道路中间一定不能有树
        if (Mathf.Abs(p.x) < RoadClearHalfWidth)
            return true;

        for (int i = 0; i < AvoidPoints.Length; i++)
        {
            if ((p - AvoidPoints[i]).sqrMagnitude < AvoidRadii[i] * AvoidRadii[i])
                return true;
        }

        return false;
    }

    static List<Vector2> CollectExistingTreePositions(Scene scene)
    {
        List<Vector2> positions = new List<Vector2>();

        foreach (GameObject rootObject in scene.GetRootGameObjects())
            CollectTreePositionsRecursive(rootObject.transform, positions);

        return positions;
    }

    static void CollectTreePositionsRecursive(Transform t, List<Vector2> positions)
    {
        if (t.name.StartsWith("tree_", StringComparison.OrdinalIgnoreCase))
            positions.Add(new Vector2(t.position.x, t.position.z));

        for (int i = 0; i < t.childCount; i++)
            CollectTreePositionsRecursive(t.GetChild(i), positions);
    }

    static Transform FindGeneratedRoot(Scene scene)
    {
        return FindGeneratedRoot(scene, GeneratedRootName);
    }

    static Transform FindGeneratedRoot(Scene scene, string rootName)
    {
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            Transform found = FindDeep(rootObject.transform, rootName);
            if (found != null)
                return found;
        }
        return null;
    }

    static Transform FindDeep(Transform t, string targetName)
    {
        if (t.name == targetName)
            return t;

        for (int i = 0; i < t.childCount; i++)
        {
            Transform found = FindDeep(t.GetChild(i), targetName);
            if (found != null)
                return found;
        }
        return null;
    }
}
