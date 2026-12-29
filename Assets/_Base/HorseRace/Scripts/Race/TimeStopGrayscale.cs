using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HorseRace.Racing
{
	internal sealed class TimeStopGrayscale
	{
		private readonly UniversalAdditionalCameraData _cameraData;

		private readonly bool _previousPostProcessing;

		private readonly LayerMask _previousVolumeMask;

		private readonly Volume _volume;

		private readonly VolumeProfile _profile;

		private readonly ColorAdjustments _color;

		internal TimeStopGrayscale(UniversalAdditionalCameraData cameraData)
		{
			_cameraData = cameraData;
			_previousPostProcessing = cameraData.renderPostProcessing;
			_previousVolumeMask = cameraData.volumeLayerMask;
			int num = _previousVolumeMask.value;
			if (num == 0)
			{
				num = 1;
				cameraData.volumeLayerMask = num;
			}
			cameraData.renderPostProcessing = true;
			int i;
			for (i = 0; (num & (1 << i)) == 0; i++)
			{
			}
			_profile = ScriptableObject.CreateInstance<VolumeProfile>();
			_color = _profile.Add<ColorAdjustments>();
			_color.saturation.Override(-100f);
			GameObject gameObject = new GameObject("Time Stop Grayscale")
			{
				layer = i
			};
			_volume = gameObject.AddComponent<Volume>();
			_volume.isGlobal = true;
			_volume.priority = float.MaxValue;
			_volume.weight = 0f;
			_volume.sharedProfile = _profile;
		}

		internal void SetWeight(float weight)
		{
			_volume.weight = weight;
		}

		internal void Dispose()
		{
			if (_volume != null)
			{
				_volume.enabled = false;
				Object.Destroy(_volume.gameObject);
			}
			Object.Destroy(_color);
			Object.Destroy(_profile);
			if (_cameraData != null)
			{
				_cameraData.renderPostProcessing = _previousPostProcessing;
				if (_previousVolumeMask.value == 0)
				{
					_cameraData.volumeLayerMask = _previousVolumeMask;
				}
			}
		}
	}
}
