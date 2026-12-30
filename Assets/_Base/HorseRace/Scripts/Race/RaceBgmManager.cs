using HorseRace.Racing.CoreSystem;
using UnityEngine;

namespace HorseRace.Racing
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(AudioSource))]
	public sealed class RaceBgmManager : MonoBehaviour
	{
		[SerializeField]
		private SoundClipSO _beforeRace;

		[SerializeField]
		[Tooltip("일반 레이스가 시작될 때 목록에서 한 곡을 추첨합니다.")]
		private SoundClipSO[] _raceTracks;

		[SerializeField]
		private SoundClipSO _obstacleRace;

		[SerializeField]
		private SoundClipSO _finishBgm;

		[SerializeField]
		private SoundClipSO _timeStopBgm;

		private AudioSource _source;

		private AudioSource _timeStopSource;

		private bool? _listenerPauseBeforeTimeStop;

		private float _sourceVolume;

		private float _sourcePitch;

		private void Awake()
		{
			_source = GetComponent<AudioSource>();
			_sourceVolume = _source.volume;
			_sourcePitch = _source.pitch;
			_source.playOnAwake = false;
			_source.loop = true;
			_source.spatialBlend = 0f;
		}

		internal void PlayBeforeRace()
		{
			Play(_beforeRace);
		}

		internal void PlayFinish()
		{
			Play(_finishBgm);
		}

		internal void PlayRace(bool isObstacleRace)
		{
			if (isObstacleRace)
			{
				Play(_obstacleRace);
			}
			else
			{
				Play(PickRaceTrack());
			}
		}

		internal void BeginTimeStop()
		{
			if (!isActiveAndEnabled || _listenerPauseBeforeTimeStop.HasValue)
			{
				return;
			}
			_listenerPauseBeforeTimeStop = AudioListener.pause;
			AudioListener.pause = true;
			if (!(_timeStopBgm == null) && !(_timeStopBgm.Clip == null))
			{
				if (_timeStopSource == null)
				{
					_timeStopSource = gameObject.AddComponent<AudioSource>();
					_timeStopSource.playOnAwake = false;
					_timeStopSource.loop = true;
					_timeStopSource.spatialBlend = 0f;
					_timeStopSource.ignoreListenerPause = true;
					_timeStopSource.outputAudioMixerGroup = _source.outputAudioMixerGroup;
				}
				PlayTrack(_timeStopSource, _timeStopBgm);
			}
		}

		internal void EndTimeStop()
		{
			if (_listenerPauseBeforeTimeStop.HasValue)
			{
				if (_timeStopSource != null)
				{
					_timeStopSource.Stop();
				}
				AudioListener.pause = _listenerPauseBeforeTimeStop.Value;
				_listenerPauseBeforeTimeStop = null;
			}
		}

		private SoundClipSO PickRaceTrack()
		{
			if (_raceTracks == null)
			{
				return null;
			}
			SoundClipSO result = null;
			int num = 0;
			SoundClipSO[] raceTracks = _raceTracks;
			foreach (SoundClipSO soundClipSO in raceTracks)
			{
				if (!(soundClipSO == null) && !(soundClipSO.Clip == null))
				{
					num++;
					if (Random.Range(0, num) == 0)
					{
						result = soundClipSO;
					}
				}
			}
			return result;
		}

		private void Play(SoundClipSO track)
		{
			if (isActiveAndEnabled && !(_source == null))
			{
				if (track != null) HaemulAudio.StopMusic();
				EndTimeStop();
				PlayTrack(_source, track);
			}
		}

		private void PlayTrack(AudioSource source, SoundClipSO track)
		{
			source.Stop();
			source.clip = ((track != null) ? track.Clip : null);
			if (source.clip != null)
			{
				source.volume = _sourceVolume * track.Volume;
				source.pitch = _sourcePitch * track.GetRandomPitch();
				source.Play();
			}
		}

		internal void Stop()
		{
			if (_source != null)
			{
				_source.Stop();
			}
			EndTimeStop();
		}

		private void OnDisable()
		{
			Stop();
		}
	}
}
