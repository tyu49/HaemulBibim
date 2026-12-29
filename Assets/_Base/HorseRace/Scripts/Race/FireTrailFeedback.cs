using System;
using System.Collections.Generic;
using GGMLib.CoreLibrary;
using UnityEngine;

namespace HorseRace.Racing
{
	public class FireTrailFeedback : AbstractFeedback
	{
		private const float FadeInDuration = 0.4f;

		[SerializeField]
		private Material _material;

		[SerializeField]
		private ParticleSystem _particles;

		private (ParticleSystem System, float TimeRate, float DistanceRate, float LightIntensity)[] _emitters;

		private float _fadeInElapsed = 0.4f;

		public override void CreateFeedback()
		{
			if (_particles == null)
			{
				CreateParticles();
				_emitters = null;
			}
			_particles.gameObject.SetActive(value: true);
			_particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			if (_emitters == null)
			{
				PrepareEmitters();
			}
			ConfigureVertexStreams(_particles);
			_fadeInElapsed = 0f;
			SetIntensity(0f);
			_particles.Play(withChildren: true);
		}

		private void PrepareEmitters()
		{
			ParticleSystem[] componentsInChildren = _particles.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			_emitters = new (ParticleSystem, float, float, float)[componentsInChildren.Length];
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				ParticleSystem particleSystem = componentsInChildren[i];
				ParticleSystem.MainModule main = particleSystem.main;
				main.playOnAwake = false;
				main.prewarm = false;
				ParticleSystem.EmissionModule emission = particleSystem.emission;
				_emitters[i] = (System: particleSystem, TimeRate: emission.rateOverTimeMultiplier, DistanceRate: emission.rateOverDistanceMultiplier, LightIntensity: particleSystem.lights.intensityMultiplier);
			}
		}

		private void Update()
		{
			if (!(_fadeInElapsed >= 0.4f))
			{
				_fadeInElapsed = Mathf.Min(_fadeInElapsed + Time.deltaTime, 0.4f);
				SetIntensity(Mathf.SmoothStep(0f, 1f, _fadeInElapsed / 0.4f));
			}
		}

		private void SetIntensity(float scale)
		{
			(ParticleSystem, float, float, float)[] emitters = _emitters;
			for (int i = 0; i < emitters.Length; i++)
			{
				(ParticleSystem, float, float, float) tuple = emitters[i];
				ParticleSystem.EmissionModule emission = tuple.Item1.emission;
				emission.rateOverTimeMultiplier = tuple.Item2 * scale;
				emission.rateOverDistanceMultiplier = tuple.Item3 * scale;
				ParticleSystem.LightsModule lights = tuple.Item1.lights;
				if (lights.enabled)
				{
					lights.intensityMultiplier = tuple.Item4 * scale;
				}
			}
		}

		public static void ConfigureVertexStreams(ParticleSystem particles)
		{
			ParticleSystemRenderer component = particles.GetComponent<ParticleSystemRenderer>();
			if (!(component.sharedMaterial == null) && component.sharedMaterial.HasProperty("_FireSize"))
			{
				component.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
				{
					ParticleSystemVertexStream.Position,
					ParticleSystemVertexStream.Color,
					ParticleSystemVertexStream.UV,
					ParticleSystemVertexStream.UV2,
					ParticleSystemVertexStream.Center
				});
			}
		}

		private void CreateParticles()
		{
			GameObject gameObject = new GameObject("Fire Particles");
			gameObject.transform.SetParent(transform, worldPositionStays: false);
			gameObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
			_particles = gameObject.AddComponent<ParticleSystem>();
			_particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = _particles.main;
			main.loop = true;
			main.playOnAwake = false;
			main.duration = 1f;
			main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
			main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
			main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
			main.startRotation = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
			main.simulationSpace = ParticleSystemSimulationSpace.World;
			main.maxParticles = 160;
			main.gravityModifier = -0.25f;
			ParticleSystem.EmissionModule emission = _particles.emission;
			emission.rateOverTime = 100f;
			ParticleSystem.ShapeModule shape = _particles.shape;
			shape.shapeType = ParticleSystemShapeType.Cone;
			shape.angle = 18f;
			shape.radius = 0.18f;
			Gradient gradient = new Gradient();
			gradient.SetKeys(new GradientColorKey[3]
			{
				new GradientColorKey(new Color(1f, 0.95f, 0.35f), 0f),
				new GradientColorKey(new Color(1f, 0.3f, 0.02f), 0.4f),
				new GradientColorKey(new Color(0.7f, 0.04f, 0.01f), 1f)
			}, new GradientAlphaKey[3]
			{
				new GradientAlphaKey(1f, 0f),
				new GradientAlphaKey(0.7f, 0.5f),
				new GradientAlphaKey(0f, 1f)
			});
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = _particles.colorOverLifetime;
			colorOverLifetime.enabled = true;
			colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = _particles.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
			ParticleSystemRenderer component = _particles.GetComponent<ParticleSystemRenderer>();
			component.renderMode = ParticleSystemRenderMode.Billboard;
			component.sharedMaterial = _material;
		}

		public override void StopFeedback()
		{
			_fadeInElapsed = 0.4f;
			if (_particles != null)
			{
				_particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			}
		}
	}
}
