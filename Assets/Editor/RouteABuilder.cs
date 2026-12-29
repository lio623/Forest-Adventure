using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>
/// 路线 A 生成器。
/// 布局：分岔口左侧 → 22.2 米带转弯的狭窄山路（第一段 8 米、第二段 6 米、第三段 8.2 米）
/// → 断裂木桥（缺口 2.2 米，缺口位于主地面西侧边缘之外）
/// → 5 块错落悬空石块 → 山谷宝藏平台（金币与金色宝箱）。
/// 菜单：Tools > 关卡工具 > 路线A > 按设计稿重建路线A
/// </summary>
public static class RouteABuilder
{
    const string ModelDir = "Assets/Models/nature-kit/Models/FBX format/";
    const string RoadFolder = "Assets/Generated/RouteA";
    const string MaterialFolder = "Assets/Materials/RouteA";
    const string CoinPrefabPath = "Assets/Prefabs/Collectibles/Coin.prefab";

    const float RoadWidth = 3.0f;
    const float RoadTopY = 0.1f;
    const float RoadThickness = 0.2f;
    const float RoadLength1 = 8.0f;
    const float RoadLength2 = 6.0f;
    const float RoadTotal = 22.2f;

    const float BridgeWidth = 2.6f;
    const float BridgeStartLen = 4.0f;
    const float BridgeGapLen = 2.2f;
    const float BridgeEndLen = 2.8f;
    const float BridgeTotalLen = BridgeStartLen + BridgeGapLen + BridgeEndLen; // 9.0
    const float BridgeSurfaceY = 0.1f;

    static readonly Vector2[] RoadControlPoints =
    {
        new Vector2(-5.2f, 27.5f),
        new Vector2(-7.3f, 27.9f),
        new Vector2(-9.4f, 28.2f),
        new Vector2(-11.5f, 28.1f),
        new Vector2(-13.5f, 27.5f),
        new Vector2(-15.4f, 26.6f),
        new Vector2(-17.4f, 26.1f),
        new Vector2(-19.5f, 26.0f),
        new Vector2(-21.6f, 26.3f),
        new Vector2(-23.6f, 26.9f),
        new Vector2(-25.5f, 27.5f),
        new Vector2(-27.4f, 28.2f),
    };

    static Material roadMat;
    static Material grassMat;
    static Material waterMat;
    static Material goldMat;
    static Material woodMat;
    static Material woodDarkMat;
    static Material valleyMat;
    static GameObject coinPrefab;

    static string ReportPath
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/RouteA_build_report.txt")); }
    }

    [MenuItem("Tools/关卡工具/路线A/按设计稿重建路线A")]
    public static void RebuildRouteAMenu()
    {
        if (!EditorUtility.DisplayDialog(
                "重建路线 A",
                "会删除场景中现有的 “Route_A / Route A” 并按其设计稿重新生成整条路线。\n" +
                "旧的路面、岩石、断桥、悬空石块、宝藏平台都会重新创建，然后保存场景。",
                "重建", "取消"))
            return;

        string report = RebuildRouteA(true);
        Debug.Log("[RouteABuilder]\n" + report);
    }

    /// <summary>
    /// 供脚本/自动化调用。saveScene=false 时只生成，不写场景文件。
    /// </summary>
    public static string RebuildRouteA(bool saveScene)
    {
        StringBuilder report = new StringBuilder();
        try
        {
            LoadAssets();
            BuildRoute(report);
            AssetDatabase.SaveAssets();

            if (saveScene)
            {
                Scene scene = EditorSceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                report.AppendLine("scene saved: " + scene.path);
            }
        }
        catch (Exception e)
        {
            report.AppendLine("ERROR: " + e);
            Debug.LogException(e);
        }

        try
        {
            string dir = Path.GetDirectoryName(ReportPath);
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(ReportPath, report.ToString());
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RouteABuilder] 写入报告失败: " + e.Message);
        }

        return report.ToString();
    }

    // ---------------------------------------------------------------------
    // 资源
    // ---------------------------------------------------------------------

    static void LoadAssets()
    {
        EnsureFolder("Assets", "Generated");
        EnsureFolder("Assets/Generated", "RouteA");
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets/Materials", "RouteA");

        roadMat = RequireMaterial("Assets/Materials/Mat_Road.mat");
        grassMat = RequireMaterial("Assets/Materials/Mat_Grass.mat");
        waterMat = RequireMaterial("Assets/Materials/Mat_Water.mat");
        goldMat = RequireMaterial("Assets/Materials/Mat_Gold.mat");

        coinPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoinPrefabPath);
        if (coinPrefab == null)
            throw new Exception("找不到金币预制体: " + CoinPrefabPath);

        woodMat = CreateOrUpdateMaterialCopy(
            roadMat, MaterialFolder + "/Mat_RouteA_Wood.mat",
            new Color(0.55f, 0.35f, 0.19f, 1f), 0.08f);
        woodDarkMat = CreateOrUpdateMaterialCopy(
            roadMat, MaterialFolder + "/Mat_RouteA_WoodDark.mat",
            new Color(0.35f, 0.21f, 0.11f, 1f), 0.04f);
        valleyMat = CreateOrUpdateMaterialCopy(
            grassMat, MaterialFolder + "/Mat_RouteA_Valley.mat",
            new Color(0.23f, 0.30f, 0.17f, 1f), 0.03f);
    }

    static void EnsureFolder(string parent, string name)
    {
        string path = parent + "/" + name;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, name);
    }

    static Material RequireMaterial(string path)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
            throw new Exception("找不到材质: " + path);
        return mat;
    }

    static Material CreateOrUpdateMaterialCopy(Material source, string path, Color color, float smoothness)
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
            mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_Metallic"))
            mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------------
    // 主流程
    // ---------------------------------------------------------------------

    static void BuildRoute(StringBuilder report)
    {
        Scene scene = EditorSceneManager.GetActiveScene();

        // 清掉旧的路线 A。只匹配根对象，避免误删其他内容。
        foreach (GameObject oldRoot in scene.GetRootGameObjects()
                     .Where(r => r.name == "Route_A" || r.name == "Route A")
                     .ToList())
        {
            UnityEngine.Object.DestroyImmediate(oldRoot);
        }

        foreach (string meshName in new[] { "RouteA_Road_01", "RouteA_Road_02", "RouteA_Road_03" })
        {
            string meshPath = RoadFolder + "/" + meshName + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                AssetDatabase.DeleteAsset(meshPath);
        }

        GameObject root = new GameObject("Route_A");
        Transform roadGroup = NewChild(root.transform, "Road_A");
        Transform rockGroup = NewChild(root.transform, "Rock_Walls");
        Transform bridgeGroup = NewChild(root.transform, "Broken_Bridge");
        Transform jumpGroup = NewChild(root.transform, "Jump_Stones");
        Transform treasureGroup = NewChild(root.transform, "Treasure_A");
        Transform valleyGroup = NewChild(root.transform, "Valley");
        Transform markerGroup = NewChild(root.transform, "Markers");

        PathData path = BuildPath();
        report.AppendLine(string.Format("路线中心线：总采样长度 {0:F2} m（实际使用 {1:F2} m）", path.Length, RoadTotal));
        if (path.Length < RoadTotal + 0.5f)
            throw new Exception("中心线太短，无法生成到桥头。请增加控制点。");

        BuildRoads(path, roadGroup, report);

        // ---- 桥头与桥的方向 ----
        Vector2 end2 = path.PointAt(RoadTotal);
        Vector2 tan2 = path.TangentAt(RoadTotal);
        Vector3 bridgeDir = new Vector3(tan2.x, 0f, tan2.y).normalized;
        bridgeGroup.position = new Vector3(end2.x, 0f, end2.y);
        bridgeGroup.rotation = Quaternion.LookRotation(bridgeDir, Vector3.up);
        report.AppendLine(string.Format(
            "桥头：({0:F2}, 0, {1:F2})，朝向 ({2:F2}, 0, {3:F2})",
            end2.x, end2.y, bridgeDir.x, bridgeDir.z));

        BuildRockBorders(path, rockGroup, report);
        BuildBridge(bridgeGroup, report);

        // ---- 悬空石块与宝藏平台 ----
        Vector3 bridgeEnd = bridgeGroup.TransformPoint(new Vector3(0f, 0f, BridgeTotalLen));
        BuildJumpStonesAndTreasure(
            bridgeGroup, bridgeEnd, bridgeDir, jumpGroup, treasureGroup, report);

        BuildValley(bridgeGroup, treasureGroup, valleyGroup, report);

        // ---- 检查点与掉落区域 ----
        BuildMarkersAndHazards(path, bridgeGroup, jumpGroup, markerGroup, report);

        // ---- 路线 A 专用镜头区：让镜头沿路线方向看，W 键沿桥的方向前进 ----
        BuildCameraViewZone(root.transform, bridgeGroup, report);

        // ---- 地面边缘/掉落安全验证 ----
        GameObject plane = GameObject.Find("Plane");
        if (plane != null)
        {
            Renderer planeRenderer = plane.GetComponent<Renderer>();
            if (planeRenderer != null)
            {
                float planeMinX = planeRenderer.bounds.min.x;
                float gapStartX = bridgeGroup.TransformPoint(new Vector3(0f, 0f, BridgeStartLen)).x;
                report.AppendLine(string.Format(
                    "主地面最小 X={0:F2}；断桥缺口起点 X={1:F2}；缺口是否已离开主地面={2}",
                    planeMinX, gapStartX, gapStartX < planeMinX - 0.2f));
                if (gapStartX >= planeMinX - 0.2f)
                    report.AppendLine("警告：缺口起点离主地面太近，玩家可能落在主地面上而不是掉入山谷。");
            }
        }

        Selection.activeGameObject = root;
        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("Route_A 生成完成。");
    }

    static void BuildCameraViewZone(Transform root, Transform bridgeGroup, StringBuilder report)
    {
        GameObject zoneObject = new GameObject("CameraViewZone_RouteA");
        zoneObject.transform.SetParent(root, false);
        // 只在靠近断桥的最后一段启用路线 A 专用镜头，避免过早剧透远处宝藏平台。
        zoneObject.transform.localPosition = new Vector3(-41.75f, 4f, 27.5f);

        BoxCollider trigger = zoneObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = Vector3.zero;
        trigger.size = new Vector3(39.5f, 32f, 41f);

        Vector3 forward = bridgeGroup.forward;
        forward.y = 0f;
        forward.Normalize();

        CameraOffsetZone zone = zoneObject.AddComponent<CameraOffsetZone>();
        Camera mainCamera = Camera.main;
        CameraFollow follow = mainCamera != null ? mainCamera.GetComponent<CameraFollow>() : null;
        if (follow == null)
            follow = UnityEngine.Object.FindObjectOfType<CameraFollow>(true);
        zone.cameraFollow = follow;
        // 站在玩家身后、沿桥的方向看；W 键会沿镜头正前方移动。
        zone.zoneOffset = new Vector3(-forward.x * 8f, 6f, -forward.z * 8f);

        report.AppendLine(string.Format(
            "镜头区：进入 Route_A 后相机偏移切换为 ({0:F2}, 6.00, {1:F2})，镜头朝向 ({2:F2}, 0, {3:F2})；离开后恢复原视角",
            zone.zoneOffset.x, zone.zoneOffset.z, forward.x, forward.z));
    }

    static Transform NewChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    // ---------------------------------------------------------------------
    // 中心线与路面网格
    // ---------------------------------------------------------------------

    sealed class PathData
    {
        public readonly List<Vector2> points = new List<Vector2>();
        public readonly List<float> cumulative = new List<float>();

        public float Length
        {
            get { return cumulative.Count == 0 ? 0f : cumulative[cumulative.Count - 1]; }
        }

        public Vector2 PointAt(float distance)
        {
            if (points.Count == 0)
                return Vector2.zero;
            distance = Mathf.Clamp(distance, 0f, Length);

            for (int i = 1; i < cumulative.Count; i++)
            {
                if (cumulative[i] >= distance)
                {
                    float segment = Mathf.Max(cumulative[i] - cumulative[i - 1], 1e-6f);
                    float t = (distance - cumulative[i - 1]) / segment;
                    return Vector2.Lerp(points[i - 1], points[i], t);
                }
            }
            return points[points.Count - 1];
        }

        public Vector2 TangentAt(float distance)
        {
            const float eps = 0.04f;
            Vector2 a = PointAt(distance - eps);
            Vector2 b = PointAt(distance + eps);
            Vector2 tangent = b - a;
            if (tangent.sqrMagnitude < 1e-8f)
                return Vector2.up;
            return tangent.normalized;
        }
    }

    static PathData BuildPath()
    {
        const int subdivisions = 48;
        List<Vector2> samples = new List<Vector2>();

        for (int i = 0; i < RoadControlPoints.Length - 1; i++)
        {
            Vector2 p0 = RoadControlPoints[Mathf.Max(i - 1, 0)];
            Vector2 p1 = RoadControlPoints[i];
            Vector2 p2 = RoadControlPoints[i + 1];
            Vector2 p3 = RoadControlPoints[Mathf.Min(i + 2, RoadControlPoints.Length - 1)];

            for (int s = 0; s < subdivisions; s++)
            {
                float t = (float)s / subdivisions;
                samples.Add(CatmullRom(p0, p1, p2, p3, t));
            }
        }
        samples.Add(RoadControlPoints[RoadControlPoints.Length - 1]);

        PathData data = new PathData();
        data.points.AddRange(samples);
        data.cumulative.Add(0f);
        for (int i = 1; i < samples.Count; i++)
        {
            float d = data.cumulative[i - 1] + Vector2.Distance(samples[i - 1], samples[i]);
            data.cumulative.Add(d);
        }
        return data;
    }

    static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        Vector2 value = p1 * 2f;
        value += (p2 - p0) * t;
        value += (p0 * 2f - p1 * 5f + p2 * 4f - p3) * t2;
        value += (p3 - p0 + p1 * 3f - p2 * 3f) * t3;
        return value * 0.5f;
    }

    static void BuildRoads(PathData path, Transform roadGroup, StringBuilder report)
    {
        float[] ends = { RoadLength1, RoadLength1 + RoadLength2, RoadTotal };
        float start = 0f;

        for (int i = 0; i < ends.Length; i++)
        {
            string name = "Road_0" + (i + 1);
            float end = ends[i];
            List<Vector2> centers;
            List<Vector2> tangents;
            SampleRange(path, start, end, out centers, out tangents);

            Mesh mesh = BuildRoadMesh(centers, tangents, start <= 0.001f, Mathf.Abs(end - RoadTotal) < 0.001f, name + "_Mesh");
            string assetPath = RoadFolder + "/RouteA_" + name + ".asset";
            AssetDatabase.CreateAsset(mesh, assetPath);

            GameObject segment = new GameObject(name);
            segment.transform.SetParent(roadGroup, false);
            MeshFilter mf = segment.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = segment.AddComponent<MeshRenderer>();
            mr.sharedMaterial = roadMat;
            MeshCollider mc = segment.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            report.AppendLine(string.Format(
                "  {0}: {1:F2}–{2:F2} m，顶点 {3}，MeshCollider 已设置", name, start, end, mesh.vertexCount));
            start = end;
        }
    }

    static void SampleRange(PathData path, float from, float to, out List<Vector2> centers, out List<Vector2> tangents)
    {
        const float step = 0.25f;
        centers = new List<Vector2>();
        tangents = new List<Vector2>();

        float d = from;
        while (d < to - 1e-4f)
        {
            centers.Add(path.PointAt(d));
            tangents.Add(path.TangentAt(d));
            d += step;
        }
        centers.Add(path.PointAt(to));
        tangents.Add(path.TangentAt(to));
    }

    static Mesh BuildRoadMesh(
        List<Vector2> centers, List<Vector2> tangents,
        bool capStart, bool capEnd, string meshName)
    {
        int count = centers.Count;
        float halfWidth = RoadWidth * 0.5f;
        float topY = RoadTopY;
        float bottomY = RoadTopY - RoadThickness;

        List<Vector2> leftEdges = new List<Vector2>(count);
        List<Vector2> rightEdges = new List<Vector2>(count);
        for (int i = 0; i < count; i++)
        {
            Vector2 tangent = tangents[i];
            Vector2 left = new Vector2(-tangent.y, tangent.x) * halfWidth;
            leftEdges.Add(centers[i] + left);
            rightEdges.Add(centers[i] - left);
        }

        List<Vector3> vertices = new List<Vector3>(count * 6 + 8);
        List<Vector2> uvs = new List<Vector2>(count * 6 + 8);
        List<int> triangles = new List<int>(count * 12 + 12);

        // 顶面
        int topStart = vertices.Count;
        float distance = 0f;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                distance += Vector2.Distance(centers[i], centers[i - 1]);
            vertices.Add(new Vector3(leftEdges[i].x, topY, leftEdges[i].y));
            uvs.Add(new Vector2(0f, distance));
            vertices.Add(new Vector3(rightEdges[i].x, topY, rightEdges[i].y));
            uvs.Add(new Vector2(1f, distance));
        }
        for (int i = 0; i < count - 1; i++)
        {
            int left = topStart + i * 2;
            int right = left + 1;
            triangles.Add(left);
            triangles.Add(left + 2);
            triangles.Add(right);
            triangles.Add(right);
            triangles.Add(left + 2);
            triangles.Add(right + 2);
        }

        // 左侧面
        int leftStart = vertices.Count;
        distance = 0f;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                distance += Vector2.Distance(centers[i], centers[i - 1]);
            vertices.Add(new Vector3(leftEdges[i].x, bottomY, leftEdges[i].y));
            uvs.Add(new Vector2(distance, 0f));
            vertices.Add(new Vector3(leftEdges[i].x, topY, leftEdges[i].y));
            uvs.Add(new Vector2(distance, 1f));
        }
        for (int i = 0; i < count - 1; i++)
        {
            int bottom = leftStart + i * 2;
            triangles.Add(bottom);
            triangles.Add(bottom + 2);
            triangles.Add(bottom + 1);
            triangles.Add(bottom + 1);
            triangles.Add(bottom + 2);
            triangles.Add(bottom + 3);
        }

        // 右侧面
        int rightStart = vertices.Count;
        distance = 0f;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                distance += Vector2.Distance(centers[i], centers[i - 1]);
            vertices.Add(new Vector3(rightEdges[i].x, bottomY, rightEdges[i].y));
            uvs.Add(new Vector2(distance, 0f));
            vertices.Add(new Vector3(rightEdges[i].x, topY, rightEdges[i].y));
            uvs.Add(new Vector2(distance, 1f));
        }
        for (int i = 0; i < count - 1; i++)
        {
            int bottom = rightStart + i * 2;
            triangles.Add(bottom);
            triangles.Add(bottom + 1);
            triangles.Add(bottom + 2);
            triangles.Add(bottom + 1);
            triangles.Add(bottom + 3);
            triangles.Add(bottom + 2);
        }

        if (capStart)
            AddCap(vertices, uvs, triangles, leftEdges[0], rightEdges[0], topY, bottomY, true);
        if (capEnd)
            AddCap(vertices, uvs, triangles, leftEdges[count - 1], rightEdges[count - 1], topY, bottomY, false);

        Mesh mesh = new Mesh();
        mesh.name = meshName;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    static void AddCap(
        List<Vector3> vertices, List<Vector2> uvs, List<int> triangles,
        Vector2 left, Vector2 right, float topY, float bottomY, bool isStart)
    {
        int cap = vertices.Count;
        vertices.Add(new Vector3(left.x, bottomY, left.y));
        vertices.Add(new Vector3(left.x, topY, left.y));
        vertices.Add(new Vector3(right.x, bottomY, right.y));
        vertices.Add(new Vector3(right.x, topY, right.y));
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(0f, 1f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f));

        if (isStart)
        {
            triangles.Add(cap);
            triangles.Add(cap + 1);
            triangles.Add(cap + 2);
            triangles.Add(cap + 1);
            triangles.Add(cap + 3);
            triangles.Add(cap + 2);
        }
        else
        {
            triangles.Add(cap);
            triangles.Add(cap + 2);
            triangles.Add(cap + 1);
            triangles.Add(cap + 1);
            triangles.Add(cap + 2);
            triangles.Add(cap + 3);
        }
    }

    // ---------------------------------------------------------------------
    // 岩石边墙
    // ---------------------------------------------------------------------

    static void BuildRockBorders(PathData path, Transform rockGroup, StringBuilder report)
    {
        float[] rightHeights = { 2.7f, 3.0f, 2.5f, 3.3f, 2.8f, 2.4f, 3.1f, 2.6f, 2.9f, 2.5f, 3.0f };
        int rightIndex = 0;
        for (float arc = 0.9f; arc <= 20.8f; arc += 2.0f)
        {
            int i = rightIndex;
            float height = rightHeights[i % rightHeights.Length];
            float scaleX = 2.8f + (i % 3) * 0.15f;
            float scaleZ = 1.3f + (i % 2) * 0.12f;
            float extra = (i % 2 == 0) ? 0.02f : 0.18f;
            PlaceCliffWall(path, arc, +1, height, scaleX, scaleZ, extra,
                rockGroup, "Rock_Right_" + (rightIndex + 1).ToString("00"));
            rightIndex++;
        }

        // 左侧（玩家左手边、也靠近镜头一侧）只放低矮且错落的石块，避免挡镜头。
        string[] lowModels = { "rock_largeA", "rock_largeC", "rock_largeE", "rock_largeB", "rock_largeF" };
        int lowIndex = 0;
        for (float arc = 1.0f; arc <= 20.6f; arc += 1.9f)
        {
            string model = lowModels[lowIndex % lowModels.Length];
            float scale = 2.3f + (lowIndex % 3) * 0.22f;
            PlaceBorderRock(model, path, arc, -1, scale, (lowIndex % 2 == 0) ? 6f : -8f,
                rockGroup, "Rock_Left_" + (lowIndex + 1).ToString("00"), true);
            lowIndex++;
        }

        // 左侧三块较大的岩石（大小不同）。
        string[] bigLeftModels = { "rock_largeF", "rock_largeD", "rock_largeB" };
        float[] bigLeftArcs = { 4.0f, 10.5f, 17.0f };
        float[] bigLeftScales = { 3.6f, 4.2f, 3.4f };
        for (int i = 0; i < bigLeftArcs.Length; i++)
        {
            PlaceBorderRock(bigLeftModels[i], path, bigLeftArcs[i], -1, bigLeftScales[i], i * 23f - 15f,
                rockGroup, "Rock_Left_Big_0" + (i + 1), true);
        }

        // 转弯处（两处主要弯道）再放特别大的岩石，位于右侧/远离镜头一侧。
        PlaceBorderRock("rock_largeD", path, 8.5f, +1, 6.6f, 18f,
            rockGroup, "Rock_Turn_Big_Right_01", true);
        PlaceBorderRock("rock_largeF", path, 18.0f, +1, 6.4f, -20f,
            rockGroup, "Rock_Turn_Big_Right_02", true);

        report.AppendLine(string.Format(
            "岩石边墙：右侧高墙 {0} 块，左侧低矮边石 {1} 块，左侧大石 3 块，转弯大石 2 块",
            rightIndex, lowIndex));
    }

    static void PlaceCliffWall(
        PathData path, float arc, int sideSign, float height, float scaleX, float scaleZ, float extraMargin,
        Transform parent, string name)
    {
        Vector2 p2 = path.PointAt(arc);
        Vector2 t2 = path.TangentAt(arc);
        Vector3 tangent = new Vector3(t2.x, 0f, t2.y).normalized;
        Vector3 right = new Vector3(t2.y, 0f, -t2.x).normalized; // 行进方向右侧
        Vector3 outward = right * sideSign;

        const float margin = 0.06f;
        Vector3 position = new Vector3(p2.x, 0f, p2.y)
                           + outward * (RoadWidth * 0.5f + margin + extraMargin);

        // 让崖壁模型的局部 X 沿道路方向、局部 Z 朝道路内侧，
        // 这样模型占用的局部 -Z 部分会向道路外侧延伸。
        Quaternion rotation = Quaternion.LookRotation(tangent, Vector3.up)
                              * Quaternion.Euler(0f, -90f * sideSign, 0f);

        GameObject wall = InstantiateModel(
            "cliff_large_rock", parent, name, position, rotation,
            new Vector3(scaleX, height, scaleZ), true);
        if (wall == null)
            throw new Exception("无法创建崖壁岩石: " + name);
    }

    static void PlaceBorderRock(
        string model, PathData path, float arc, int sideSign, float scale, float yawJitter,
        Transform parent, string name, bool addColliders)
    {
        Vector2 p2 = path.PointAt(arc);
        Vector2 t2 = path.TangentAt(arc);
        Vector3 tangent = new Vector3(t2.x, 0f, t2.y).normalized;
        Vector3 right = new Vector3(t2.y, 0f, -t2.x).normalized;
        Vector3 outward = right * sideSign;
        Vector3 pivot = new Vector3(p2.x, 0f, p2.y);

        Quaternion rotation = Quaternion.LookRotation(tangent, Vector3.up)
                              * Quaternion.Euler(0f, yawJitter, 0f);

        GameObject rock = InstantiateModel(
            model, parent, name, pivot, rotation, Vector3.one * scale, addColliders);
        if (rock == null)
            throw new Exception("无法创建岩石: " + name + " / " + model);

        // 用包围盒估算岩石沿道路横向的占用，把整块岩石推到道路边线之外。
        Bounds b = GetRendererBounds(rock);
        float support = Mathf.Abs(outward.x) * b.extents.x + Mathf.Abs(outward.z) * b.extents.z;
        float centerAlongOutward = Vector3.Dot(b.center - pivot, outward);
        float outerReach = centerAlongOutward + support;
        // outerReach 是从 pivot 到最外侧；innerReach 是最内侧到 pivot 的偏移。
        float innerReach = centerAlongOutward - support;
        float needed = RoadWidth * 0.5f + 0.06f - innerReach;

        rock.transform.position = pivot + outward * needed;
        Physics.SyncTransforms();
    }

    // ---------------------------------------------------------------------
    // 模型与通用对象
    // ---------------------------------------------------------------------

    static GameObject InstantiateModel(
        string modelName, Transform parent, string name, Vector3 worldPosition,
        Quaternion worldRotation, Vector3 localScale, bool needColliders)
    {
        string path = ModelDir + modelName + ".fbx";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("[RouteABuilder] 找不到模型: " + path);
            return null;
        }

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.position = worldPosition;
        go.transform.rotation = worldRotation;
        go.transform.localScale = localScale;

        if (needColliders)
            EnsureMeshColliders(go);
        else
            RemoveColliders(go);

        return go;
    }

    static void EnsureMeshColliders(GameObject root)
    {
        if (root.GetComponentsInChildren<Collider>(true).Length > 0)
            return;

        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null)
                continue;
            MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = false;
        }
    }

    static void RemoveColliders(GameObject root)
    {
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(c);
    }

    static Bounds GetRendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    static GameObject PlaceModelTopAt(
        string modelName, Transform parent, string name, Vector3 worldPosition, Quaternion worldRotation,
        float scale, float topY, bool needColliders)
    {
        GameObject go = InstantiateModel(
            modelName, parent, name, worldPosition, worldRotation, Vector3.one * scale, needColliders);
        if (go == null)
            throw new Exception("无法创建模型: " + modelName);

        Bounds b = GetRendererBounds(go);
        go.transform.position += Vector3.up * (topY - b.max.y);
        Physics.SyncTransforms();
        return go;
    }

    static GameObject CreateBox(
        string name, Transform parent, Vector3 localPosition, Quaternion localRotation,
        Vector3 localScale, Material material, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = localRotation;
        go.transform.localScale = localScale;

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && material != null)
            renderer.sharedMaterial = material;

        if (!keepCollider)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.DestroyImmediate(collider);
        }
        return go;
    }

    static GameObject CreatePrimitive(
        PrimitiveType type, string name, Transform parent, Vector3 localPosition,
        Vector3 localScale, Material material, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && material != null)
            renderer.sharedMaterial = material;

        if (!keepCollider)
        {
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
                UnityEngine.Object.DestroyImmediate(collider);
        }
        return go;
    }

    // ---------------------------------------------------------------------
    // 断桥
    // ---------------------------------------------------------------------

    static void BuildBridge(Transform bridgeRoot, StringBuilder report)
    {
        Transform startSection = NewChild(bridgeRoot, "Bridge_Start");
        startSection.localPosition = Vector3.zero;
        BuildBridgeDeck(startSection, BridgeStartLen, true);

        Transform brokenSection = NewChild(bridgeRoot, "Bridge_Broken");
        brokenSection.localPosition = new Vector3(0f, 0f, BridgeStartLen);
        BuildBrokenPlanks(brokenSection);

        Transform endSection = NewChild(bridgeRoot, "Bridge_End");
        endSection.localPosition = new Vector3(0f, 0f, BridgeStartLen + BridgeGapLen);
        BuildBridgeDeck(endSection, BridgeEndLen, false);
        AddBridgeStilts(endSection, BridgeEndLen);

        // 桥面缺口下的掉落检测盒。
        Transform gap = NewChild(bridgeRoot, "Gap_DropZone");
        BoxCollider gapCollider = gap.gameObject.AddComponent<BoxCollider>();
        gapCollider.isTrigger = true;
        gapCollider.center = new Vector3(0f, -2.1f, 4.6f);
        gapCollider.size = new Vector3(7.0f, 3.4f, 11.0f);
        HazardZone gapHazard = gap.gameObject.AddComponent<HazardZone>();
        gapHazard.damage = 1;
        gapHazard.returnToCheckpoint = true;

        report.AppendLine(string.Format(
            "断桥：总长 {0:F1} m，宽 {1:F1} m，完整段 {2:F1} m + 缺口 {3:F1} m + 完整段 {4:F1} m，掉落下限 Y={5:F1}",
            BridgeTotalLen, BridgeWidth, BridgeStartLen, BridgeGapLen, BridgeEndLen, -0.4f));
        report.AppendLine("桥面碰撞：Bridge_Start / Bridge_End 的 BoxCollider 顶面 Y=0.1、厚度 0.5；两侧护栏与连续侧向挡板已加碰撞（2.2 m 缺口仍保留为跳跃挑战）。");
    }

    static void BuildBridgeDeck(Transform section, float length, bool railsNearStart)
    {
        BoxCollider deckCollider = section.gameObject.AddComponent<BoxCollider>();
        // 顶面保持 Y=0.1；向下加厚，降低高速下落时穿透薄碰撞体的风险。
        deckCollider.size = new Vector3(BridgeWidth, 0.5f, length);
        deckCollider.center = new Vector3(0f, -0.15f, length * 0.5f);
        deckCollider.isTrigger = false;

        // 木板。底板碰撞体负责承重，木板只做视觉。
        const float plankLength = 0.56f;
        const float gap = 0.08f;
        const float margin = 0.05f;
        float usable = length - margin * 2f;
        int count = Mathf.Max(1, Mathf.FloorToInt((usable + gap) / (plankLength + gap)));
        float used = count * plankLength + (count - 1) * gap;
        float leftover = Mathf.Max(0f, usable - used);
        float firstCenter = margin + leftover * 0.5f + plankLength * 0.5f;
        float pitch = plankLength + gap;

        for (int i = 0; i < count; i++)
        {
            float z = firstCenter + i * pitch;
            float jitterX = (i % 3 - 1) * 0.025f;
            float yaw = (i % 2 == 0) ? 1.4f : -1.2f;
            float pitchDeg = (i % 3 - 1) * 0.45f;
            Material plankMat = (i % 4 == 3) ? woodDarkMat : woodMat;
            CreateBox("Plank_" + (i + 1).ToString("00"), section,
                new Vector3(jitterX, BridgeSurfaceY - 0.06f, z),
                Quaternion.Euler(pitchDeg, yaw, (i % 2 == 0) ? 0.6f : -0.5f),
                new Vector3(BridgeWidth - 0.24f, 0.12f, plankLength),
                plankMat, false);
        }

        // 底部纵梁
        CreateBox("UnderBeam_L", section,
            new Vector3(-0.92f, -0.14f, length * 0.5f), Quaternion.identity,
            new Vector3(0.16f, 0.18f, length - 0.18f), woodDarkMat, false);
        CreateBox("UnderBeam_R", section,
            new Vector3(0.92f, -0.14f, length * 0.5f), Quaternion.identity,
            new Vector3(0.16f, 0.18f, length - 0.18f), woodDarkMat, false);

        // 两侧护栏，缺口附近留空。railZMin/Max 是相对本段的局部 Z。
        if (railsNearStart)
            AddRails(section, 0.02f, Mathf.Max(0.2f, length - 0.75f));
        else
            AddRails(section, 0.75f, Mathf.Max(0.8f, length - 0.15f));
    }

    static void AddRails(Transform section, float zMin, float zMax)
    {
        if (zMax - zMin < 0.3f)
            return;

        int postCount = Mathf.Max(2, Mathf.RoundToInt((zMax - zMin) / 1.0f) + 1);
        float railLength = zMax - zMin;
        float railCenter = (zMin + zMax) * 0.5f;

        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * (BridgeWidth * 0.5f - 0.06f);
            for (int i = 0; i < postCount; i++)
            {
                float t = postCount == 1 ? 0f : (float)i / (postCount - 1);
                float z = Mathf.Lerp(zMin, zMax, t);
                CreateBox("RailPost", section, new Vector3(x, 0.47f, z), Quaternion.identity,
                    new Vector3(0.12f, 0.78f, 0.12f), woodDarkMat, true);
            }
            CreateBox("RailTop", section, new Vector3(x, 0.88f, railCenter), Quaternion.identity,
                new Vector3(0.08f, 0.08f, railLength), woodMat, true);
            CreateBox("RailMid", section, new Vector3(x, 0.56f, railCenter), Quaternion.identity,
                new Vector3(0.06f, 0.06f, railLength), woodMat, true);

            // 连续侧向碰撞挡板：防止角色从护栏的横竖缝隙间穿出去。
            // 它与可见护栏位置重合，但不影响从桥尾（缺口那一端）起跳。
            GameObject blocker = new GameObject("RailSideBlocker");
            blocker.transform.SetParent(section, false);
            blocker.transform.localPosition = new Vector3(x, 0.55f, railCenter);
            blocker.transform.localRotation = Quaternion.identity;
            BoxCollider blockerCollider = blocker.AddComponent<BoxCollider>();
            blockerCollider.isTrigger = false;
            blockerCollider.center = Vector3.zero;
            blockerCollider.size = new Vector3(0.08f, 0.9f, railLength);
        }
    }

    static void BuildBrokenPlanks(Transform brokenSection)
    {
        // 两片从缺口边缘垂下的断木板，只是视觉表现，不提供落脚点。
        CreateBox("BrokenPlank_L", brokenSection,
            new Vector3(0.18f, -0.16f, 0.22f), Quaternion.Euler(28f, 8f, 4f),
            new Vector3(2.0f, 0.1f, 0.55f), woodMat, false);
        CreateBox("BrokenPlank_R", brokenSection,
            new Vector3(-0.22f, -0.22f, BridgeGapLen - 0.22f), Quaternion.Euler(-24f, -7f, -3f),
            new Vector3(1.95f, 0.1f, 0.52f), woodMat, false);
    }

    static void AddBridgeStilts(Transform endSection, float length)
    {
        // 对岸桥段的高脚木支架（纯视觉）。桥面下方直通谷底，避免另一侧桥段看起来凭空悬浮。
        float bottomY = -5.7f;
        float postHeight = -bottomY;
        float[] sides = { -0.92f, 0.92f };
        float[] zs = { 0.45f, length - 0.5f };

        foreach (float x in sides)
        {
            foreach (float z in zs)
            {
                CreateBox("StiltPost", endSection,
                    new Vector3(x, bottomY * 0.5f, z), Quaternion.identity,
                    new Vector3(0.18f, postHeight, 0.18f), woodDarkMat, false);
            }
            // 两道横向联系梁
            CreateBox("StiltBrace", endSection,
                new Vector3(x, -2.0f, length * 0.5f), Quaternion.identity,
                new Vector3(0.12f, 0.12f, length - 0.6f), woodDarkMat, false);
            CreateBox("StiltBrace", endSection,
                new Vector3(x, -4.2f, length * 0.5f), Quaternion.identity,
                new Vector3(0.12f, 0.12f, length - 0.6f), woodDarkMat, false);
        }
    }

    // ---------------------------------------------------------------------
    // 悬空石块与宝藏平台
    // ---------------------------------------------------------------------

    static void BuildJumpStonesAndTreasure(
        Transform bridgeRoot, Vector3 bridgeEnd, Vector3 bridgeDir,
        Transform jumpGroup, Transform treasureGroup, StringBuilder report)
    {
        float angle = 45f * Mathf.Deg2Rad;
        Vector3 left = new Vector3(-bridgeDir.z, 0f, bridgeDir.x);
        Vector3 axis = (bridgeDir * Mathf.Cos(angle) + left * Mathf.Sin(angle)).normalized;
        Vector3 perp = new Vector3(-axis.z, 0f, axis.x); // 行进轴的右侧

        // 5 块悬空石，高-中-低-高-中，平面呈左右错落。
        float[] along = { 2.8f, 5.6f, 8.4f, 11.2f, 14.0f };
        float[] lateral = { 0f, 1.2f, -0.3f, 1.2f, -0.3f };
        float[] topY = { 0.18f, 0.48f, 0.22f, 0.72f, 0.42f };
        string[] models = { "stone_largeA", "stone_largeD", "stone_largeC", "stone_largeB", "stone_largeE" };
        float[] scales = { 2.4f, 2.0f, 2.4f, 2.6f, 2.4f };
        float[] yaws = { 15f, -20f, 35f, -8f, 22f };

        Vector3[] centers = new Vector3[5];
        for (int i = 0; i < 5; i++)
        {
            Vector3 pos = bridgeEnd + axis * along[i] + perp * lateral[i];
            GameObject stone = PlaceModelTopAt(
                models[i], jumpGroup, "Stone_0" + (i + 1), pos,
                Quaternion.Euler(0f, yaws[i], 0f), scales[i], topY[i], true);
            centers[i] = stone.transform.position;
        }

        // 宝藏小平台
        Vector3 platformPos = bridgeEnd + axis * 18.2f + perp * 0.35f;
        treasureGroup.position = new Vector3(platformPos.x, 0f, platformPos.z);
        treasureGroup.rotation = Quaternion.LookRotation(axis, Vector3.up);
        BuildTreasurePlatform(treasureGroup, report);

        // 石块落点间距验收
        report.AppendLine("悬空石块高度(世界Y)：" + string.Join(" / ", topY.Select(v => v.ToString("F2")).ToArray()));
        for (int i = 0; i < 4; i++)
            report.AppendLine(string.Format("  石块{0}→{1}: {2:F2} m", i + 1, i + 2, Vector3.Distance(centers[i], centers[i + 1])));
        report.AppendLine(string.Format("  桥尾→石块1: {0:F2} m", Vector3.Distance(bridgeEnd, centers[0])));
        report.AppendLine(string.Format("  石块5→宝藏平台中心: {0:F2} m", Vector3.Distance(centers[4], platformPos)));
        report.AppendLine(string.Format("宝藏平台中心：({0:F2}, 0, {1:F2})，朝向 ({2:F2}, 0, {3:F2})",
            platformPos.x, platformPos.z, axis.x, axis.z));

        // 石块/平台下方的大范围掉落检测。
        GameObject stoneDrop = NewChild(jumpGroup, "Stone_DropZone").gameObject;
        Bounds dropBounds = new Bounds(centers[0], Vector3.zero);
        for (int i = 1; i < centers.Length; i++)
            dropBounds.Encapsulate(centers[i]);
        dropBounds.Encapsulate(platformPos + new Vector3(-3.5f, 0f, -3.5f));
        dropBounds.Encapsulate(platformPos + new Vector3(3.5f, 0f, 3.5f));
        BoxCollider dropCollider = stoneDrop.AddComponent<BoxCollider>();
        dropCollider.isTrigger = true;
        dropCollider.center = new Vector3(dropBounds.center.x, -2.15f, dropBounds.center.z);
        dropCollider.size = new Vector3(dropBounds.size.x + 4f, 3.5f, dropBounds.size.z + 4f);
        HazardZone dropHazard = stoneDrop.AddComponent<HazardZone>();
        dropHazard.damage = 1;
        dropHazard.returnToCheckpoint = true;
        report.AppendLine("石块/平台掉落检测区已生成，顶面 Y=-0.4");
    }

    static void BuildTreasurePlatform(Transform treasureRoot, StringBuilder report)
    {
        // 棕色地面，顶面 Y=0.1
        CreateBox("Ground", treasureRoot,
            new Vector3(0f, -0.02f, 0f), Quaternion.identity,
            new Vector3(5.8f, 0.24f, 5.0f), roadMat, true);

        // 按设计稿的 Hierarchy 分组
        Transform treesGroup = NewChild(treasureRoot, "Trees");
        Transform coinsGroup = NewChild(treasureRoot, "Coins");
        Transform chest = NewChild(treasureRoot, "Chest");
        chest.localPosition = new Vector3(0f, 0.1f, 1.25f);
        chest.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Transform rocksGroup = NewChild(treasureRoot, "Rocks");

        // 平台下方的岩石支撑（纯视觉，去掉碰撞体，防止接住掉落玩家）。
        PlaceModelTopAt("rock_largeD", rocksGroup, "Support_Rock",
            treasureRoot.TransformPoint(Vector3.zero), Quaternion.Euler(0f, 15f, 0f),
            10.0f, -0.05f, false);

        // 环绕平台的大型岩石（保留碰撞，作为围栏）。
        PlaceCliffAtLocal(rocksGroup, "Rock_Back_L", new Vector3(-2.65f, 0.1f, 2.05f), 1.0f, 2.2f, 1.35f, 12f);
        PlaceCliffAtLocal(rocksGroup, "Rock_Back_R", new Vector3(2.65f, 0.1f, 2.05f), 1.0f, 2.2f, 1.35f, -14f);
        PlaceCliffAtLocal(rocksGroup, "Rock_Back_Center", new Vector3(0f, 0.1f, 2.28f), 1.45f, 2.4f, 1.35f, 0f);
        PlaceCliffAtLocal(rocksGroup, "Rock_Front_L", new Vector3(-2.55f, 0.1f, -2.15f), 0.85f, 1.35f, 1.2f, 20f);
        PlaceCliffAtLocal(rocksGroup, "Rock_Front_R", new Vector3(2.55f, 0.1f, -2.15f), 0.85f, 1.35f, 1.2f, -22f);

        // 三棵低多边形树
        InstantiateModel("tree_cone", treesGroup, "Tree_01",
            treesGroup.TransformPoint(new Vector3(-1.35f, 0.1f, 1.55f)),
            treesGroup.rotation * Quaternion.Euler(0f, 20f, 0f), Vector3.one * 2.1f, false);
        InstantiateModel("tree_default", treesGroup, "Tree_02",
            treesGroup.TransformPoint(new Vector3(1.45f, 0.1f, 1.6f)),
            treesGroup.rotation * Quaternion.Euler(0f, -15f, 0f), Vector3.one * 2.2f, false);
        InstantiateModel("tree_oak", treesGroup, "Tree_03",
            treesGroup.TransformPoint(new Vector3(1.55f, 0.1f, -1.35f)),
            treesGroup.rotation * Quaternion.Euler(0f, 35f, 0f), Vector3.one * 1.9f, false);

        // 金币（5 枚，位于平台前半部）
        Vector3[] coinLocal =
        {
            new Vector3(0f, 0.95f, 0.05f),
            new Vector3(-0.75f, 0.95f, 0.3f),
            new Vector3(0.75f, 0.95f, 0.3f),
            new Vector3(-0.38f, 0.95f, 0.55f),
            new Vector3(0.38f, 0.95f, 0.55f),
        };
        for (int i = 0; i < coinLocal.Length; i++)
        {
            GameObject coin = (GameObject)PrefabUtility.InstantiatePrefab(coinPrefab, coinsGroup);
            coin.name = "Coin_A_" + (i + 1).ToString("00");
            coin.transform.localPosition = coinLocal[i];
            coin.transform.localRotation = Quaternion.identity;
            coin.transform.localScale = Vector3.one;
        }

        // 金色宝箱，放在平台靠后中央，正面朝向来路。
        BuildChest(chest);

        report.AppendLine(string.Format(
            "宝藏平台：地面 {0:F1} × {1:F1} m，树 3 棵，金币 5 枚，宝箱 1 个",
            5.8f, 5.0f));
    }

    static void PlaceCliffAtLocal(
        Transform parent, string name, Vector3 localPosition,
        float scaleX, float height, float scaleZ, float yaw)
    {
        Vector3 worldPos = parent.TransformPoint(localPosition);
        Quaternion worldRot = parent.rotation * Quaternion.Euler(0f, yaw, 0f);
        InstantiateModel("cliff_large_rock", parent, name, worldPos, worldRot,
            new Vector3(scaleX, height, scaleZ), true);
    }

    static void BuildChest(Transform chestRoot)
    {
        // 碰撞触发器：玩家靠近即可尝试打开。
        BoxCollider trigger = chestRoot.gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.7f, 0f);
        // 深度收窄，保证玩家先捡完平台前半部的金币，再触发开箱。
        trigger.size = new Vector3(1.55f, 1.5f, 0.7f);

        // 箱体
        CreateBox("Base", chestRoot, new Vector3(0f, 0.28f, 0f), Quaternion.identity,
            new Vector3(1.0f, 0.56f, 0.66f), goldMat, false);
        CreateBox("BaseTrim", chestRoot, new Vector3(0f, 0.04f, 0f), Quaternion.identity,
            new Vector3(1.08f, 0.08f, 0.74f), woodDarkMat, false);
        CreateBox("FrontBand", chestRoot, new Vector3(0f, 0.28f, 0.335f), Quaternion.identity,
            new Vector3(1.04f, 0.07f, 0.015f), woodDarkMat, false);
        CreateBox("Lock", chestRoot, new Vector3(0f, 0.35f, 0.348f), Quaternion.identity,
            new Vector3(0.15f, 0.2f, 0.035f), woodDarkMat, false);

        // 盖子，铰链在箱体后上缘；打开时绕局部 X 轴向后翻。
        Transform lidPivot = NewChild(chestRoot, "LidPivot");
        lidPivot.localPosition = new Vector3(0f, 0.56f, -0.33f);
        lidPivot.localRotation = Quaternion.identity;

        CreateBox("Lid", lidPivot, new Vector3(0f, 0.11f, 0.33f), Quaternion.identity,
            new Vector3(1.04f, 0.22f, 0.7f), goldMat, false);
        CreateBox("LidTrim", lidPivot, new Vector3(0f, 0.11f, 0.33f), Quaternion.identity,
            new Vector3(1.08f, 0.06f, 0.74f), woodDarkMat, false);

        TreasureChest script = chestRoot.gameObject.AddComponent<TreasureChest>();
        script.lid = lidPivot;
        script.ending = TreasureEnding.Valley;
    }

    // ---------------------------------------------------------------------
    // 山谷
    // ---------------------------------------------------------------------

    static void BuildValley(Transform bridgeRoot, Transform treasureRoot, Transform valleyGroup, StringBuilder report)
    {
        // 谷底大地面：位于主地面之下 6 米，填满西侧和桥下的远景。
        CreatePrimitive(PrimitiveType.Plane, "ValleyFloor", valleyGroup,
            new Vector3(-45f, -6f, 27f), new Vector3(5f, 1f, 5f), valleyMat, false);
        // 谷底河流
        CreatePrimitive(PrimitiveType.Plane, "Water", valleyGroup,
            new Vector3(-45f, -5.84f, 29f), new Vector3(4.5f, 1f, 1.0f), waterMat, false);

        // 主地面西边缘的崖壁遮住 Plane 的直边，桥下留出缺口。
        float[] edgeZ = { 18.5f, 21.0f, 23.5f, 26.0f, 34.5f, 37.0f, 39.5f };
        int edgeIndex = 0;
        foreach (float z in edgeZ)
        {
            float height = 6.0f + (edgeIndex % 3) * 0.35f;
            Vector3 pos = new Vector3(-29.95f - (edgeIndex % 2) * 0.1f, -6f, z);
            Quaternion rot = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, (edgeIndex % 2 == 0) ? 3f : -4f, 0f);
            InstantiateModel("cliff_large_rock", valleyGroup,
                "Cliff_Edge_West_" + (edgeIndex + 1).ToString("00"), pos, rot,
                new Vector3(2.8f, height, 1.8f), false);
            edgeIndex++;
        }

        // 北侧远景岩壁，让宝藏平台后方有山体背景。
        for (int i = 0; i < 9; i++)
        {
            float x = -31f - i * 3.0f;
            float height = 6.4f + (i % 3) * 0.5f;
            Vector3 pos = new Vector3(x, -6.2f, 41.5f + (i % 2) * 0.4f);
            Quaternion rot = Quaternion.Euler(0f, (i % 2 == 0) ? 4f : -6f, 0f);
            InstantiateModel("cliff_large_rock", valleyGroup,
                "Cliff_Back_" + (i + 1).ToString("00"), pos, rot,
                new Vector3(3.1f, height, 1.7f), false);
        }

        // 谷底零散的岩石（纯视觉）；避免挡住桥下和石块下方。
        Vector3[] valleyRocks =
        {
            new Vector3(-33f, -6f, 20f),
            new Vector3(-58f, -6f, 29f),
            new Vector3(-45f, -6f, 37f),
            new Vector3(-60f, -6f, 18f),
            new Vector3(-36f, -6f, 12f),
        };
        string[] valleyRockModels = { "rock_largeD", "rock_largeF", "rock_largeB", "rock_largeA", "rock_largeC" };
        for (int i = 0; i < valleyRocks.Length; i++)
        {
            Vector3 pos = valleyRocks[i];
            pos.y = -6f;
            InstantiateModel(valleyRockModels[i], valleyGroup, "ValleyRock_0" + (i + 1),
                pos, Quaternion.Euler(0f, i * 37f, 0f), Vector3.one * (4.5f + (i % 3) * 0.8f), false);
        }

        report.AppendLine("山谷：谷底 Y=-6，河流 Y=-5.84，西边缘崖壁 7 块，远景岩壁 9 块，谷底岩石 5 块");
    }

    // ---------------------------------------------------------------------
    // 检查点与掉落区域
    // ---------------------------------------------------------------------

    static void BuildMarkersAndHazards(
        PathData path, Transform bridgeRoot, Transform jumpGroup, Transform markerGroup, StringBuilder report)
    {
        // 路线 A 入口检查点：玩家刚进入路线就记录一次重生点。
        float startArc = 0.8f;
        Vector2 cpStart2 = path.PointAt(startArc);
        Vector2 cpStartTan = path.TangentAt(startArc);
        GameObject startCheckpoint = new GameObject("Checkpoint_RouteA_Start");
        startCheckpoint.transform.SetParent(markerGroup, false);
        startCheckpoint.transform.position = new Vector3(cpStart2.x, 0.2f, cpStart2.y);
        startCheckpoint.transform.rotation =
            Quaternion.LookRotation(new Vector3(cpStartTan.x, 0f, cpStartTan.y).normalized, Vector3.up);

        BoxCollider startCollider = startCheckpoint.AddComponent<BoxCollider>();
        startCollider.isTrigger = true;
        startCollider.size = new Vector3(2.4f, 2.0f, 1.0f);
        startCollider.center = Vector3.zero;
        startCheckpoint.AddComponent<Checkpoint>();

        // 可见的检查点石碑，放在分岔平台靠左出口的角落，避免占用路线 A 的窄路。
        GameObject stele = InstantiateModel(
            "statue_obelisk", markerGroup, "Checkpoint_RouteA_Stele",
            new Vector3(-3.0f, 0.12f, 28.85f), Quaternion.Euler(0f, 105f, 0f),
            Vector3.one * 1.8f, false);
        if (stele != null)
        {
            BoxCollider markerCollider = stele.AddComponent<BoxCollider>();
            markerCollider.size = new Vector3(0.30f, 0.88f, 0.30f);
            markerCollider.center = new Vector3(0f, 0.44f, 0f);
        }

        // 断桥前 1.4 米处的检查点
        float checkpointArc = RoadTotal - 1.4f;
        Vector2 cp2 = path.PointAt(checkpointArc);
        Vector2 cpt2 = path.TangentAt(checkpointArc);
        GameObject checkpoint = new GameObject("Checkpoint_RouteA_Bridge");
        checkpoint.transform.SetParent(markerGroup, false);
        checkpoint.transform.position = new Vector3(cp2.x, 0.2f, cp2.y);
        checkpoint.transform.rotation = Quaternion.LookRotation(new Vector3(cpt2.x, 0f, cpt2.y).normalized, Vector3.up);

        BoxCollider cpCollider = checkpoint.AddComponent<BoxCollider>();
        cpCollider.isTrigger = true;
        cpCollider.size = new Vector3(2.4f, 2.0f, 1.0f);
        cpCollider.center = Vector3.zero;
        checkpoint.AddComponent<Checkpoint>();

        // 跨过断桥后的检查点：掉落石块时从桥尾重新尝试，不必重走整段山路。
        Vector3 afterBridgePos = bridgeRoot.TransformPoint(new Vector3(0f, 0f, BridgeStartLen + BridgeGapLen + 1.4f));
        GameObject afterBridgeCheckpoint = new GameObject("Checkpoint_RouteA_AfterBridge");
        afterBridgeCheckpoint.transform.SetParent(markerGroup, false);
        afterBridgeCheckpoint.transform.position = afterBridgePos + Vector3.up * 0.2f;
        afterBridgeCheckpoint.transform.rotation = bridgeRoot.rotation;

        BoxCollider afterCollider = afterBridgeCheckpoint.AddComponent<BoxCollider>();
        afterCollider.isTrigger = true;
        afterCollider.size = new Vector3(2.0f, 2.0f, 1.0f);
        afterCollider.center = Vector3.zero;
        afterBridgeCheckpoint.AddComponent<Checkpoint>();

        report.AppendLine(string.Format(
            "入口检查点：({0:F2}, 0.20, {1:F2})，入口放置可见石碑", cpStart2.x, cpStart2.y));
        report.AppendLine(string.Format(
            "检查点：位于断桥前 1.4 m，世界坐标 ({0:F2}, 0.20, {1:F2})", cp2.x, cp2.y));
        report.AppendLine(string.Format(
            "断桥对岸检查点：({0:F2}, 0.20, {1:F2})，石块掉落会回到这里",
            afterBridgePos.x, afterBridgePos.z));
        report.AppendLine("掉落区域：桥下 Gap_DropZone + 石块/平台下方 Stone_DropZone，均返回最近检查点");
    }
}
