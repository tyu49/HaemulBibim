using System.Collections.Generic;
using UnityEngine;

namespace HorseRace.Racing
{
	[DefaultExecutionOrder(20)]
	internal sealed class HorseReplicaChain : MonoBehaviour
	{
		private sealed class Skin
		{
			public readonly SkinnedMeshRenderer Source;

			public readonly Mesh Mesh;

			private readonly Material[] _materials;

			private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();

			public Matrix4x4 WorldFromPose { get; private set; }

			public bool IsVisible
			{
				get
				{
					if (Source != null && Source.enabled)
					{
						return Source.gameObject.activeInHierarchy;
					}
					return false;
				}
			}

			public Skin(SkinnedMeshRenderer source)
			{
				Source = source;
				Mesh = new Mesh
				{
					name = "Horse Replica Pose"
				};
				Mesh.MarkDynamic();
				_materials = source.sharedMaterials;
			}

			public void Bake()
			{
				Source.BakeMesh(Mesh, useScale: false);
				Transform transform = Source.transform;
				WorldFromPose = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
			}

			public void DrawCopies(Vector3 step, int count)
			{
				Bounds bounds = Source.bounds;
				Source.GetPropertyBlock(_properties);
				for (int i = 0; i < Mesh.subMeshCount && i < _materials.Length; i++)
				{
					Material material = _materials[i];
					if (!(material == null))
					{
						RenderParams renderParams = new RenderParams(material);
						renderParams.layer = Source.gameObject.layer;
						renderParams.renderingLayerMask = Source.renderingLayerMask;
						renderParams.shadowCastingMode = Source.shadowCastingMode;
						renderParams.receiveShadows = Source.receiveShadows;
						renderParams.matProps = _properties;
						RenderParams rparams = renderParams;
						for (int j = 1; j <= count; j++)
						{
							Vector3 vector = step * j;
							rparams.worldBounds = new Bounds(bounds.center + vector - Vector3.forward, bounds.size);
							Graphics.RenderMesh(in rparams, Mesh, i, Matrix4x4.Translate(vector) * WorldFromPose);
						}
					}
				}
			}
		}

		private const float ContactOverlap = 0.12f;

		private readonly List<Skin> _skins = new List<Skin>();

		private HorseLapRunner _runner;

		private HorseLengthModule _length;

		private Skin _body;

		private float _spacing;

		private float _leadRear;

		private float _leadFront;

		private bool _hasLeadDepth;

		private int _drawnCopyCount;

		internal int CopyCount { get; set; }

		internal void Initialize(HorseLapRunner runner, HorseLengthModule length)
		{
			_runner = runner;
			_length = length;
			SkinnedMeshRenderer[] componentsInChildren = runner.GetComponentsInChildren<SkinnedMeshRenderer>(includeInactive: true);
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
			{
				if (!(skinnedMeshRenderer.sharedMesh == null))
				{
					Skin skin = new Skin(skinnedMeshRenderer);
					_skins.Add(skin);
					if (skinnedMeshRenderer == length.BodyRenderer)
					{
						_body = skin;
					}
				}
			}
		}

		private void LateUpdate()
		{
			_hasLeadDepth = false;
			_drawnCopyCount = 0;
			if (CopyCount == 0 || _body == null || !_body.IsVisible)
			{
				return;
			}
			Vector3 raceForward = _runner.RaceForward;
			Vector3 position = _runner.MovementRoot.position;
			_body.Bake();
			if (!_length.TryGetBakedBodyDepth(_body.Mesh, _body.WorldFromPose, position, raceForward, out var rear, out var front))
			{
				return;
			}
			if (_spacing <= 0f)
			{
				_spacing = Mathf.Max(0.01f, front - rear - 0.12f);
			}
			float num = (float)CopyCount * _spacing;
			_leadRear = rear + num;
			_leadFront = front + num;
			_hasLeadDepth = true;
			foreach (Skin skin in _skins)
			{
				if (skin.IsVisible)
				{
					if (skin != _body)
					{
						skin.Bake();
					}
					skin.DrawCopies(raceForward * _spacing, CopyCount);
				}
			}
			_drawnCopyCount = CopyCount;
		}

		internal int GetDrawnCopies(out Vector3 step)
		{
			step = _runner.RaceForward * _spacing;
			return _drawnCopyCount;
		}

		internal bool TryGetLeadDepth(Vector3 origin, out float rear, out float front)
		{
			float num = Vector3.Dot(_runner.MovementRoot.position - origin, _runner.RaceForward);
			rear = _leadRear + num;
			front = _leadFront + num;
			return _hasLeadDepth;
		}

		private void OnDestroy()
		{
			foreach (Skin skin in _skins)
			{
				Object.Destroy(skin.Mesh);
			}
		}
	}
}
