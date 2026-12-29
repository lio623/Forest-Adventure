using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// 路线 B 生成器。
/// 布局：分岔平台右侧 → 森林入口 → 森林迷宫 → 隐藏陷阱 → 地下寻宝区 → 宝藏 B。
/// 菜单：Tools > 关卡工具 > 路线B > 按设计稿重建路线B
/// </summary>
public static class RouteBBuilder
{
    public const string Version = "2026-12-29-9";

    const string ScenePath = "Assets/Scenes/GameLevel1.scene";
    const string ModelDir = "Assets/Models/nature-kit/Models/FBX format/";
    const string CoinPrefabPath = "Assets/Prefabs/Collectibles/Coin.prefab";
    const string CrystalPrefabPath = "Assets/Prefabs/Collectibles/Crystal.prefab";
    const string BuildRootName = "__Route_B_UnderConstruction";

    static Material roadMat;
    static Material grassMat;
    static Material caveFloorMat;
    static Material caveWallMat;
    static Material gateStoneMat;
    static Material woodMat;
    static Material woodDarkMat;
    static Material signPaperMat;
    static Material pillarRedMat;
    static Material pillarBlueMat;
    static Material pillarYellowMat;
    static Material crystalMat;
    static GameObject coinPrefab;
    static GameObject crystalPrefab;
    static CameraFollow cameraFollow;
    static StringBuilder report;

    static string ReportPath
    {
        get
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/RouteB_build_report.txt"));
        }
    }

    [MenuItem("Tools/关卡工具/路线B/按设计稿重建路线B")]
    public static void RebuildRouteBMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("无法重建", "请先退出 Play 模式。", "确定");
            return;
        }

        Scene active = SceneManager.GetActiveScene();
        if (!string.Equals(active.path, ScenePath, StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog(
                "请先打开场景",
                "请先打开 " + ScenePath + "，再重建路线 B。",
                "确定");
            return;
        }

        if (!EditorUtility.DisplayDialog(
                "重建路线 B",
                "会删除场景中现有的 “Route_B” 并按其设计稿重新生成整条路线。\n" +
                "路线 A、分岔平台和主路不会改动。",
                "重建", "取消"))
            return;

        string result = RebuildRouteB(true);
        Debug.Log("[RouteBBuilder]\n" + result);
    }

    /// <summary>
    /// 供命令行/自动化调用。会打开 GameLevel1、重建路线 B 并保存场景。
    /// </summary>
    public static void BuildBatch()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            string result = RebuildRouteB(true);
            Debug.Log("[RouteBBuilder]\n" + result);
            if (result.Contains("ERROR:"))
            {
                Debug.LogError("[RouteBBuilder] 路线 B 生成失败。");
                EditorApplication.Exit(1);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// 供脚本调用。saveScene=false 时只生成，不写场景文件。
    /// </summary>
    public static string RebuildRouteB(bool saveScene)
    {
        report = new StringBuilder();
        GameObject buildRoot = null;
        bool oldRemoved = false;

        try
        {
            LoadAssets();
            buildRoot = BuildRoute();

            // 新路线全部构建成功后再删除旧路线，避免中途失败丢失旧版本。
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject rootObject in scene.GetRootGameObjects())
            {
                if (rootObject == buildRoot)
                    continue;

                if (rootObject.name == "Route_B" || rootObject.name == "Route B")
                {
                    Object.DestroyImmediate(rootObject);
                    oldRemoved = true;
                }
            }

            buildRoot.name = "Route_B";
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = buildRoot;

            if (saveScene)
            {
                if (!EditorSceneManager.SaveScene(scene))
                    throw new Exception("场景保存失败。");
                AssetDatabase.SaveAssets();
                report.AppendLine("scene saved: " + ScenePath);
            }
        }
        catch (Exception e)
        {
            report.AppendLine("ERROR: " + e);
            Debug.LogException(e);
            if (buildRoot != null)
            {
                // 旧 Route_B 还在时，删除没搭完的新路线；
                // 旧 Route_B 已经被替换时保留新路线，交给用户保存。
                if (!oldRemoved)
                    Object.DestroyImmediate(buildRoot);
            }
            else
            {
                // BuildRoute 中途抛异常时 buildRoot 还没有赋值，这里兜底清理半成品。
                Scene activeScene = SceneManager.GetActiveScene();
                foreach (GameObject rootObject in activeScene.GetRootGameObjects())
                {
                    if (rootObject.name == BuildRootName)
                        Object.DestroyImmediate(rootObject);
                }
            }
            if (oldRemoved)
                report.AppendLine("注意：旧 Route_B 已被删除，当前场景可能未保存。");
        }

        WriteReport();
        return report.ToString();
    }

    // ---------------------------------------------------------------------
    // 资源
    // ---------------------------------------------------------------------

    static void LoadAssets()
    {
        roadMat = RequireMaterial("Assets/Materials/Mat_Road.mat");
        grassMat = RequireMaterial("Assets/Materials/Mat_Grass.mat");
        caveFloorMat = RequireMaterial("Assets/Materials/RouteA/Mat_RouteA_WoodDark.mat");
        woodDarkMat = caveFloorMat;
        woodMat = RequireMaterial("Assets/Materials/RouteA/Mat_RouteA_Wood.mat");
        crystalMat = RequireMaterial("Assets/Materials/Mat_Crystal.mat");

        // 地下岩壁单独复制一份深灰色材质，避免改动路线 A 正在使用的材质。
        EnsureFolder("Assets/Materials", "RouteB");
        caveWallMat = CreateOrUpdateMaterialCopy(
            roadMat, "Assets/Materials/RouteB/Mat_B_CaveRock.mat",
            new Color(0.16f, 0.15f, 0.14f, 1f), 0.05f);
        gateStoneMat = CreateOrUpdateMaterialCopy(
            roadMat, "Assets/Materials/RouteB/Mat_B_StoneGate.mat",
            new Color(0.38f, 0.35f, 0.30f, 1f), 0.06f);
        signPaperMat = CreateOrUpdateMaterialCopy(
            roadMat, "Assets/Materials/RouteB/Mat_B_SignPaper.mat",
            new Color(0.98f, 0.94f, 0.82f, 1f), 0.06f);
        pillarRedMat = CreateOrUpdateMaterialCopy(
            roadMat, "Assets/Materials/RouteB/Mat_B_PillarRed.mat",
            new Color(0.75f, 0.14f, 0.12f, 1f), 0.15f);
        pillarBlueMat = CreateOrUpdateMaterialCopy(
            roadMat, "Assets/Materials/RouteB/Mat_B_PillarBlue.mat",
            new Color(0.12f, 0.35f, 0.85f, 1f), 0.15f);
        pillarYellowMat = CreateOrUpdateMaterialCopy(
            roadMat, "Assets/Materials/RouteB/Mat_B_PillarYellow.mat",
            new Color(0.95f, 0.78f, 0.18f, 1f), 0.15f);

        coinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoinPrefabPath);
        if (coinPrefab == null)
            throw new Exception("找不到金币预制体: " + CoinPrefabPath);

        crystalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CrystalPrefabPath);
        if (crystalPrefab == null)
            throw new Exception("找不到水晶预制体: " + CrystalPrefabPath);

        cameraFollow = Object.FindObjectOfType<CameraFollow>();
    }

    static Material RequireMaterial(string path)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
            throw new Exception("找不到材质: " + path);
        return mat;
    }

    static void EnsureFolder(string parent, string name)
    {
        string path = parent + "/" + name;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, name);
    }

    static Material CreateOrUpdateMaterialCopy(
        Material source, string path, Color color, float glossiness)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(source);
            mat.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", color);
        if (mat.HasProperty("_Glossiness"))
            mat.SetFloat("_Glossiness", glossiness);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------------
    // 主流程
    // ---------------------------------------------------------------------

    static GameObject BuildRoute()
    {
        Scene scene = SceneManager.GetActiveScene();

        // 清理上一次生成失败可能留下的半成品。
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == BuildRootName)
                Object.DestroyImmediate(rootObject);
        }

        GameObject root = new GameObject(BuildRootName);
        Transform rootTransform = root.transform;
        rootTransform.position = Vector3.zero;
        rootTransform.rotation = Quaternion.identity;
        rootTransform.localScale = Vector3.one;

        Transform forestEntrance = NewChild(rootTransform, "Forest_Entrance");
        Transform forestMaze = NewChild(rootTransform, "Forest_Maze");
        Transform trapArea = NewChild(rootTransform, "Trap_Area");
        Transform underground = NewChild(rootTransform, "Underground");
        Transform treasureB = NewChild(rootTransform, "Treasure_B");

        report.AppendLine("路线 B：起点为分岔平台右侧入口垫 (5.4, 0.1, 28.2)");

        BuildForestEntrance(forestEntrance);
        BuildForestMaze(forestMaze);
        UndergroundParts undergroundParts = BuildUnderground(underground);
        BuildTrapArea(trapArea, undergroundParts);
        BuildTreasureB(treasureB);

        report.AppendLine("根物体：Route_B（全部分组保持零位、缩放 1）");
        return root;
    }

    // ---------------------------------------------------------------------
    // 森林入口
    // ---------------------------------------------------------------------

    static void BuildForestEntrance(Transform parent)
    {
        // 北侧补一块草地，现有 Plane 只铺到 z=30。
        CreateBox("Forest_Ground_North", parent,
            new Vector3(14f, -0.06f, 32.5f), new Vector3(22f, 0.1f, 6f), grassMat);

        CreateRoad("Road_01", parent, new Vector3(8.9f, 0.05f, 28.2f), new Vector3(7f, 0.1f, 3f));
        CreateRoad("Road_02", parent, new Vector3(12.4f, 0.05f, 25.2f), new Vector3(3f, 0.1f, 6f));
        CreateRoad("Road_03", parent, new Vector3(16.4f, 0.05f, 22.2f), new Vector3(8f, 0.1f, 3f));

        CreateJoint("Road_Joint_01", parent, new Vector3(12.4f, 0.052f, 28.2f), 3.1f);
        CreateJoint("Road_Joint_02", parent, new Vector3(12.4f, 0.052f, 22.2f), 3.1f);

        Transform trees = NewChild(parent, "Trees");
        AddTree(trees, "Tree_E_L1", "tree_pineTallA", 7.0f, 31.2f, 2.4f, 18f);
        AddTree(trees, "Tree_E_L2", "tree_default", 9.1f, 31.8f, 2.7f, 142f);
        AddTree(trees, "Tree_E_L3", "tree_cone", 10.9f, 30.5f, 2.2f, 251f);
        AddTree(trees, "Tree_E_Turn", "tree_oak", 14.3f, 30.6f, 3.2f, 77f);
        // 相机固定在玩家南侧后方；入口这一段是东西走向，
        // 正南侧的大树会挡镜头，所以这里换成矮树，高的遮挡交给北侧。
        AddTree(trees, "Tree_E_R1", "tree_small", 6.0f, 25.2f, 0.9f, 205f);
        AddTree(trees, "Tree_E_R2", "tree_small", 8.2f, 25.3f, 1.0f, 330f);
        AddTree(trees, "Tree_E_R3", "tree_small", 10.6f, 25.5f, 0.9f, 110f);
        AddTree(trees, "Tree_E_R4", "tree_cone", 14.6f, 24.8f, 1.4f, 44f);
        AddTree(trees, "Tree_E_R5", "tree_small", 16.2f, 26.4f, 1.5f, 276f);

        Transform rocks = NewChild(parent, "Rocks");
        AddRock(rocks, "Rock_E_01", "rock_largeA", 7.9f, 31.0f, 1.8f, 20f);
        AddRock(rocks, "Rock_E_02", "rock_largeD", 11.8f, 31.0f, 2.2f, 110f);
        AddRock(rocks, "Rock_E_03", "rock_largeC", 14.9f, 29.6f, 1.6f, 240f);
        AddRock(rocks, "Rock_E_04", "rock_largeB", 8.8f, 25.0f, 1.6f, 310f);
        AddRock(rocks, "Rock_E_05", "rock_largeF", 15.6f, 25.7f, 2.0f, 70f);

        Transform signs = NewChild(parent, "Signs");
        CreateSign(signs, "Sign_ForestEntrance", new Vector3(16.8f, 0f, 24.3f), 0f,
            "前方是被遗忘的森林，\n寻找金币留下的线索。", 3.0f, 1.3f, 84);

        report.AppendLine("森林入口：道路 7/6/8 m，树 9 棵，岩石 5 块，木牌 1 块");
    }

    // ---------------------------------------------------------------------
    // 森林迷宫
    // ---------------------------------------------------------------------

    static void BuildForestMaze(Transform parent)
    {
        // 扩展后的迷宫需要一块更大的草地区域。
        CreateBox("Forest_Ground_East", parent,
            new Vector3(31.5f, -0.07f, 26.5f), new Vector3(27f, 0.1f, 25f), grassMat);

        // 区域2：F1 左侧的死路（宽路 + 尽头巨石 + 金币）
        CreateRoad("Road_Left", parent,
            new Vector3(20.4f, 0.05f, 24.1f), new Vector3(3.6f, 0.1f, 3.8f));
        CreateRoad("Dead_End", parent,
            new Vector3(20.4f, 0.05f, 28.0f), new Vector3(4f, 0.1f, 4f));
        CreateJoint("Road_Joint_Maze", parent, new Vector3(20.4f, 0.052f, 22.2f), 3.7f);
        CreateJoint("Road_Joint_DeadEnd", parent, new Vector3(20.4f, 0.052f, 26.0f), 4.0f);

        // F1 的正确路线：向东、向北、再向东，经过石门
        CreatePathX(parent, "Main_01", 20.4f, 26.4f, 22.2f, 2.2f);
        CreatePathZ(parent, "Main_02", 26.4f, 22.2f, 25.2f, 2.2f);
        CreatePathX(parent, "Main_03", 26.4f, 32.6f, 25.2f, 2.2f);
        CreateJoint("Joint_Main_01", parent, new Vector3(26.4f, 0.052f, 22.2f), 2.4f);
        CreateJoint("Joint_Main_02", parent, new Vector3(26.4f, 0.052f, 25.2f), 2.4f);
        CreateJoint("Joint_Main_F2", parent, new Vector3(32.6f, 0.052f, 25.2f), 2.4f);

        // 区域3：三色石柱 + 石门
        BuildStoneGate(parent);
        BuildRouteBCheckpoint(parent);

        // 区域4：F2 北侧的木屋死路
        CreatePathZ(parent, "Cabin_Path", 32.6f, 25.2f, 30.0f, 2.4f);
        CreateRoad("Cabin_Yard", parent,
            new Vector3(32.6f, 0.05f, 32.0f), new Vector3(4f, 0.1f, 4f));
        CreateJoint("Joint_CabinYard", parent, new Vector3(32.6f, 0.052f, 30.0f), 2.6f);
        BuildBrokenCabin(parent);

        // 区域5：F2 后的金币线索区和环形岔路 F4
        CreatePathX(parent, "Clue_Path", 32.6f, 34.5f, 25.2f, 2.0f);
        CreatePathZ(parent, "Loop_N1", 34.5f, 25.2f, 28.0f, 1.2f);
        CreatePathX(parent, "Loop_N2", 34.5f, 36.2f, 28.0f, 1.2f);
        CreatePathZ(parent, "Loop_N3", 36.2f, 27.0f, 28.0f, 1.2f);
        CreatePathZ(parent, "Loop_S1", 34.5f, 22.8f, 25.2f, 1.2f);
        CreatePathX(parent, "Loop_S2", 34.5f, 36.2f, 22.8f, 1.2f);
        CreatePathZ(parent, "Loop_S3", 36.2f, 22.8f, 27.0f, 1.2f);
        CreatePathX(parent, "Loop_Exit", 36.2f, 37.7f, 27.0f, 1.8f);
        CreateJoint("Joint_Loop_F4", parent, new Vector3(34.5f, 0.052f, 25.2f), 2.2f);
        CreateJoint("Joint_Loop_N1", parent, new Vector3(34.5f, 0.052f, 28.0f), 1.5f);
        CreateJoint("Joint_Loop_N2", parent, new Vector3(36.2f, 0.052f, 28.0f), 1.5f);
        CreateJoint("Joint_Loop_C", parent, new Vector3(36.2f, 0.052f, 27.0f), 2.0f);
        CreateJoint("Joint_Loop_S1", parent, new Vector3(34.5f, 0.052f, 22.8f), 1.5f);
        CreateJoint("Joint_Loop_S2", parent, new Vector3(36.2f, 0.052f, 22.8f), 1.5f);
        CreateJoint("Joint_F3", parent, new Vector3(37.7f, 0.052f, 27.0f), 2.0f);

        // F3 的普通路：假陷阱死路
        CreatePathZ(parent, "Fake_Path", 37.7f, 27.0f, 31.0f, 1.8f);
        CreateRoad("Fake_Trap_Yard", parent,
            new Vector3(37.7f, 0.05f, 32.5f), new Vector3(3f, 0.1f, 3f));
        CreateJoint("Joint_FakeYard", parent, new Vector3(37.7f, 0.052f, 31.0f), 2.0f);
        BuildFakeTrap(parent);

        // 区域6：两块巨石之间的隐藏通道，以及隐藏路内部的环岔 F5
        CreatePathX(parent, "Hidden_Path", 37.7f, 41.1f, 27.0f, 1.8f);
        CreatePathX(parent, "Hidden_Loop_E", 41.1f, 42.5f, 27.0f, 1.8f);
        CreatePathZ(parent, "Hidden_Loop_East", 42.5f, 20.0f, 27.0f, 1.8f);
        CreatePathX(parent, "Hidden_Loop_SE", 41.2f, 42.5f, 20.0f, 1.8f);
        CreatePathZ(parent, "Hidden_Loop_West", 41.1f, 22.0f, 27.0f, 1.8f);
        CreateJoint("Joint_Hidden_F5", parent, new Vector3(41.1f, 0.052f, 27.0f), 2.0f);
        CreateJoint("Joint_Hidden_NE", parent, new Vector3(42.5f, 0.052f, 27.0f), 1.9f);
        CreateJoint("Joint_Hidden_SE", parent, new Vector3(42.5f, 0.052f, 20.0f), 1.9f);
        CreateJoint("Joint_Hidden_ClearE", parent, new Vector3(41.2f, 0.052f, 20.0f), 1.9f);

        // 区域7：压力板机关 + 最终陷阱 + 通往陷阱的最终道路
        BuildPlatePuzzle(parent);
        CreatePathZ(parent, "Final_Path_S", 39.2f, 15.4f, 18.0f, 2.2f);
        CreatePathX(parent, "Final_Path_W", 27.4f, 39.2f, 15.4f, 2.2f);
        CreateJoint("Joint_Final_Corner", parent, new Vector3(39.2f, 0.052f, 15.4f), 2.4f);

        // 树木
        Transform trees = NewChild(parent, "Trees");
        AddTree(trees, "Tree_M_DeadL", "tree_default", 17.9f, 30.4f, 2.4f, 140f);
        AddTree(trees, "Tree_M_DeadR", "tree_default", 23.0f, 30.5f, 2.4f, 225f);
        AddTree(trees, "Tree_M_A2_L1", "tree_default", 17.8f, 28.8f, 2.2f, 30f);
        AddTree(trees, "Tree_M_A2_L2", "tree_small", 22.7f, 24.4f, 1.8f, 190f);
        AddTree(trees, "Tree_M_A2_L3", "tree_cone", 18.2f, 25.7f, 1.9f, 260f);
        AddTree(trees, "Tree_M_Main_N1", "tree_default", 23.0f, 24.5f, 2.4f, 70f);
        AddTree(trees, "Tree_M_Main_N2", "tree_cone", 24.8f, 23.8f, 2.2f, 320f);
        AddTree(trees, "Tree_M_Main_S1", "tree_small", 21.9f, 20.3f, 0.9f, 155f);
        AddTree(trees, "Tree_M_Main_S2", "tree_small", 24.4f, 20.4f, 0.9f, 35f);
        AddTree(trees, "Tree_M_Gate_N1", "tree_pineTallA", 30.9f, 29.4f, 2.4f, 160f);
        AddTree(trees, "Tree_M_Gate_N2", "tree_default", 28.3f, 29.8f, 2.0f, 45f);
        AddTree(trees, "Tree_M_Gate_S1", "tree_small", 29.2f, 20.4f, 0.9f, 260f);
        AddTree(trees, "Tree_M_Gate_S2", "tree_small", 31.2f, 21.0f, 0.9f, 110f);
        AddTree(trees, "Tree_M_Cabin_L1", "tree_default", 31.0f, 27.2f, 2.0f, 15f);
        AddTree(trees, "Tree_M_Cabin_L2", "tree_small", 31.1f, 29.2f, 1.6f, 65f);
        AddTree(trees, "Tree_M_Cabin_BL", "tree_pineTallA", 30.2f, 31.2f, 2.4f, 130f);
        AddTree(trees, "Tree_M_Cabin_BR", "tree_default", 35.0f, 30.9f, 2.2f, 290f);
        AddTree(trees, "Tree_M_Cabin_TL", "tree_oak", 30.2f, 34.0f, 2.6f, 20f);
        AddTree(trees, "Tree_M_Cabin_TR", "tree_cone", 35.0f, 34.0f, 2.2f, 170f);
        AddTree(trees, "Tree_M_Loop_N1", "tree_default", 33.7f, 29.5f, 2.2f, 80f);
        AddTree(trees, "Tree_M_Loop_N2", "tree_pineTallA", 35.3f, 29.8f, 2.2f, 215f);
        AddTree(trees, "Tree_M_Loop_S", "tree_small", 35.3f, 20.9f, 1.2f, 310f);
        AddTree(trees, "Tree_M_Fake_L", "tree_default", 35.7f, 30.0f, 2.2f, 45f);
        AddTree(trees, "Tree_M_Fake_R", "tree_cone", 41.9f, 30.9f, 1.8f, 200f);
        AddTree(trees, "Tree_M_Fake_TL", "tree_small", 35.4f, 33.3f, 1.4f, 260f);
        AddTree(trees, "Tree_M_Fake_TR", "tree_small", 39.9f, 33.3f, 1.4f, 25f);
        AddTree(trees, "Tree_M_Hidden_N", "tree_small", 42.1f, 28.6f, 1.8f, 130f);
        AddTree(trees, "Tree_M_Hidden_NE", "tree_default", 43.2f, 29.5f, 2.0f, 50f);
        AddTree(trees, "Tree_M_F5_E1", "tree_default", 44.0f, 25.7f, 2.0f, 105f);
        AddTree(trees, "Tree_M_F5_E2", "tree_cone", 44.0f, 21.8f, 1.8f, 275f);
        AddTree(trees, "Tree_M_Plate_W", "tree_default", 36.0f, 21.6f, 2.0f, 35f);
        AddTree(trees, "Tree_M_Plate_SW", "tree_cone", 36.1f, 18.4f, 1.6f, 300f);
        AddTree(trees, "Tree_M_Plate_E", "tree_default", 44.0f, 19.2f, 2.0f, 210f);
        AddTree(trees, "Tree_M_Final_N1", "tree_default", 30.4f, 18.1f, 2.2f, 25f);
        AddTree(trees, "Tree_M_Final_N2", "tree_cone", 33.2f, 18.0f, 2.2f, 250f);
        AddTree(trees, "Tree_M_Final_N3", "tree_default", 35.6f, 17.9f, 2.0f, 140f);

        // 岩石
        Transform rocks = NewChild(parent, "Rocks");
        AddRock(rocks, "Rock_M_DeadEnd", "rock_largeF", 20.4f, 30.25f, 3.2f, 15f);
        AddRock(rocks, "Rock_M_DeadL", "rock_largeA", 18.3f, 29.7f, 1.6f, 120f);
        AddRock(rocks, "Rock_M_DeadR", "rock_largeC", 22.5f, 29.7f, 1.8f, 220f);
        AddRock(rocks, "Rock_M_A2", "rock_largeE", 17.7f, 23.2f, 1.4f, 270f);
        AddRock(rocks, "Rock_M_Gate_S", "rock_largeF", 29.2f, 20.6f, 1.8f, 110f);
        AddRock(rocks, "Rock_M_Cabin_1", "rock_largeB", 30.4f, 35.0f, 1.6f, 20f);
        AddRock(rocks, "Rock_M_Cabin_2", "rock_largeD", 34.8f, 35.2f, 1.8f, 210f);
        AddRock(rocks, "Rock_M_Hidden_S", "rock_largeF", 40.0f, 24.7f, 2.0f, 45f);
        AddRock(rocks, "Rock_M_Hidden_N", "rock_largeD", 40.0f, 29.3f, 2.0f, 200f);
        AddRock(rocks, "Rock_M_Fake_Barrier", "rock_largeF", 37.7f, 35.8f, 2.8f, 20f);
        AddRock(rocks, "Rock_M_Final_S1", "rock_largeA", 30.5f, 13.4f, 1.2f, 30f);
        AddRock(rocks, "Rock_M_Final_S2", "rock_largeC", 34.4f, 13.3f, 1.4f, 160f);
        AddRock(rocks, "Rock_M_Final_S3", "rock_largeB", 36.8f, 13.5f, 1.2f, 280f);
        AddRock(rocks, "Rock_M_Final_N1", "rock_largeB", 31.9f, 17.4f, 1.2f, 70f);
        AddRock(rocks, "Rock_M_Final_N2", "rock_largeA", 34.6f, 17.3f, 1.2f, 260f);

        // 灌木和小草用于隐藏通道入口和相机侧装饰
        Transform bushes = NewChild(parent, "Bushes");
        AddBush(bushes, "Bush_Hidden_S", "plant_bushLarge", 39.4f, 26.2f, 0.7f, 20f);
        AddBush(bushes, "Bush_Hidden_N", "plant_bushLarge", 39.4f, 27.8f, 0.7f, 160f);
        AddBush(bushes, "Bush_Final_S1", "plant_bushLarge", 30.2f, 13.7f, 0.7f, 40f);
        AddBush(bushes, "Bush_Final_S2", "plant_bushLarge", 32.8f, 13.6f, 0.7f, 190f);
        AddBush(bushes, "Bush_Final_S3", "plant_bushLarge", 36.2f, 13.6f, 0.7f, 300f);
        AddBush(bushes, "Bush_Main_S1", "plant_bush", 22.3f, 20.9f, 0.8f, 10f);
        AddBush(bushes, "Bush_Main_S2", "plant_bush", 25.0f, 21.0f, 0.8f, 200f);

        // 金币线索
        Transform coins = NewChild(parent, "Coins");
        AddCoin(coins, "Coin_Dead_01", new Vector3(20.4f, 0.85f, 27.5f));
        AddCoin(coins, "Coin_Dead_02", new Vector3(19.6f, 0.85f, 27.7f));
        AddCoin(coins, "Coin_Dead_03", new Vector3(21.2f, 0.85f, 27.7f));
        AddCoin(coins, "Coin_Cabin_01", new Vector3(32.6f, 0.9f, 32.2f));
        AddCoin(coins, "Coin_Cabin_02", new Vector3(32.0f, 0.9f, 32.4f));
        AddCoin(coins, "Coin_Cabin_03", new Vector3(33.2f, 0.9f, 32.1f));
        AddCoin(coins, "Coin_Clue_01", new Vector3(34.3f, 0.85f, 26.4f));
        AddCoin(coins, "Coin_Clue_02", new Vector3(34.3f, 0.85f, 27.0f));
        AddCoin(coins, "Coin_Hidden_01", new Vector3(38.1f, 0.85f, 26.8f));
        AddCoin(coins, "Coin_Hidden_02", new Vector3(38.5f, 0.85f, 27.0f));
        AddCoin(coins, "Coin_Hidden_03", new Vector3(38.9f, 0.85f, 27.2f));
        AddCoin(coins, "Coin_Special_01", new Vector3(39.9f, 0.85f, 26.5f));
        AddCoin(coins, "Coin_Fake_01", new Vector3(37.7f, 0.85f, 32.4f));

        // 蓝色水晶作为隐藏通道附近的提示
        Transform crystals = NewChild(parent, "Crystals");
        AddCrystal(crystals, "Crystal_M_Hidden_1", new Vector3(40.2f, 0.7f, 27.75f));
        AddCrystal(crystals, "Crystal_M_Hidden_2", new Vector3(40.2f, 0.7f, 26.25f));

        report.AppendLine("森林迷宫：7 个区域 / 5 个岔路 / 3 条死路；2 个机关，1 个检查点，树 36 棵，岩石 15 块，金币 13 枚，水晶 2 颗");
    }

    // ---------------------------------------------------------------------
    // 隐藏陷阱
    // ---------------------------------------------------------------------

    static void BuildTrapArea(Transform parent, UndergroundParts undergroundParts)
    {
        CreateBox("Trap_Ground", parent,
            new Vector3(24.4f, 0f, 15.4f), new Vector3(6f, 0.2f, 6f), roadMat);

        Transform trapHole = NewChild(parent, "Trap_Hole");
        trapHole.localPosition = new Vector3(24.4f, 0.10f, 15.4f);
        GameObject fakeGround = CreateBox("Fake_Ground", trapHole,
            Vector3.zero, new Vector3(2.5f, 0.02f, 2.5f), roadMat, false);

        Transform trigger = NewChild(parent, "Trigger");
        trigger.localPosition = new Vector3(24.4f, 0.20f, 15.4f);
        BoxCollider triggerCollider = trigger.gameObject.AddComponent<BoxCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.center = Vector3.zero;
        triggerCollider.size = new Vector3(2.5f, 0.5f, 2.5f);

        HiddenTrap hiddenTrap = trigger.gameObject.AddComponent<HiddenTrap>();
        hiddenTrap.teleportTarget = undergroundParts.arrivalPoint;
        hiddenTrap.undergroundCameraZone = undergroundParts.cameraZone;
        hiddenTrap.fallDelay = 0.25f;
        hiddenTrap.inputLockSeconds = 0.15f;
        hiddenTrap.disableAfterTrigger = true;

        TrapFloorHider hider = trigger.gameObject.AddComponent<TrapFloorHider>();
        hider.fakeFloor = fakeGround;

        Transform trees = NewChild(parent, "Trees");
        // 新迷宫的最终道路从东侧进入陷阱空地。
        // 这里不要放高大的树：主迷宫的相机在玩家南侧，
        // 陷阱区正位于新主路与相机之间，高树会直接挡住镜头。
        AddTree(trees, "Tree_T_3", "tree_default", 21.0f, 13.0f, 2.2f, 115f);
        AddTree(trees, "Tree_T_6", "tree_small", 28.0f, 12.8f, 1.8f, 170f);

        Transform rocks = NewChild(parent, "Rocks");
        AddRock(rocks, "Rock_T_1", "rock_largeB", 20.6f, 15.6f, 1.6f, 125f);
        AddRock(rocks, "Rock_T_2", "rock_largeF", 20.6f, 13.4f, 1.3f, 235f);
        AddRock(rocks, "Rock_T_3", "rock_largeA", 28.0f, 12.7f, 1.3f, 55f);
        AddRock(rocks, "Rock_T_4", "rock_largeC", 22.0f, 19.0f, 1.4f, 345f);

        report.AppendLine("陷阱区：6×6 空地（东侧进路），2.5×2.5 伪装地面，HiddenTrap + TrapFloorHider，树 2 棵，岩石 4 块");
    }

    // ---------------------------------------------------------------------
    // 地下寻宝区
    // ---------------------------------------------------------------------

    class UndergroundParts
    {
        public Transform arrivalPoint;
        public UndergroundCameraZone cameraZone;
    }

    static UndergroundParts BuildUnderground(Transform parent)
    {
        CreateBox("Ground", parent,
            new Vector3(24.4f, -3.10f, 13.8f), new Vector3(15f, 0.2f, 10f), caveFloorMat);
        CreateBox("Ceiling", parent,
            new Vector3(24.4f, -0.40f, 13.8f), new Vector3(15f, 0.4f, 10f), caveWallMat);

        Transform walls = NewChild(parent, "Walls");
        CreateBox("North", walls, new Vector3(24.4f, -1.75f, 19.05f), new Vector3(15f, 2.6f, 0.5f), caveWallMat);
        CreateBox("South", walls, new Vector3(24.4f, -1.75f, 8.55f), new Vector3(15f, 2.6f, 0.5f), caveWallMat);
        CreateBox("West", walls, new Vector3(16.65f, -1.75f, 13.8f), new Vector3(0.5f, 2.6f, 10f), caveWallMat);
        CreateBox("East", walls, new Vector3(32.15f, -1.75f, 13.8f), new Vector3(0.5f, 2.6f, 10f), caveWallMat);

        Transform lights = NewChild(parent, "Lights");
        AddPointLight("Light_Cave_W", lights, new Vector3(19.5f, -1.4f, 13.8f),
            new Color(1f, 0.88f, 0.70f), 10f, 1.5f);
        AddPointLight("Light_Cave_C", lights, new Vector3(24.4f, -1.4f, 13.8f),
            new Color(1f, 0.88f, 0.70f), 12f, 1.5f);
        AddPointLight("Light_Cave_E", lights, new Vector3(29.0f, -1.4f, 11.4f),
            new Color(1f, 0.88f, 0.70f), 9f, 1.5f);

        Transform caveRoad = NewChild(parent, "Cave_Road");
        CreateBox("Arrival_Platform", caveRoad, new Vector3(20.0f, -2.95f, 13.8f), new Vector3(3f, 0.1f, 3f), roadMat);
        CreateBox("Turn_A", caveRoad, new Vector3(22.5f, -2.95f, 13.8f), new Vector3(2f, 0.1f, 2f), roadMat);
        CreateBox("Straight_B", caveRoad, new Vector3(22.5f, -2.95f, 15.5f), new Vector3(2f, 0.1f, 1.4f), roadMat);
        CreateBox("Turn_B", caveRoad, new Vector3(22.5f, -2.95f, 17.2f), new Vector3(2f, 0.1f, 2f), roadMat);
        CreateBox("Straight_C", caveRoad, new Vector3(24.75f, -2.95f, 17.2f), new Vector3(2.5f, 0.1f, 2f), roadMat);
        CreateBox("Turn_C", caveRoad, new Vector3(27.0f, -2.95f, 17.2f), new Vector3(2f, 0.1f, 2f), roadMat);
        CreateBox("Straight_D", caveRoad, new Vector3(27.0f, -2.95f, 14.3f), new Vector3(2f, 0.1f, 3.8f), roadMat);
        CreateBox("Turn_D", caveRoad, new Vector3(27.0f, -2.95f, 11.4f), new Vector3(2f, 0.1f, 2f), roadMat);

        Transform baffles = NewChild(parent, "Baffles");
        CreateBox("Baffle_A", baffles, new Vector3(25.0f, -2.3f, 12.3f), new Vector3(0.4f, 1.4f, 7.0f), caveWallMat);
        CreateBox("Baffle_B", baffles, new Vector3(28.5f, -2.3f, 16.4f), new Vector3(0.4f, 1.4f, 4.8f), caveWallMat);

        Transform rocks = NewChild(parent, "Rocks");
        AddUndergroundRock(rocks, "Rock_U_1", "rock_largeB", 17.8f, 11.4f, 1.8f, 35f);
        AddUndergroundRock(rocks, "Rock_U_2", "rock_largeF", 17.8f, 16.2f, 1.6f, 200f);
        AddUndergroundRock(rocks, "Rock_U_3", "rock_largeD", 31.0f, 16.2f, 1.8f, 125f);
        AddUndergroundRock(rocks, "Rock_U_4", "rock_largeA", 31.0f, 9.8f, 1.5f, 290f);

        Transform crystals = NewChild(parent, "Crystals");
        AddCrystal(crystals, "Crystal_U_1", new Vector3(22.5f, -2.2f, 13.8f));
        AddCrystal(crystals, "Crystal_U_2", new Vector3(24.75f, -2.2f, 17.2f));
        AddCrystal(crystals, "Crystal_U_3", new Vector3(27.0f, -2.2f, 11.4f));

        Transform coins = NewChild(parent, "Coins");
        AddCoin(coins, "Coin_U_1", new Vector3(22.5f, -2.2f, 14.2f));
        AddCoin(coins, "Coin_U_2", new Vector3(24.0f, -2.2f, 17.2f));
        AddCoin(coins, "Coin_U_3", new Vector3(27.0f, -2.2f, 14.4f));

        Transform arrival = NewChild(parent, "Arrival_Point");
        arrival.localPosition = new Vector3(20.0f, -2.78f, 13.8f);

        Transform cameraZoneTransform = NewChild(parent, "Camera_Zone");
        cameraZoneTransform.localPosition = new Vector3(24.4f, -1.7f, 13.8f);
        BoxCollider cameraCollider = cameraZoneTransform.gameObject.AddComponent<BoxCollider>();
        cameraCollider.isTrigger = true;
        cameraCollider.center = Vector3.zero;
        cameraCollider.size = new Vector3(14.5f, 2.2f, 9.5f);

        UndergroundCameraZone cameraZone =
            cameraZoneTransform.gameObject.AddComponent<UndergroundCameraZone>();
        cameraZone.cameraFollow = cameraFollow;
        cameraZone.undergroundOffset = new Vector3(0f, 1.9f, -2.8f);
        cameraZone.undergroundLookAtOffset = new Vector3(0f, 1f, 0f);
        cameraZone.undergroundSmoothSpeed = 7f;
        cameraZone.clampCameraInsideRoom = true;
        cameraZone.cameraClampMin = new Vector3(17.2f, -2.8f, 9.1f);
        cameraZone.cameraClampMax = new Vector3(31.6f, -0.85f, 18.5f);

        report.AppendLine("地下区：15×10×2.4 m，3 盏洞穴灯，3 颗水晶，3 枚金币，2 道矮岩墙");

        return new UndergroundParts
        {
            arrivalPoint = arrival,
            cameraZone = cameraZone,
        };
    }

    // ---------------------------------------------------------------------
    // 宝藏 B
    // ---------------------------------------------------------------------

    static void BuildTreasureB(Transform parent)
    {
        CreateBox("Ground", parent,
            new Vector3(29.7f, -2.95f, 11.4f), new Vector3(3.4f, 0.1f, 2.8f), roadMat);

        Transform coins = NewChild(parent, "Coins");
        AddCoin(coins, "Coin_B_1", new Vector3(29.5f, -2.2f, 12.0f));
        AddCoin(coins, "Coin_B_2", new Vector3(29.0f, -2.2f, 11.4f));
        AddCoin(coins, "Coin_B_3", new Vector3(29.6f, -2.2f, 10.9f));

        Transform chest = NewChild(parent, "Chest");
        chest.localPosition = new Vector3(30.2f, -2.9f, 11.6f);
        chest.localRotation = Quaternion.Euler(0f, -90f, 0f);
        BuildChest(chest);
        AddPointLight("Treasure_Blue_Glow", chest, new Vector3(0f, 1.0f, 0f),
            new Color(0.3f, 0.6f, 1f), 6f, 3f);

        Transform crystals = NewChild(parent, "Crystals");
        AddCrystal(crystals, "Crystal_B_1", new Vector3(29.1f, -2.5f, 12.3f));
        AddCrystal(crystals, "Crystal_B_2", new Vector3(31.0f, -2.5f, 10.7f));

        Transform decorations = NewChild(parent, "Decorations");
        AddDecorativeRock(decorations, "Rock_B_Deco_1", "rock_smallB", 28.6f, -2.9f, 12.4f, 1.0f, 40f);
        AddDecorativeRock(decorations, "Rock_B_Deco_2", "rock_smallC", 31.2f, -2.9f, 10.4f, 1.0f, 220f);

        report.AppendLine("宝藏 B：平台 3.4×2.8 m，蓝色宝箱 1 个，蓝光，金币 3 枚，水晶 2 颗，装饰岩石 2 块");
    }

    static void BuildChest(Transform chestRoot)
    {
        BoxCollider trigger = chestRoot.gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.7f, 0f);
        trigger.size = new Vector3(1.55f, 1.5f, 0.7f);

        // 蓝色箱体，和路线 A 的金色宝箱区分。
        CreateBox("Base", chestRoot, new Vector3(0f, 0.28f, 0f), new Vector3(1.0f, 0.56f, 0.66f), crystalMat, false);
        CreateBox("BaseTrim", chestRoot, new Vector3(0f, 0.04f, 0f), new Vector3(1.08f, 0.08f, 0.74f), caveFloorMat, false);
        CreateBox("FrontBand", chestRoot, new Vector3(0f, 0.28f, 0.335f), new Vector3(1.04f, 0.07f, 0.015f), caveFloorMat, false);
        CreateBox("Lock", chestRoot, new Vector3(0f, 0.35f, 0.348f), new Vector3(0.15f, 0.2f, 0.035f), caveFloorMat, false);

        Transform lidPivot = NewChild(chestRoot, "LidPivot");
        lidPivot.localPosition = new Vector3(0f, 0.56f, -0.33f);
        lidPivot.localRotation = Quaternion.identity;

        CreateBox("Lid", lidPivot, new Vector3(0f, 0.11f, 0.33f), new Vector3(1.04f, 0.22f, 0.7f), crystalMat, false);
        CreateBox("LidTrim", lidPivot, new Vector3(0f, 0.11f, 0.33f), new Vector3(1.08f, 0.06f, 0.74f), caveFloorMat, false);

        TreasureChest chest = chestRoot.gameObject.AddComponent<TreasureChest>();
        chest.lid = lidPivot;
        chest.ending = TreasureEnding.Forest;
    }

    // ---------------------------------------------------------------------
    // 通用构建
    // ---------------------------------------------------------------------

    static Transform NewChild(Transform parent, string name)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    static GameObject CreateBox(
        string name, Transform parent, Vector3 localPosition, Vector3 localScale,
        Material material, bool withCollider = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;
        SetMaterial(go, material);

        if (!withCollider)
            RemoveColliders(go);

        return go;
    }

    static void CreateRoad(string name, Transform parent, Vector3 localPosition, Vector3 localScale)
    {
        CreateBox(name, parent, localPosition, localScale, roadMat);
    }

    static void CreatePathX(
        Transform parent, string name, float xMin, float xMax, float z, float width)
    {
        CreateRoad(name, parent,
            new Vector3((xMin + xMax) * 0.5f, 0.05f, z),
            new Vector3(Mathf.Abs(xMax - xMin), 0.1f, width));
    }

    static void CreatePathZ(
        Transform parent, string name, float x, float zMin, float zMax, float width)
    {
        CreateRoad(name, parent,
            new Vector3(x, 0.05f, (zMin + zMax) * 0.5f),
            new Vector3(width, 0.1f, Mathf.Abs(zMax - zMin)));
    }

    static void CreateJoint(string name, Transform parent, Vector3 localPosition, float diameter)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(diameter, 0.05f, diameter);
        SetMaterial(go, roadMat);

        // 扁圆柱自带的 CapsuleCollider 在非均匀缩放下不太好用，
        // 换成同样大小的方块碰撞，保证路口也能站人。
        CapsuleCollider capsule = go.GetComponent<CapsuleCollider>();
        if (capsule != null)
            Object.DestroyImmediate(capsule);

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(1f, 2f, 1f);
    }

    static void SetMaterial(GameObject go, Material material)
    {
        if (material == null)
            return;

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = material;
    }

    static float SurfaceY(float z)
    {
        // 北侧草地补丁的顶面比 Plane 低 1 cm。
        return z >= 30f ? -0.01f : 0f;
    }

    static void AddTree(
        Transform parent, string name, string model, float x, float z,
        float scale, float yaw)
    {
        GameObject tree = InstantiateModel(
            model, parent, name,
            new Vector3(x, SurfaceY(z), z),
            Quaternion.Euler(0f, yaw, 0f),
            Vector3.one * scale);

        // 和现有主路两侧的树保持一致：保留一根细树干碰撞，不挡镜头。
        RemoveColliders(tree);
        CapsuleCollider cap = tree.AddComponent<CapsuleCollider>();
        cap.radius = 0.3f;
        cap.height = 1.2f;
        cap.center = new Vector3(0f, 0.6f, 0f);
    }

    static void AddRock(
        Transform parent, string name, string model, float x, float z,
        float scale, float yaw)
    {
        GameObject rock = InstantiateModel(
            model, parent, name,
            new Vector3(x, SurfaceY(z), z),
            Quaternion.Euler(0f, yaw, 0f),
            Vector3.one * scale);
        EnsureMeshColliders(rock);
    }

    static void AddUndergroundRock(
        Transform parent, string name, string model, float x, float z,
        float scale, float yaw)
    {
        GameObject rock = InstantiateModel(
            model, parent, name,
            new Vector3(x, -3.0f, z),
            Quaternion.Euler(0f, yaw, 0f),
            Vector3.one * scale);
        EnsureMeshColliders(rock);
    }

    static void AddDecorativeRock(
        Transform parent, string name, string model, float x, float y, float z,
        float scale, float yaw)
    {
        GameObject rock = InstantiateModel(
            model, parent, name,
            new Vector3(x, y, z),
            Quaternion.Euler(0f, yaw, 0f),
            Vector3.one * scale);
        RemoveColliders(rock);
    }

    static GameObject InstantiateModel(
        string modelName, Transform parent, string name,
        Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
    {
        string path = ModelDir + modelName + ".fbx";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
            throw new Exception("找不到模型: " + path);

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (go == null)
            throw new Exception("无法实例化模型: " + path);

        go.name = name;
        go.transform.localPosition = localPosition;
        go.transform.localRotation = localRotation;
        go.transform.localScale = localScale;
        return go;
    }

    static void EnsureMeshColliders(GameObject root)
    {
        if (root.GetComponentsInChildren<Collider>(true).Length > 0)
            return;

        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null)
                continue;

            MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            collider.convex = false;
        }
    }

    static void RemoveColliders(GameObject root)
    {
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(collider);

        foreach (Rigidbody body in root.GetComponentsInChildren<Rigidbody>(true))
            Object.DestroyImmediate(body);
    }

    static void AddCoin(Transform parent, string name, Vector3 localPosition)
    {
        GameObject coin = (GameObject)PrefabUtility.InstantiatePrefab(coinPrefab, parent);
        coin.name = name;
        coin.transform.localPosition = localPosition;
        coin.transform.localRotation = Quaternion.identity;
        coin.transform.localScale = Vector3.one;
    }

    static void AddCrystal(Transform parent, string name, Vector3 localPosition)
    {
        GameObject crystal = (GameObject)PrefabUtility.InstantiatePrefab(crystalPrefab, parent);
        crystal.name = name;
        crystal.transform.localPosition = localPosition;
        crystal.transform.localRotation = Quaternion.identity;
        crystal.transform.localScale = Vector3.one;
    }

    static void AddDecorativeCrystal(Transform parent, string name, Vector3 localPosition)
    {
        GameObject crystal = Object.Instantiate(crystalPrefab, parent);
        crystal.name = name;
        crystal.transform.localPosition = localPosition;
        crystal.transform.localRotation = Quaternion.identity;
        crystal.transform.localScale = Vector3.one * 1.2f;

        CrystalPickup pickup = crystal.GetComponent<CrystalPickup>();
        if (pickup != null)
            Object.DestroyImmediate(pickup);

        RemoveColliders(crystal);
    }

    static GameObject AddPointLight(
        string name, Transform parent, Vector3 localPosition,
        Color color, float range, float intensity)
    {
        Transform lightTransform = NewChild(parent, name);
        lightTransform.localPosition = localPosition;

        Light light = lightTransform.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
        return lightTransform.gameObject;
    }

    // ---------------------------------------------------------------------
    // 迷宫搭建辅助
    // ---------------------------------------------------------------------

    static void AddBush(
        Transform parent, string name, string model, float x, float z,
        float scale, float yaw)
    {
        GameObject bush = InstantiateModel(
            model, parent, name,
            new Vector3(x, SurfaceY(z), z),
            Quaternion.Euler(0f, yaw, 0f),
            Vector3.one * scale);
        RemoveColliders(bush);
    }

    static GameObject CreateWorldLabel(
        Transform parent, string name, string text, Vector3 localPosition,
        float widthMeters, float heightMeters, int fontSize, Color color, bool withShadow)
    {
        // 世界空间路牌使用更高的像素密度：画布单位缩小、字号同步放大，
        // 并让动态字体生成更高分辨率的字形，避免运行时发虚。
        const float canvasScale = 0.0025f;

        GameObject canvasObject = new GameObject(
            name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(WorldSignTextFont));
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = localPosition;
        canvasObject.transform.localRotation = Quaternion.identity;
        canvasObject.transform.localScale = Vector3.one * canvasScale;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(widthMeters / canvasScale, heightMeters / canvasScale);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 1f;
        scaler.dynamicPixelsPerUnit = 2f;

        GameObject textObject = new GameObject(
            "Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        Text label = textObject.GetComponent<Text>();
        label.font = GetBuiltinLegacyFont();
        label.text = text;
        label.fontSize = fontSize;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.supportRichText = false;
        label.lineSpacing = 1.05f;

        if (withShadow)
        {
            Shadow shadow = textObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }

        return canvasObject;
    }

    static Font GetBuiltinLegacyFont()
    {
        try
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
                return font;
        }
        catch
        {
        }

        try
        {
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
        catch
        {
            return null;
        }
    }

    static Transform CreateSign(
        Transform parent, string name, Vector3 localPosition, float yaw,
        string text, float width = 2.4f, float boardHeight = 1.0f, int fontSize = 28)
    {
        Transform root = NewChild(parent, name);
        root.localPosition = localPosition;
        root.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // 木牌底边保持离地 0.9m，牌面加高时整体向上长，不往下压到地面。
        float boardCenterY = 0.9f + boardHeight * 0.5f;
        float postHeight = boardCenterY + boardHeight * 0.5f;
        // 立柱放在牌面外侧，避免从正面挡住牌面左右两端的文字。
        float postX = width * 0.5f + 0.07f;
        CreateBox("Post_L", root, new Vector3(-postX, postHeight * 0.5f, 0f),
            new Vector3(0.18f, postHeight, 0.18f), woodDarkMat, false);
        CreateBox("Post_R", root, new Vector3(postX, postHeight * 0.5f, 0f),
            new Vector3(0.18f, postHeight, 0.18f), woodDarkMat, false);
        CreateBox("Board", root, new Vector3(0f, boardCenterY, 0f),
            new Vector3(width, boardHeight, 0.06f), woodDarkMat, false);
        CreateBox("Paper_Front", root, new Vector3(0f, boardCenterY, -0.041f),
            new Vector3(width - 0.18f, boardHeight - 0.16f, 0.02f), signPaperMat, false);
        CreateBox("Paper_Back", root, new Vector3(0f, boardCenterY, 0.041f),
            new Vector3(width - 0.18f, boardHeight - 0.16f, 0.02f), signPaperMat, false);

        Color ink = new Color(0.03f, 0.025f, 0.02f, 1f);
        float textWidth = width - 0.26f;
        float textHeight = boardHeight - 0.22f;

        CreateWorldLabel(root, "Text_Front", text,
            new Vector3(0f, boardCenterY, -0.061f), textWidth, textHeight, fontSize, ink, false);
        GameObject back = CreateWorldLabel(root, "Text_Back", text,
            new Vector3(0f, boardCenterY, 0.061f), textWidth, textHeight, fontSize, ink, false);
        back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        return root;
    }

    static SequenceSwitch CreatePillarSwitch(
        Transform parent, string name, Vector3 localPosition, Material material,
        SequenceGateController controller, int index, Color lightColor)
    {
        Transform root = NewChild(parent, name);
        root.localPosition = localPosition;

        CreateBox("Base", root, new Vector3(0f, 0.08f, 0f),
            new Vector3(0.9f, 0.16f, 0.9f), gateStoneMat, false);

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        visual.name = "Visual";
        visual.transform.SetParent(root, false);
        visual.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        visual.transform.localScale = new Vector3(0.55f, 1.1f, 0.55f);
        SetMaterial(visual, material);

        Transform trigger = NewChild(root, "Trigger");
        trigger.localPosition = new Vector3(0f, 1.0f, 0f);
        SphereCollider sphere = trigger.gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.center = Vector3.zero;
        sphere.radius = 0.5f;

        SequenceSwitch sequenceSwitch = trigger.gameObject.AddComponent<SequenceSwitch>();
        sequenceSwitch.controller = controller;
        sequenceSwitch.index = index;

        GameObject indicator = AddPointLight(
            "Indicator", root, new Vector3(0f, 2.55f, 0f), lightColor, 4f, 2f);
        indicator.SetActive(false);
        sequenceSwitch.indicator = indicator;
        return sequenceSwitch;
    }

    static SequenceSwitch CreatePlateSwitch(
        Transform parent, string name, Vector3 localPosition,
        SequenceGateController controller, int index, string labelText, Color lightColor)
    {
        Transform root = NewChild(parent, name);
        root.localPosition = localPosition;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        visual.name = "Visual";
        visual.transform.SetParent(root, false);
        visual.transform.localPosition = new Vector3(0f, 0.035f, 0f);
        visual.transform.localScale = new Vector3(1.15f, 0.035f, 1.15f);
        SetMaterial(visual, gateStoneMat);
        // 扁圆柱自带的 CapsuleCollider 会被 Unity 强制撑成球形，
        // 压力板只要有 Trigger 就够，不需要实体碰撞。
        RemoveColliders(visual);

        Transform trigger = NewChild(root, "Trigger");
        trigger.localPosition = new Vector3(0f, 0.3f, 0f);
        SphereCollider sphere = trigger.gameObject.AddComponent<SphereCollider>();
        sphere.isTrigger = true;
        sphere.center = Vector3.zero;
        sphere.radius = 0.55f;

        SequenceSwitch sequenceSwitch = trigger.gameObject.AddComponent<SequenceSwitch>();
        sequenceSwitch.controller = controller;
        sequenceSwitch.index = index;

        GameObject indicator = AddPointLight(
            "Indicator", root, new Vector3(0f, 0.85f, 0f), lightColor, 3.5f, 1.8f);
        indicator.SetActive(false);
        sequenceSwitch.indicator = indicator;

        CreateWorldLabel(root, "Label", labelText,
            new Vector3(0f, 1.15f, 0f), 0.62f, 0.62f, 112,
            new Color(1f, 0.97f, 0.85f, 1f), true);

        return sequenceSwitch;
    }

    static void BuildStoneGate(Transform parent)
    {
        Transform group = NewChild(parent, "Gate_Puzzle");

        GameObject door = CreateBox("Gate_Stone_Door", group,
            new Vector3(29.6f, 1.5f, 25.2f), new Vector3(0.5f, 3.0f, 2.5f), gateStoneMat);
        CreateBox("Gate_Wall_North", group,
            new Vector3(29.6f, 1.5f, 27.35f), new Vector3(0.5f, 3.0f, 1.9f), gateStoneMat);
        CreateBox("Gate_Wall_South", group,
            new Vector3(29.6f, 1.5f, 23.0f), new Vector3(0.5f, 3.0f, 2.0f), gateStoneMat);

        SequenceGateController controller =
            group.gameObject.AddComponent<SequenceGateController>();
        controller.gateDoor = door.transform;
        controller.gateOpenOffset = new Vector3(0f, 3.2f, 0f);
        controller.gateOpenDuration = 1f;
        controller.shakeCameraOnSolve = false;
        controller.correctSequence = new[] { 1, 0, 2 };

        SequenceSwitch red = CreatePillarSwitch(
            group, "Pillar_Red", new Vector3(27.7f, 0f, 27.6f), pillarRedMat,
            controller, 0, new Color(1f, 0.25f, 0.2f));
        SequenceSwitch blue = CreatePillarSwitch(
            group, "Pillar_Blue", new Vector3(26.5f, 0f, 27.0f), pillarBlueMat,
            controller, 1, new Color(0.25f, 0.5f, 1f));
        SequenceSwitch yellow = CreatePillarSwitch(
            group, "Pillar_Yellow", new Vector3(28.9f, 0f, 27.0f), pillarYellowMat,
            controller, 2, new Color(1f, 0.85f, 0.25f));
        controller.switches = new SequenceSwitch[] { red, blue, yellow };

        CreateSign(group, "Sign_GateHint", new Vector3(27.65f, 0f, 23.7f), 0f,
            "只有正确的顺序，才能开启通往森林深处的大门。\n蓝 → 红 → 黄", 3.0f, 1.3f, 84);

        AddRock(group, "Rock_Gate_S", "rock_largeF", 30.0f, 21.25f, 2.0f, 110f);
    }

    static void BuildRouteBCheckpoint(Transform parent)
    {
        Transform group = NewChild(parent, "Checkpoints");

        // 触发盒覆盖石门后的 F2 岔路口；玩家通过石门后自动记录重生点。
        GameObject trigger = NewChild(group, "Checkpoint_RouteB_Gate").gameObject;
        trigger.transform.localPosition = new Vector3(32.6f, 0.2f, 25.2f);
        trigger.transform.localRotation = Quaternion.identity;
        BoxCollider triggerCollider = trigger.AddComponent<BoxCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.center = Vector3.zero;
        triggerCollider.size = new Vector3(2.2f, 2.0f, 2.2f);
        trigger.AddComponent<Checkpoint>();

        // 可见的石碑，放在岔路口南侧，提醒玩家这里已经存档。
        GameObject stele = InstantiateModel(
            "statue_obelisk", group, "Checkpoint_RouteB_Stele",
            new Vector3(31.8f, -0.02f, 23.45f),
            Quaternion.Euler(0f, 8f, 0f),
            Vector3.one * 1.8f);
        RemoveColliders(stele);
        BoxCollider markerCollider = stele.AddComponent<BoxCollider>();
        markerCollider.size = new Vector3(0.3f, 0.88f, 0.3f);
        markerCollider.center = new Vector3(0f, 0.44f, 0f);

        AddPointLight("Checkpoint_Glow", stele.transform,
            new Vector3(0f, 1.55f, 0f), new Color(1f, 0.82f, 0.45f, 1f), 3.2f, 1.2f);
    }

    static void BuildPlatePuzzle(Transform parent)
    {
        Transform group = NewChild(parent, "Plate_Puzzle");

        CreateRoad("Plate_Clearing", group,
            new Vector3(39.2f, 0.05f, 20.0f), new Vector3(4f, 0.1f, 4f));

        GameObject door = CreateBox("Plate_Gate_Door", group,
            new Vector3(39.2f, 1.2f, 16.8f), new Vector3(2.4f, 2.4f, 0.5f), gateStoneMat);
        CreateBox("Plate_Gate_Wall_W", group,
            new Vector3(37.8f, 1.2f, 16.8f), new Vector3(1.2f, 2.4f, 0.5f), gateStoneMat);
        CreateBox("Plate_Gate_Wall_E", group,
            new Vector3(40.6f, 1.2f, 16.8f), new Vector3(1.2f, 2.4f, 0.5f), gateStoneMat);

        SequenceGateController controller =
            group.gameObject.AddComponent<SequenceGateController>();
        controller.gateDoor = door.transform;
        controller.gateOpenOffset = new Vector3(0f, 2.8f, 0f);
        controller.gateOpenDuration = 1f;
        controller.shakeCameraOnSolve = true;
        controller.cameraFollow = cameraFollow;
        controller.correctSequence = new[] { 1, 2, 0 };

        SequenceSwitch plateA = CreatePlateSwitch(
            group, "Plate_A", new Vector3(39.2f, 0.1f, 21.2f),
            controller, 0, "A", new Color(1f, 0.9f, 0.6f));
        SequenceSwitch plateB = CreatePlateSwitch(
            group, "Plate_B", new Vector3(38.2f, 0.1f, 19.5f),
            controller, 1, "B", new Color(1f, 0.75f, 0.4f));
        SequenceSwitch plateC = CreatePlateSwitch(
            group, "Plate_C", new Vector3(40.2f, 0.1f, 19.5f),
            controller, 2, "C", new Color(1f, 0.75f, 0.4f));
        controller.switches = new SequenceSwitch[] { plateA, plateB, plateC };

        CreateSign(group, "Sign_PlateHint", new Vector3(37.8f, 0f, 23.0f), 0f,
            "石板顺序：B → C → A", 2.6f, 1.0f, 84);
    }

    static void BuildBrokenCabin(Transform parent)
    {
        Transform cabin = NewChild(parent, "Broken_Cabin");
        cabin.localPosition = new Vector3(32.6f, 0.1f, 32.0f);

        CreateBox("Post_FL", cabin, new Vector3(-1.35f, 1.0f, -1.05f),
            new Vector3(0.16f, 2.0f, 0.16f), woodDarkMat);
        CreateBox("Post_FR", cabin, new Vector3(1.35f, 1.0f, -1.05f),
            new Vector3(0.16f, 2.0f, 0.16f), woodDarkMat);
        CreateBox("Post_BL", cabin, new Vector3(-1.35f, 1.0f, 1.05f),
            new Vector3(0.16f, 2.0f, 0.16f), woodDarkMat);
        CreateBox("Post_BR", cabin, new Vector3(1.35f, 1.0f, 1.05f),
            new Vector3(0.16f, 2.0f, 0.16f), woodDarkMat);

        for (int i = 0; i < 4; i++)
        {
            float y = 0.45f + i * 0.42f;
            float width = i == 3 ? 1.45f : 2.75f;
            float x = i == 3 ? -0.65f : 0f;
            CreateBox("BackPlank_" + i, cabin, new Vector3(x, y, 1.14f),
                new Vector3(width, 0.18f, 0.08f), woodMat, false);
        }

        for (int i = 0; i < 3; i++)
        {
            float y = 0.45f + i * 0.48f;
            CreateBox("SidePlank_L_" + i, cabin, new Vector3(-1.38f, y, 0f),
                new Vector3(0.08f, 0.18f, 2.0f), woodMat, false);
            if (i < 2)
                CreateBox("SidePlank_R_" + i, cabin, new Vector3(1.38f, y, 0.2f),
                    new Vector3(0.08f, 0.18f, 1.6f), woodMat, false);
        }

        CreateBox("Roof_Beam", cabin, new Vector3(0f, 2.02f, 0f),
            new Vector3(2.9f, 0.1f, 0.12f), woodDarkMat, false);
        GameObject roofPanel = CreateBox("Roof_Back", cabin,
            new Vector3(0.2f, 2.18f, 0.58f), new Vector3(2.9f, 0.08f, 1.15f), woodDarkMat, false);
        roofPanel.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
        GameObject fallenPlank = CreateBox("Roof_Fallen", cabin,
            new Vector3(-1.05f, 0.14f, -0.35f), new Vector3(2.0f, 0.08f, 0.32f), woodMat, false);
        fallenPlank.transform.localRotation = Quaternion.Euler(0f, 18f, 12f);
        GameObject leaningDoor = CreateBox("Broken_Door", cabin,
            new Vector3(1.25f, 0.65f, -1.15f), new Vector3(0.9f, 1.45f, 0.08f), woodMat, false);
        leaningDoor.transform.localRotation = Quaternion.Euler(0f, 8f, 22f);
    }

    static void BuildFakeTrap(Transform parent)
    {
        Transform visual = NewChild(parent, "Fake_Trap_Visual");

        CreateBox("Fake_Trap_Patch", visual,
            new Vector3(37.7f, 0.11f, 32.4f), new Vector3(2.0f, 0.02f, 2.0f),
            caveWallMat, false);

        GameObject plank1 = CreateBox("Broken_Rail_1", visual,
            new Vector3(36.8f, 0.16f, 32.9f), new Vector3(1.8f, 0.05f, 0.22f), woodMat, false);
        plank1.transform.localRotation = Quaternion.Euler(0f, 24f, 7f);
        GameObject plank2 = CreateBox("Broken_Rail_2", visual,
            new Vector3(38.7f, 0.16f, 31.8f), new Vector3(1.5f, 0.05f, 0.2f), woodDarkMat, false);
        plank2.transform.localRotation = Quaternion.Euler(0f, -18f, -9f);
        CreateBox("Broken_Post", visual,
            new Vector3(36.7f, 0.45f, 31.6f), new Vector3(0.14f, 0.9f, 0.14f), woodDarkMat, false);
    }

    static void WriteReport()
    {
        try
        {
            string dir = Path.GetDirectoryName(ReportPath);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(ReportPath, report.ToString());
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RouteBBuilder] 写入报告失败: " + e.Message);
        }
    }
}
