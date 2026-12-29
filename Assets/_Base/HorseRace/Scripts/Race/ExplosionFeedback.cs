using GGMLib.CoreLibrary;
using UnityEngine;

namespace HorseRace.Racing
{
	public class ExplosionFeedback : AbstractFeedback
	{
		[SerializeField]
		private Material _material;

		private ParticleSystem _particles;

		private Light _flash;

		private float _flashTime;

		public override void CreateFeedback()
		{
			if (_particles == null)
			{
				GameObject gameObject = new GameObject("Explosion Particles");
				gameObject.transform.SetParent(transform, worldPositionStays: false);
				_particles = gameObject.AddComponent<ParticleSystem>();
				_particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
				ParticleSystem.MainModule main = _particles.main;
				main.loop = false;
				main.playOnAwake = false;
				main.duration = 0.5f;
				main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
				main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
				main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
				main.simulationSpace = ParticleSystemSimulationSpace.World;
				main.maxParticles = 100;
				ParticleSystem.EmissionModule emission = _particles.emission;
				emission.rateOverTime = 0f;
				emission.SetBursts(new ParticleSystem.Burst[1]
				{
					new ParticleSystem.Burst(0f, 70)
				});
				ParticleSystem.ShapeModule shape = _particles.shape;
				shape.shapeType = ParticleSystemShapeType.Sphere;
				shape.radius = 0.3f;
				Gradient gradient = new Gradient();
				gradient.SetKeys(new GradientColorKey[3]
				{
					new GradientColorKey(new Color(1f, 0.9f, 0.3f), 0f),
					new GradientColorKey(new Color(1f, 0.2f, 0.01f), 0.5f),
					new GradientColorKey(new Color(0.2f, 0.03f, 0.01f), 1f)
				}, new GradientAlphaKey[2]
				{
					new GradientAlphaKey(1f, 0f),
					new GradientAlphaKey(0f, 1f)
				});
				ParticleSystem.ColorOverLifetimeModule colorOverLifetime = _particles.colorOverLifetime;
				colorOverLifetime.enabled = true;
				colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);
				ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = _particles.sizeOverLifetime;
				sizeOverLifetime.enabled = true;
				sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
				_particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = _material;
				FireTrailFeedback.ConfigureVertexStreams(_particles);
				GameObject gameObject2 = new GameObject("Explosion Flash");
				gameObject2.transform.SetParent(transform, worldPositionStays: false);
				_flash = gameObject2.AddComponent<Light>();
				_flash.type = LightType.Point;
				_flash.color = new Color(1f, 0.4f, 0.05f);
				_flash.range = 8f;
			}
			_particles.Play(withChildren: true);
			_flashTime = 0.15f;
			_flash.intensity = 8f;
		}

		private void Update()
		{
			if (!(_flash == null))
			{
				_flashTime = Mathf.Max(0f, _flashTime - Time.deltaTime);
				_flash.intensity = 8f * (_flashTime / 0.15f);
			}
		}

		public override void StopFeedback()
		{
			if (_particles != null)
			{
				_particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			}
			if (_flash != null)
			{
				_flash.intensity = 0f;
			}
		}
	}
}
