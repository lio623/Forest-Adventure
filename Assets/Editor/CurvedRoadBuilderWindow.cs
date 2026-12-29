using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 弯曲道路平滑生成器。
/// 菜单：Tools > 关卡工具 > 弯曲道路平滑生成器
/// 按中心线控制点生成一整块带碰撞体的连续道路网格，避免方块拼接产生的接缝。
/// </summary>
public class CurvedRoadBuilderWindow : EditorWindow
{
    const string DefaultMaterialPath = "Assets/Materials/Mat_Road.mat";
    const string GeneratedObjectName = "DeepForestRoad_Smooth";
    const string GeneratedFolder = "Assets/Generated";
    const string GeneratedMeshPath = "Assets/Generated/DeepForestRoad_Smooth.asset";

    static readonly Vector2[] DefaultPoints =
    {
        new Vector2(0f, 18.8f),
        new Vector2(0f, 20.2f),
        new Vector2(1.2f, 21.6f),
        new Vector2(2.4f, 23.0f),
        new Vector2(2.2f, 24.4f),
        new Vector2(1.7f, 25.3f),
        new Vector2(0.4f, 27.0f),
    };

    [SerializeField] List<Vector2> points = new List<Vector2>();
    [SerializeField] float roadWidth = 3.2f;
    [SerializeField] float topY = 0.1f;
    [SerializeField] float thickness = 0.1f;
    [SerializeField] int subdivisions = 16;
    [SerializeField] Material roadMaterial;

    Vector2 pointScroll;

    [MenuItem("Tools/关卡工具/弯曲道路平滑生成器")]
    public static void OpenWindow()
    {
        CurvedRoadBuilderWindow window = GetWindow<CurvedRoadBuilderWindow>("弯曲道路生成器");
        window.minSize = new Vector2(430f, 540f);
        window.Show();
    }

    void OnEnable()
    {
        if (points == null || points.Count < 2)
            points = new List<Vector2>(DefaultPoints);

        if (roadMaterial == null)
            roadMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "按路径顺序编辑中心点（X, Z），生成后会得到一整块连续道路，转弯不再有接缝。\n" +
            "生成前请先处理旧的直路和方块路。",
            MessageType.Info);

        roadMaterial = (Material)EditorGUILayout.ObjectField(
            "道路材质", roadMaterial, typeof(Material), false);

        EditorGUILayout.Space();
        roadWidth = EditorGUILayout.FloatField("路宽", roadWidth);
        topY = EditorGUILayout.FloatField("路面高度 Y", topY);
        thickness = EditorGUILayout.FloatField("路面厚度", thickness);
        subdivisions = EditorGUILayout.IntSlider("每段细分", subdivisions, 4, 40);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("中心线控制点（按路径顺序）");

        pointScroll = EditorGUILayout.BeginScrollView(
            pointScroll, GUILayout.MinHeight(170f), GUILayout.MaxHeight(280f));

        int removeIndex = -1;
        for (int i = 0; i < points.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField((i + 1).ToString(), GUILayout.Width(24f));
            points[i] = EditorGUILayout.Vector2Field("", points[i]);
            if (GUILayout.Button("删除", GUILayout.Width(52f)))
                removeIndex = i;
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();

        if (removeIndex >= 0)
            points.RemoveAt(removeIndex);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("添加控制点"))
        {
            if (points.Count == 0)
            {
                points.Add(new Vector2(0f, 18.8f));
            }
            else
            {
                Vector2 last = points[points.Count - 1];
                points.Add(last + new Vector2(0f, 1.5f));
            }
        }

        if (GUILayout.Button("恢复默认主线"))
            points = new List<Vector2>(DefaultPoints);
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space();
        if (GUILayout.Button("生成平滑道路", GUILayout.Height(32f)))
            GenerateRoad();

        EditorGUILayout.HelpBox(
            "生成后：删除或禁用旧的方块路和 RoadJoint 盖板，检查栅栏、树是否要跟着新路面调整。\n" +
            "网格资产保存在 Assets/Generated/。",
            MessageType.None);
    }

    void GenerateRoad()
    {
        if (points == null || points.Count < 2)
        {
            EditorUtility.DisplayDialog("无法生成", "至少需要两个中心线控制点。", "确定");
            return;
        }

        if (roadMaterial == null)
            roadMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);

        if (roadMaterial == null)
        {
            EditorUtility.DisplayDialog("无法生成", "请先指定道路材质。", "确定");
            return;
        }

        if (roadWidth <= 0.1f || subdivisions < 2)
        {
            EditorUtility.DisplayDialog(
                "参数错误", "路宽必须大于 0.1，细分必须至少为 2。", "确定");
            return;
        }

        GameObject existing = GameObject.Find(GeneratedObjectName);
        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog(
                    "覆盖道路",
                    "场景中已经有 “" + GeneratedObjectName + "”。继续会删除它并重新生成。",
                    "覆盖",
                    "取消"))
                return;

            Undo.DestroyObjectImmediate(existing);
        }

        if (!AssetDatabase.IsValidFolder(GeneratedFolder))
            AssetDatabase.CreateFolder("Assets", "Generated");

        if (AssetDatabase.LoadAssetAtPath<Mesh>(GeneratedMeshPath) != null)
            AssetDatabase.DeleteAsset(GeneratedMeshPath);

        Mesh mesh = BuildRoadMesh(points, roadWidth, topY, thickness, subdivisions);
        mesh.name = GeneratedObjectName;
        AssetDatabase.CreateAsset(mesh, GeneratedMeshPath);

        GameObject road = new GameObject(GeneratedObjectName);
        road.transform.position = Vector3.zero;
        road.transform.rotation = Quaternion.identity;
        road.transform.localScale = Vector3.one;

        MeshFilter filter = road.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = road.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = roadMaterial;

        MeshCollider collider = road.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        collider.convex = false;

        Undo.RegisterCreatedObjectUndo(road, "生成平滑道路");
        Selection.activeGameObject = road;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log("已生成平滑道路：" + GeneratedObjectName);
    }

    static Mesh BuildRoadMesh(
        List<Vector2> controlPoints, float width, float topY, float thickness, int subdivisions)
    {
        List<Vector2> centers = SampleCenterline(controlPoints, subdivisions);
        int count = centers.Count;
        float halfWidth = width * 0.5f;
        float bottomY = topY - thickness;

        List<Vector2> leftEdges = new List<Vector2>(count);
        List<Vector2> rightEdges = new List<Vector2>(count);

        for (int i = 0; i < count; i++)
        {
            Vector2 tangent = SampleTangent(centers, i);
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
            int nextLeft = left + 2;
            int nextRight = left + 3;

            triangles.Add(left);
            triangles.Add(nextLeft);
            triangles.Add(right);

            triangles.Add(right);
            triangles.Add(nextLeft);
            triangles.Add(nextRight);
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
            int top = bottom + 1;
            int nextBottom = bottom + 2;
            int nextTop = bottom + 3;

            triangles.Add(bottom);
            triangles.Add(nextBottom);
            triangles.Add(top);

            triangles.Add(top);
            triangles.Add(nextBottom);
            triangles.Add(nextTop);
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
            int top = bottom + 1;
            int nextBottom = bottom + 2;
            int nextTop = bottom + 3;

            triangles.Add(bottom);
            triangles.Add(top);
            triangles.Add(nextBottom);

            triangles.Add(top);
            triangles.Add(nextTop);
            triangles.Add(nextBottom);
        }

        // 起点封口
        int startCap = vertices.Count;
        vertices.Add(new Vector3(leftEdges[0].x, bottomY, leftEdges[0].y));
        vertices.Add(new Vector3(leftEdges[0].x, topY, leftEdges[0].y));
        vertices.Add(new Vector3(rightEdges[0].x, bottomY, rightEdges[0].y));
        vertices.Add(new Vector3(rightEdges[0].x, topY, rightEdges[0].y));
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(0f, 1f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f));
        triangles.Add(startCap);
        triangles.Add(startCap + 1);
        triangles.Add(startCap + 2);
        triangles.Add(startCap + 1);
        triangles.Add(startCap + 3);
        triangles.Add(startCap + 2);

        // 终点封口
        int last = count - 1;
        int endCap = vertices.Count;
        vertices.Add(new Vector3(leftEdges[last].x, bottomY, leftEdges[last].y));
        vertices.Add(new Vector3(leftEdges[last].x, topY, leftEdges[last].y));
        vertices.Add(new Vector3(rightEdges[last].x, bottomY, rightEdges[last].y));
        vertices.Add(new Vector3(rightEdges[last].x, topY, rightEdges[last].y));
        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(0f, 1f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f));
        triangles.Add(endCap);
        triangles.Add(endCap + 2);
        triangles.Add(endCap + 1);
        triangles.Add(endCap + 1);
        triangles.Add(endCap + 2);
        triangles.Add(endCap + 3);

        Mesh mesh = new Mesh();
        mesh.name = GeneratedObjectName;
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        return mesh;
    }

    static List<Vector2> SampleCenterline(List<Vector2> controlPoints, int subdivisions)
    {
        List<Vector2> sampled = new List<Vector2>();

        for (int i = 0; i < controlPoints.Count - 1; i++)
        {
            Vector2 p0 = controlPoints[Mathf.Max(i - 1, 0)];
            Vector2 p1 = controlPoints[i];
            Vector2 p2 = controlPoints[i + 1];
            Vector2 p3 = controlPoints[Mathf.Min(i + 2, controlPoints.Count - 1)];

            for (int s = 0; s < subdivisions; s++)
            {
                float t = (float)s / subdivisions;
                sampled.Add(CatmullRom(p0, p1, p2, p3, t));
            }
        }

        sampled.Add(controlPoints[controlPoints.Count - 1]);
        return sampled;
    }

    static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;

        Vector2 value = p1 * 2f;
        value += (p2 - p0) * t;
        value += (p0 * 2f - p1 * 5f + p2 * 4f - p3) * t2;
        value += (p3 - p0 + (p1 * 3f) - (p2 * 3f)) * t3;
        return value * 0.5f;
    }

    static Vector2 SampleTangent(List<Vector2> centers, int index)
    {
        Vector2 a = centers[Mathf.Max(index - 1, 0)];
        Vector2 b = centers[Mathf.Min(index + 1, centers.Count - 1)];
        Vector2 tangent = b - a;

        if (tangent.sqrMagnitude < 1e-8f)
            return Vector2.up;

        return tangent.normalized;
    }
}
