using UnityEngine;
using UnityEngine.Rendering;

namespace HorseRace.Racing
{
	internal sealed class TimeStopWave
	{
		private const float SphereDelay = 0.1f;

		private const float SphereLifetime = 0.72f;

		private static readonly int _baseColor = Shader.PropertyToID("_BaseColor");

		private static readonly Color[] _colors = new Color[6]
		{
			new Color(0.95f, 0.32f, 0.52f),
			new Color(1f, 0.66f, 0.24f),
			new Color(0.88f, 0.95f, 0.34f),
			new Color(0.26f, 0.94f, 0.71f),
			new Color(0.34f, 0.64f, 1f),
			new Color(0.73f, 0.43f, 1f)
		};

		private readonly MeshRenderer[] _spheres = new MeshRenderer[_colors.Length];

		private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();

		private readonly GameObject _root;

		private readonly float _radius;

		private float _elapsed;

		internal static float Duration => 0.72f + 0.1f * (float)(_colors.Length - 1);

		internal TimeStopWave(Vector3 center, Material material, float radius)
		{
			_radius = radius;
			_root = new GameObject("Time Stop Shockwave");
			_root.transform.position = center + Vector3.up * 1.25f;
			for (int i = 0; i < _spheres.Length; i++)
			{
				GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
				gameObject.name = "Shockwave Sphere";
				Collider component = gameObject.GetComponent<Collider>();
				component.enabled = false;
				Object.Destroy(component);
				gameObject.transform.SetParent(_root.transform, worldPositionStays: false);
				MeshRenderer component2 = gameObject.GetComponent<MeshRenderer>();
				component2.sharedMaterial = material;
				component2.shadowCastingMode = ShadowCastingMode.Off;
				component2.receiveShadows = false;
				_spheres[i] = component2;
			}
			Advance(0f);
		}

		internal void Advance(float step)
		{
			if (_root == null)
			{
				return;
			}
			_elapsed += step;
			if (_elapsed >= Duration)
			{
				Dispose();
				return;
			}
			for (int i = 0; i < _spheres.Length; i++)
			{
				float num = _elapsed - (float)i * 0.1f;
				MeshRenderer meshRenderer = _spheres[i];
				meshRenderer.enabled = num >= 0f && num < 0.72f;
				if (meshRenderer.enabled)
				{
					float num2 = num / 0.72f;
					float num3 = Mathf.Lerp(0.65f, _radius, num2);
					meshRenderer.transform.localScale = Vector3.one * (num3 * 2f);
					Color value = _colors[i];
					value.a = 0.42f * (1f - num2 * num2);
					_properties.SetColor(_baseColor, value);
					meshRenderer.SetPropertyBlock(_properties);
				}
			}
		}

		internal void Dispose()
		{
			if (_root != null)
			{
				Object.Destroy(_root);
			}
		}
	}
}
