using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine;

public class GE_Mesh
{
    public List<Vector3> vertices = new List<Vector3>();
    public List<Vector3i> frags = new List<Vector3i>();
    public List<Vector3> normals = new List<Vector3>();
    public List<Vector3> tangents = new List<Vector3>();
    public List<Vector2> uv0 = new List<Vector2>();
    public List<Vector2> uv1 = new List<Vector2>();
    public List<Vector2> uv2 = new List<Vector2>();
    public List<Vector2> uv3 = new List<Vector2>();
    public List<Color4> colors = new List<Color4>();
}

public class GE_BuiltinMesh
{
    public static GE_Mesh CubeMesh = CreateCubeMesh();
    public static GE_Mesh SphereMesh = CreateSphereMesh(32, 16);

    private static GE_Mesh CreateCubeMesh()
    {
        var mesh = new GE_Mesh();

        // Cube vertices (6 faces, 4 vertices each = 24 vertices)
        // Each face has its own vertices for proper normals
        mesh.vertices = new List<Vector3>
        {
            // Front face (Z+)
            new Vector3(-0.5f, -0.5f,  0.5f), // 0
            new Vector3( 0.5f, -0.5f,  0.5f), // 1
            new Vector3( 0.5f,  0.5f,  0.5f), // 2
            new Vector3(-0.5f,  0.5f,  0.5f), // 3

            // Back face (Z-)
            new Vector3( 0.5f, -0.5f, -0.5f), // 4
            new Vector3(-0.5f, -0.5f, -0.5f), // 5
            new Vector3(-0.5f,  0.5f, -0.5f), // 6
            new Vector3( 0.5f,  0.5f, -0.5f), // 7

            // Top face (Y+)
            new Vector3(-0.5f,  0.5f,  0.5f), // 8
            new Vector3( 0.5f,  0.5f,  0.5f), // 9
            new Vector3( 0.5f,  0.5f, -0.5f), // 10
            new Vector3(-0.5f,  0.5f, -0.5f), // 11

            // Bottom face (Y-)
            new Vector3(-0.5f, -0.5f, -0.5f), // 12
            new Vector3( 0.5f, -0.5f, -0.5f), // 13
            new Vector3( 0.5f, -0.5f,  0.5f), // 14
            new Vector3(-0.5f, -0.5f,  0.5f), // 15

            // Right face (X+)
            new Vector3( 0.5f, -0.5f,  0.5f), // 16
            new Vector3( 0.5f, -0.5f, -0.5f), // 17
            new Vector3( 0.5f,  0.5f, -0.5f), // 18
            new Vector3( 0.5f,  0.5f,  0.5f), // 19

            // Left face (X-)
            new Vector3(-0.5f, -0.5f, -0.5f), // 20
            new Vector3(-0.5f, -0.5f,  0.5f), // 21
            new Vector3(-0.5f,  0.5f,  0.5f), // 22
            new Vector3(-0.5f,  0.5f, -0.5f), // 23
        };

        // Normals for each face
        mesh.normals = new List<Vector3>
        {
            // Front face
            new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 1),
            // Back face
            new Vector3(0, 0, -1), new Vector3(0, 0, -1), new Vector3(0, 0, -1), new Vector3(0, 0, -1),
            // Top face
            new Vector3(0, 1, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 0),
            // Bottom face
            new Vector3(0, -1, 0), new Vector3(0, -1, 0), new Vector3(0, -1, 0), new Vector3(0, -1, 0),
            // Right face
            new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0),
            // Left face
            new Vector3(-1, 0, 0), new Vector3(-1, 0, 0), new Vector3(-1, 0, 0), new Vector3(-1, 0, 0),
        };

        // Tangents (all facing +X direction for simplicity, adjusted per face)
        mesh.tangents = new List<Vector3>
        {
            // Front face
            new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0),
            // Back face
            new Vector3(-1, 0, 0), new Vector3(-1, 0, 0), new Vector3(-1, 0, 0), new Vector3(-1, 0, 0),
            // Top face
            new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0),
            // Bottom face
            new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 0),
            // Right face
            new Vector3(0, 0, -1), new Vector3(0, 0, -1), new Vector3(0, 0, -1), new Vector3(0, 0, -1),
            // Left face
            new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 1),
        };

        // UV coordinates
        mesh.uv0 = new List<Vector2>
        {
            // Front face
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
            // Back face
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
            // Top face
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
            // Bottom face
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
            // Right face
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
            // Left face
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
        };

        // Triangles (2 triangles per face, 6 faces = 12 triangles = 36 indices)
        mesh.frags = new List<Vector3i>
        {
            // Front face
            new Vector3i(0, 1, 2), new Vector3i(0, 2, 3),
            // Back face
            new Vector3i(4, 5, 6), new Vector3i(4, 6, 7),
            // Top face
            new Vector3i(8, 9, 10), new Vector3i(8, 10, 11),
            // Bottom face
            new Vector3i(12, 13, 14), new Vector3i(12, 14, 15),
            // Right face
            new Vector3i(16, 17, 18), new Vector3i(16, 18, 19),
            // Left face
            new Vector3i(20, 21, 22), new Vector3i(20, 22, 23),
        };

        return mesh;
    }

    private static GE_Mesh CreateSphereMesh(int longitudeSegments = 32, int latitudeSegments = 16)
    {
        var mesh = new GE_Mesh();
        float radius = 0.5f;

        // Generate vertices
        for (int lat = 0; lat <= latitudeSegments; lat++)
        {
            float theta = (float)lat * MathF.PI / latitudeSegments;
            float sinTheta = MathF.Sin(theta);
            float cosTheta = MathF.Cos(theta);

            for (int lon = 0; lon <= longitudeSegments; lon++)
            {
                float phi = (float)lon * 2.0f * MathF.PI / longitudeSegments;
                float sinPhi = MathF.Sin(phi);
                float cosPhi = MathF.Cos(phi);

                // Vertex position
                Vector3 position = new Vector3(
                    cosPhi * sinTheta,
                    cosTheta,
                    sinPhi * sinTheta
                ) * radius;

                mesh.vertices.Add(position);

                // Normal (same direction as position for sphere, normalized)
                mesh.normals.Add(position.Normalized());

                // Tangent (perpendicular to normal, along longitude direction)
                Vector3 tangent = new Vector3(-sinPhi, 0, cosPhi).Normalized();
                mesh.tangents.Add(tangent);

                // UV coordinates
                float u = (float)lon / longitudeSegments;
                float v = (float)lat / latitudeSegments;
                mesh.uv0.Add(new Vector2(u, v));
            }
        }

        // Generate triangles
        for (int lat = 0; lat < latitudeSegments; lat++)
        {
            for (int lon = 0; lon < longitudeSegments; lon++)
            {
                int first = lat * (longitudeSegments + 1) + lon;
                int second = first + longitudeSegments + 1;

                mesh.frags.Add(new Vector3i(first, second, first + 1));
                mesh.frags.Add(new Vector3i(second, second + 1, first + 1));
            }
        }

        return mesh;
    }
}