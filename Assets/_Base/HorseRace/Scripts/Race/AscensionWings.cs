using System;
using UnityEngine;

namespace HorseRace.Racing
{
	internal sealed class AscensionWings : IDisposable
	{
		private readonly GameObject _root;

		private readonly Mesh _mesh;

		private readonly Transform _right;

		private readonly Transform _left;

		public AscensionWings(Transform horse, Vector3 offset, Material material)
		{
			_root = new GameObject("Ascension Wings");
			_root.transform.SetParent(horse, worldPositionStays: false);
			_root.transform.localPosition = offset;
			_mesh = CreateWingMesh();
			_right = CreateWing("Right Wing", 0.24f, material);
			_left = CreateWing("Left Wing", -0.24f, material);
			Flap(0f);
		}

		public void Flap(float elapsed)
		{
			float num = 15f + 32f * Mathf.Cos(elapsed * 16.33628f);
			_right.localRotation = Quaternion.AngleAxis(num, Vector3.forward);
			_left.localRotation = Quaternion.AngleAxis(180f - num, Vector3.forward);
		}

		public void Dispose()
		{
			UnityEngine.Object.Destroy(_root);
			UnityEngine.Object.Destroy(_mesh);
		}

		private Transform CreateWing(string wingName, float offset, Material material)
		{
			GameObject gameObject = new GameObject(wingName, typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
			gameObject.transform.localPosition = Vector3.right * offset;
			gameObject.GetComponent<MeshFilter>().sharedMesh = _mesh;
			gameObject.GetComponent<MeshRenderer>().sharedMaterial = material;
			return gameObject.transform;
		}

		private static Mesh CreateWingMesh()
		{
			Vector3[] array = new Vector3[15]
			{
				new Vector3(0f, 0f, 0.44f),
				new Vector3(0.82f, 0f, 0.68f),
				new Vector3(1.65f, 0f, 0.52f),
				new Vector3(2.48f, 0f, 0.03f),
				new Vector3(1.83f, 0f, -0.25f),
				new Vector3(2.12f, 0f, -0.8f),
				new Vector3(1.44f, 0f, -0.56f),
				new Vector3(1.63f, 0f, -1.16f),
				new Vector3(0.98f, 0f, -0.74f),
				new Vector3(1.06f, 0f, -1.24f),
				new Vector3(0.53f, 0f, -0.79f),
				new Vector3(0.45f, 0f, -1.12f),
				new Vector3(0f, 0f, -0.48f),
				new Vector3(0.4f, 0.15f, 0.15f),
				new Vector3(0.4f, -0.15f, 0.15f)
			};
			int num = array.Length - 2;
			int[] array2 = new int[num * 6];
			for (int i = 0; i < num; i++)
			{
				int num2 = (i + 1) % num;
				int num3 = i * 6;
				array2[num3] = num;
				array2[num3 + 1] = i;
				array2[num3 + 2] = num2;
				array2[num3 + 3] = num + 1;
				array2[num3 + 4] = num2;
				array2[num3 + 5] = i;
			}
			Mesh mesh = new Mesh();
			mesh.name = "Ascension Wing";
			mesh.vertices = array;
			mesh.triangles = array2;
			mesh.RecalculateNormals();
			return mesh;
		}
	}
}
