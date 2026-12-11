using GomEngin_CSharp.Libs.GomEngine;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Program;

/// <summary>
/// UI 用网格工具：生成边长为 1、以原点为中心的四边形，
/// 配合 GE_Transform.scale 即可当作任意尺寸的 UI 面板使用。
/// </summary>
public static class GE_UIMeshUtil
{
    public static GE_Mesh CreateQuad()
    {
        GE_Mesh mesh = new GE_Mesh();

        mesh.vertices.Add(new Vector3(-0.5f, -0.5f, 0f));
        mesh.vertices.Add(new Vector3(0.5f, -0.5f, 0f));
        mesh.vertices.Add(new Vector3(0.5f, 0.5f, 0f));
        mesh.vertices.Add(new Vector3(-0.5f, 0.5f, 0f));

        mesh.uv0.Add(new Vector2(0f, 0f));
        mesh.uv0.Add(new Vector2(1f, 0f));
        mesh.uv0.Add(new Vector2(1f, 1f));
        mesh.uv0.Add(new Vector2(0f, 1f));

        for (int i = 0; i < 4; i++)
        {
            mesh.normals.Add(new Vector3(0f, 0f, 1f));
            mesh.tangents.Add(new Vector3(1f, 0f, 0f));
        }

        mesh.frags.Add(new Vector3i(0, 1, 2));
        mesh.frags.Add(new Vector3i(0, 2, 3));

        return mesh;
    }
}
