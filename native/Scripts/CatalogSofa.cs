using Godot;
using System;
using System.Collections.Generic;

namespace Homeform;

// Dimensions are in meters. Hidden construction is inferred from the reference photo.
public static class CatalogSofa
{
	private static readonly Dictionary<(Vector3, float, bool), ArrayMesh> Meshes = new();
	public static Node3D Create(string color = "#a18c76")
	{
		var root = new Node3D { Name = "CatalogSofa204" };
		var fabric = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = .96f };
		var wood = new StandardMaterial3D { AlbedoColor = new Color("#b49162"), Roughness = .72f };

		AddPad(root, "Base", new Vector3(1.82f,.15f,.79f), new Vector3(0,.245f,0), .018f, fabric);
		AddPad(root, "BackFrame", new Vector3(1.8f,.37f,.12f), new Vector3(0,.505f,-.385f), .025f, fabric);
		foreach (float side in new[] { -1f, 1f })
		{
			AddPad(root, "Arm", new Vector3(.12f,.49f,.89f), new Vector3(side*.96f,.395f,0), .018f, fabric);
			foreach (float z in new[] { -.345f, .345f })
			{
				var leg = new MeshInstance3D
				{
					Name = "WoodLeg",
					Position = new Vector3(side*.88f,.075f,z),
					Mesh = new CylinderMesh { TopRadius = .022f, BottomRadius = .017f, Height = .15f, RadialSegments = 20 },
					MaterialOverride = wood
				};
				root.AddChild(leg);
			}
		}
		foreach (float x in new[] { -.45f, .45f })
		{
			AddPad(root, "SeatCushion", new Vector3(.895f,.12f,.61f), new Vector3(x,.38f,.105f), .036f, fabric);
			var back = AddPad(root, "TuftedBackCushion", new Vector3(.895f,.35f,.155f), new Vector3(x,.595917f,-.282f), .035f, fabric, true);
			back.RotationDegrees = new Vector3(-8,0,0);
		}
		return root;
	}

	private static MeshInstance3D AddPad(Node3D root, string name, Vector3 size, Vector3 position,
		float radius, Material material, bool tufted = false)
	{
		var mesh = new MeshInstance3D { Name = name, Position = position, Mesh = RoundedPad(size, radius, tufted), MaterialOverride = material };
		root.AddChild(mesh);
		return mesh;
	}

	private static ArrayMesh RoundedPad(Vector3 size, float radius, bool tufted)
	{
		var key = (size, radius, tufted);
		if (Meshes.TryGetValue(key, out var cached)) return cached;
		var surface = new SurfaceTool();
		surface.Begin(Mesh.PrimitiveType.Triangles);
		surface.SetSmoothGroup(0);
		var half = size / 2;
		var inner = half - Vector3.One * radius;
		// Each face is sampled independently. The bevel normals meet smoothly at its edges.
		for (int axis = 0; axis < 3; axis++)
		foreach (float sign in new[] { -1f, 1f })
		{
			int u = (axis + 1) % 3;
			int v = (axis + 2) % 3;
			int steps = tufted && axis == 2 && sign > 0 ? 64 : 16;
			Vector3 Point(int column, int row)
			{
				var point = Vector3.Zero;
				point[axis] = half[axis] * sign;
				point[u] = Mathf.Lerp(-half[u], half[u], (float)column/steps);
				point[v] = Mathf.Lerp(-half[v], half[v], (float)row/steps);
				var core = point.Clamp(-inner, inner);
				point = core + (point-core).Normalized()*radius;
				if (tufted && axis == 2 && sign > 0)
				{
					// Three horizontal rows and five vertical columns form the stitched grid.
					float indentation = 0;
					for (int col = 1; col <= 5; col++)
					for (int line = 1; line <= 2; line++)
					{
						float dx = (point.X - (-half.X + size.X*col/6))/.022f;
						float dy = (point.Y - (-half.Y + size.Y*line/3))/.018f;
						indentation += .012f*Mathf.Exp(-(dx*dx+dy*dy));
					}
					float seamX = Mathf.Sin((point.X+half.X)/size.X*6*Mathf.Pi);
					float seamY = Mathf.Sin((point.Y+half.Y)/size.Y*3*Mathf.Pi);
					indentation += .0025f*Mathf.Exp(-seamX*seamX*150) + .0025f*Mathf.Exp(-seamY*seamY*150);
					float edgeFade = Mathf.SmoothStep(0,.04f,half.X-Mathf.Abs(point.X))
						* Mathf.SmoothStep(0,.025f,half.Y-Mathf.Abs(point.Y));
					point.Z -= indentation*edgeFade;
				}
				return point;
			}
			for (int row = 0; row < steps; row++)
			for (int col = 0; col < steps; col++)
			{
				var a = Point(col,row);
				var b = Point(col+1,row);
				var c = Point(col+1,row+1);
				var d = Point(col,row+1);
				// Godot uses clockwise front faces.
				var vertices = sign > 0 ? new[] { a,c,b,a,d,c } : new[] { a,b,c,a,c,d };
				foreach (var vertex in vertices) surface.AddVertex(vertex);
			}
		}
		surface.GenerateNormals();
		surface.Index();
		var result = surface.Commit();
		Meshes.Add(key, result);
		return result;
	}
}
