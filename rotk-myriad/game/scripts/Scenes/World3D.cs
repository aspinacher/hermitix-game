using Godot;
using Tstd.Core;

namespace Tstd.Scenes;

/// 3D 世界层（docs/17 腐烂国度式斜俯视）：地形合并网格 + 斜俯相机 + 玩家小人
/// 挂 SubViewport 下（像素化渲染 480x360 再拉伸）
public partial class World3D : Node3D
{
    private Camera3D _cam = null!;
    private Node3D _player = null!;
    private MapDef? _map;

    public void Setup(MapDef map)
    {
        _map = map;
        BuildTerrain();
        BuildPlayer();
        SetupCamera();
    }

    /// 地形：按 tile 类型分组合并 Mesh（每类一个 MeshInstance3D）
    private void BuildTerrain()
    {
        if (_map == null) return;
        var stFloor = NewSt();
        var stWall = NewSt();
        var stGrass = NewSt();
        var stRoad = NewSt();
        var stWater = NewSt();
        var stTree = NewSt();
        var stMount = NewSt();

        for (int y = 0; y < _map.H && y < _map.Tiles.Count; y++)
        {
            string row = _map.Tiles[y];
            for (int x = 0; x < _map.W && x < row.Length; x++)
            {
                char ch = row[x];
                float h = 0f;
                var c = new Color(0.55f, 0.42f, 0.30f);
                SurfaceTool target = stFloor;
                bool box = false;
                switch (ch)
                {
                    case '.': c = new Color(0.62f, 0.48f, 0.34f); target = stFloor; break;
                    case '#': c = new Color(0.52f, 0.36f, 0.28f); target = stWall; box = true; h = 1.1f; break;
                    case ',': c = new Color(0.32f, 0.55f, 0.30f); target = stGrass; h = 0.02f; break;
                    case '/': case 'b': c = new Color(0.72f, 0.62f, 0.44f); target = stRoad; break;
                    case 'f': c = new Color(0.22f, 0.42f, 0.22f); target = stTree; box = true; h = 1.5f; break;
                    case 'm': c = new Color(0.45f, 0.42f, 0.40f); target = stMount; box = true; h = 2.2f; break;
                    case 'w': c = new Color(0.20f, 0.42f, 0.65f); target = stWater; h = -0.25f; break;
                    case 'D': case 'W': target = stFloor; break;
                    default: target = stFloor; break;
                }
                if (box) AddBox(target, x, y, h, c);
                else AddQuad(target, x, y, h, c);
            }
        }
        Commit(stFloor, "floor");
        Commit(stGrass, "grass");
        Commit(stRoad, "road");
        Commit(stWater, "water");
        Commit(stWall, "wall");
        Commit(stTree, "tree");
        Commit(stMount, "mountain");
    }

    private static SurfaceTool NewSt()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        return st;
    }

    /// 平面格子（2 三角形），行沿 Z 轴
    private static void AddQuad(SurfaceTool st, int x, int y, float h, Color c)
    {
        var v0 = new Vector3(x, h, y);
        var v1 = new Vector3(x + 1, h, y);
        var v2 = new Vector3(x + 1, h, y + 1);
        var v3 = new Vector3(x, h, y + 1);
        st.SetColor(c);
        st.AddVertex(v0); st.AddVertex(v1); st.AddVertex(v2);
        st.AddVertex(v0); st.AddVertex(v2); st.AddVertex(v3);
    }

    /// 立方块（6 面，顶亮/南北中暗）
    private static void AddBox(SurfaceTool st, int x, int y, float h, Color c)
    {
        var cDark = c * 0.7f; cDark.A = 1f;
        var cTop = new Color(Mathf.Min(c.R * 1.2f, 1f), Mathf.Min(c.G * 1.2f, 1f), Mathf.Min(c.B * 1.2f, 1f));
        var a = new Vector3(x, 0, y); var b = new Vector3(x + 1, 0, y); var cc = new Vector3(x + 1, 0, y + 1); var d = new Vector3(x, 0, y + 1);
        var aT = new Vector3(x, h, y); var bT = new Vector3(x + 1, h, y); var cT = new Vector3(x + 1, h, y + 1); var dT = new Vector3(x, h, y + 1);
        st.SetColor(cTop); st.AddVertex(aT); st.AddVertex(bT); st.AddVertex(cT); st.AddVertex(aT); st.AddVertex(cT); st.AddVertex(dT);
        st.SetColor(c); st.AddVertex(d); st.AddVertex(cc); st.AddVertex(cT); st.AddVertex(d); st.AddVertex(cT); st.AddVertex(dT);
        st.SetColor(cDark); st.AddVertex(a); st.AddVertex(aT); st.AddVertex(bT); st.AddVertex(a); st.AddVertex(bT); st.AddVertex(b);
        st.SetColor(cDark); st.AddVertex(a); st.AddVertex(d); st.AddVertex(dT); st.AddVertex(a); st.AddVertex(dT); st.AddVertex(aT);
        st.SetColor(c); st.AddVertex(b); st.AddVertex(bT); st.AddVertex(cT); st.AddVertex(b); st.AddVertex(cT); st.AddVertex(cc);
    }

    private void Commit(SurfaceTool st, string tag)
    {
        var mesh = st.Commit();
        if (mesh == null) return;
        var mi = new MeshInstance3D { Name = "tile_" + tag, Mesh = mesh };
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        mi.MaterialOverride = mat;
        AddChild(mi);
    }

    /// 玩家：3D 小人（身盒+头盒高亮）
    private void BuildPlayer()
    {
        _player = new Node3D();
        var bodyM = new BoxMesh { Size = new Vector3(0.45f, 0.55f, 0.3f) };
        var body = new MeshInstance3D { Mesh = bodyM, Position = new Vector3(0, 0.42f, 0) };
        var matB = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.8f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        body.MaterialOverride = matB;
        var headM = new BoxMesh { Size = new Vector3(0.3f, 0.3f, 0.3f) };
        var head = new MeshInstance3D { Mesh = headM, Position = new Vector3(0, 0.85f, 0) };
        var matH = new StandardMaterial3D { AlbedoColor = new Color(0.97f, 0.84f, 0.68f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        head.MaterialOverride = matH;
        _player.AddChild(body); _player.AddChild(head);
        AddChild(_player);
    }

    /// 斜俯相机（俯角约 50 度，跟随玩家）
    private void SetupCamera()
    {
        _cam = new Camera3D { Name = "Cam3D" };
        AddChild(_cam);
        var light = new DirectionalLight3D { ShadowEnabled = false };
        light.RotationDegrees = new Vector3(-55, -35, 0);
        AddChild(light);
        FollowPlayer();
    }

    public void FollowPlayer()
    {
        var st = Main.I.State;
        float px = st.X + 0.5f, pz = st.Y + 0.5f;
        if (_player != null) _player.Position = new Vector3(px, 0, pz);
        if (_cam != null)
        {
            _cam.Position = new Vector3(px - 2.2f, 6.2f, pz + 5.2f);
            _cam.LookAt(new Vector3(px, 0, pz), Vector3.Up);
        }
    }
}
