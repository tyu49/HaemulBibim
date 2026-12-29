using System.Collections;
using System.Collections.Generic;
using GGMLib.EventSystem;
using UnityEngine;

namespace HorseRace.Racing.CoreSystem
{
	[DisallowMultipleComponent]
	[RequireComponent(typeof(AudioSource))]
	public sealed class SoundManager : MonoBehaviour
	{
		private const int InitialVoiceCount = 4;

		[SerializeField]
		private GameEventChannelSO _soundChannel;

		private AudioSource _source;

		private GameEventChannelSO _subscribedChannel;

		private readonly List<AudioSource> _voices = new List<AudioSource>();

		private readonly Dictionary<object, AudioSource> _loopVoices = new Dictionary<object, AudioSource>();

		private void Awake()
		{
			_source = GetComponent<AudioSource>();
			_source.playOnAwake = false;
			_source.loop = false;
			_source.spatialBlend = 0f;
		}

		private void OnEnable()
		{
			_subscribedChannel = _soundChannel;
			if (_subscribedChannel != null)
			{
				_subscribedChannel.AddListener<PlaySoundEvent>(PlaySound);
				_subscribedChannel.AddListener<StopLoopSoundEvent>(StopLoopSound);
			}
		}

		private IEnumerator Start()
		{
			while (isActiveAndEnabled && _voices.Count < 4)
			{
				CreateVoice();
				yield return null;
			}
		}

		private void OnDisable()
		{
			if (_subscribedChannel != null)
			{
				_subscribedChannel.RemoveListener<PlaySoundEvent>(PlaySound);
				_subscribedChannel.RemoveListener<StopLoopSoundEvent>(StopLoopSound);
			}
			_subscribedChannel = null;
			foreach (AudioSource voice in _voices)
			{
				ResetVoice(voice);
			}
			_loopVoices.Clear();
		}

		private void PlaySound(PlaySoundEvent request)
		{
			SoundClipSO sound = request.Sound;
			if (sound == null || sound.Clip == null || sound.Volume <= 0f || !_source.isActiveAndEnabled)
			{
				return;
			}
			object loopOwner = request.LoopOwner;
			if ((loopOwner != null || !AudioListener.pause || request.IgnoreListenerPause) && (loopOwner == null || !_loopVoices.ContainsKey(loopOwner)))
			{
				AudioSource availableVoice = GetAvailableVoice();
				availableVoice.ignoreListenerPause = request.IgnoreListenerPause;
				availableVoice.outputAudioMixerGroup = _source.outputAudioMixerGroup;
				availableVoice.volume = _source.volume * sound.Volume;
				availableVoice.mute = _source.mute;
				availableVoice.panStereo = _source.panStereo;
				availableVoice.priority = _source.priority;
				availableVoice.pitch = _source.pitch * sound.GetRandomPitch();
				if (loopOwner == null)
				{
					availableVoice.PlayOneShot(sound.Clip);
					return;
				}
				availableVoice.clip = sound.Clip;
				availableVoice.loop = true;
				_loopVoices.Add(loopOwner, availableVoice);
				availableVoice.Play();
			}
		}

		private void StopLoopSound(StopLoopSoundEvent request)
		{
			if (request.LoopOwner != null && _loopVoices.Remove(request.LoopOwner, out var value))
			{
				ResetVoice(value);
			}
		}

		private static void ResetVoice(AudioSource voice)
		{
			voice.Stop();
			voice.loop = false;
			voice.clip = null;
		}

		private AudioSource GetAvailableVoice()
		{
			if (!AudioListener.pause)
			{
				foreach (AudioSource voice in _voices)
				{
					if (!voice.loop && !voice.isPlaying)
					{
						return voice;
					}
				}
			}
			return CreateVoice();
		}

		private AudioSource CreateVoice()
		{
			AudioSource audioSource = gameObject.AddComponent<AudioSource>();
			audioSource.playOnAwake = false;
			audioSource.spatialBlend = 0f;
			_voices.Add(audioSource);
			return audioSource;
		}
	}
}
