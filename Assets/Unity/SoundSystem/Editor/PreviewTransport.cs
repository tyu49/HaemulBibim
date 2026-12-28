using System;
using System.Reflection;
using System.IO;
using UnityEngine.Networking;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace SoundSystem.Editor
{
    // Unity's preview transport runs even while the scene's audio engine is idle.
    internal sealed class PreviewTransport : IDisposable
    {
        readonly Type utility = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        readonly System.Random random = new System.Random();
        AudioClip rendered;
        AudioClip playing;
        UnityWebRequest decode;
        AudioClip original;
        float delay, fadeIn;
        int ToPlayback(int sample) => Mathf.RoundToInt(sample * ((float)playing.samples / original.samples));
        internal bool Loading => decode != null;
        PreviewStream stream;
        double readyAt, pauseTime;
        bool waiting, stopping;
        int position;
        float fadeOut;

        internal bool Active => playing;
        internal bool Paused { get; private set; }
        internal bool Processed { get; private set; }
        internal float Pitch { get; private set; } = 1;
        internal float Volume { get; private set; } = 1;
        internal int Position => position;
        internal string Error { get; private set; }
        internal string Status => Loading ? "Decoding…" : !Active ? "" : Paused ? "Paused" : waiting ? "Delay" : stopping ? "Fading" : "Playing";

        object Call(string method, params object[] args)
        {
            var member = utility?.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
            if (member == null) throw new MissingMethodException("AudioUtil", method);
            return member.Invoke(null, args);
        }

        internal float[] Peaks(AudioClip clip)
        {
            var path = AssetDatabase.GetAssetPath(clip);
            if (string.IsNullOrEmpty(path) || !(AssetImporter.GetAtPath(path) is AudioImporter importer)) return null;
            try { return Call("GetMinMaxData", importer) as float[]; }
            catch (Exception) { return null; }
        }

        float Sample(Vector2? range) => range.HasValue ?
            Mathf.Lerp(range.Value.x, range.Value.y, (float)random.NextDouble()) : 1;

        internal void Play(AudioClip clip, SoundData data, bool processed)
        {
            int start = position;
            bool switching = Active;
            Dispose();
            Error = null;
            if (!clip) return;
            try
            {
                Processed = processed;
                Pitch = Volume = 1;
                fadeOut = 0;
                original = clip;
                position = Mathf.Clamp(start, 0, clip.samples - 1);
                loop = processed && data.loop;
                delay = fadeIn = 0;
                if (processed)
                {
                    var variation = data.Get<Randomization>();
                    var fade = data.Get<Fade>();
                    Volume = Mathf.Clamp01(data.volume * Sample(variation?.volume));
                    Pitch = Mathf.Clamp(data.pitch * Sample(variation?.pitch), .1f, 3);
                    fadeOut = fade?.fadeOut ?? 0;
                    delay = switching || position > 0 ? 0 : data.Get<Delay>()?.seconds ?? 0;
                    fadeIn = fade?.fadeIn ?? 0;
                    if (Volume != 1 || Pitch != 1 || fadeOut > 0 || fade?.fadeIn > 0)
                    {
                        if (clip.loadType != AudioClipLoadType.DecompressOnLoad)
                        {
                            DecodeFile(clip);
                            return;
                        }
                        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                        if (clip.loadState != AudioDataLoadState.Loaded)
                        {
                            Error = "Audio data is not ready. Try again after loading.";
                            return;
                        }
                        Render(clip);
                    }
                }
                Prepare();
            }
            catch (Exception e)
            {
                Error = e.GetBaseException().Message;
                Dispose();
            }
        }

        // Decode a local copy for clips whose import mode prevents AudioClip.GetData.
        void DecodeFile(AudioClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            var type = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".mp3" => AudioType.MPEG,
                ".ogg" => AudioType.OGGVORBIS,
                ".wav" => AudioType.WAV,
                ".aiff" or ".aif" => AudioType.AIFF,
                _ => AudioType.UNKNOWN
            };
            if (!File.Exists(path) || type == AudioType.UNKNOWN)
                throw new InvalidOperationException("Processed preview needs readable PCM or a local WAV, MP3, OGG or AIFF file.");
            decode = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(path)), type);
            decode.SendWebRequest();
        }

        void FinishDecode()
        {
            var request = decode;
            decode = null;
            AudioClip copy = null;
            try
            {
                if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
                copy = DownloadHandlerAudioClip.GetContent(request);
                if (!copy || !original) throw new IOException("Audio file unavailable.");
                Render(copy);
                Prepare();
            }
            catch (Exception e)
            {
                Error = e.GetBaseException().Message;
                Dispose();
            }
            finally
            {
                if (copy) UnityEngine.Object.DestroyImmediate(copy);
                request.Dispose();
            }
        }

        void Render(AudioClip clip)
        {
            int rate = Mathf.Max(1, Mathf.RoundToInt(clip.frequency * Pitch));
            stream = new PreviewStream(clip, rate, Volume, fadeIn);
            rendered = AudioClip.Create("SoundData preview", clip.samples, clip.channels, rate,
                true, stream.Read, stream.SetPosition);
            if (!rendered) throw new InvalidOperationException("Could not create preview audio.");
            rendered.hideFlags = HideFlags.HideAndDontSave;
        }

        void Prepare()
        {
            playing = rendered ? rendered : original;
            waiting = position == 0 && delay > 0;
            readyAt = EditorApplication.timeSinceStartup + delay;
            if (!waiting) Begin();
        }

        bool loop;
        void Begin()
        {
            waiting = false;
            Call("PlayPreviewClip", playing, ToPlayback(position), loop);
        }

        internal void Tick()
        {
            if (Loading)
            {
                if (decode.isDone) FinishDecode();
                return;
            }
            if (!Active || Paused) return;
            if (waiting)
            {
                if (EditorApplication.timeSinceStartup >= readyAt) Begin();
                return;
            }
            if (!(bool)Call("IsPreviewClipPlaying") || (stopping && stream.Finished))
            {
                Stop(true);
                return;
            }
            int sample = (int)Call("GetPreviewClipSamplePosition");
            position = Mathf.Clamp(Mathf.RoundToInt(sample * ((float)original.samples / playing.samples)), 0, original.samples - 1);
        }

        internal void Seek(int sample)
        {
            position = Mathf.Max(0, sample);
            if (!Active || waiting) return;
            Call("SetPreviewClipSamplePosition", playing, Mathf.Min(ToPlayback(position), playing.samples - 1));
        }

        internal void TogglePause()
        {
            if (!Active) return;
            if (!waiting) Call(Paused ? "ResumePreviewClip" : "PausePreviewClip");
            else if (!Paused) pauseTime = EditorApplication.timeSinceStartup;
            else readyAt += EditorApplication.timeSinceStartup - pauseTime;
            Paused = !Paused;
        }

        internal void Stop(bool immediate = false)
        {
            if (!immediate && Active && !waiting && !Paused && !stopping && fadeOut > 0 && stream != null)
            {
                stream.StartRelease(fadeOut);
                stopping = true;
                return;
            }
            Dispose();
            position = 0;
        }

        public void Dispose()
        {
            if (decode != null)
            {
                decode.Abort();
                decode.Dispose();
                decode = null;
            }
            if (playing && !waiting) ClipPreview.Stop();
            if (rendered) UnityEngine.Object.DestroyImmediate(rendered);
            original = playing = rendered = null;
            stream = null;
            Paused = waiting = stopping = false;
        }

        // The audio thread reads a private PCM snapshot. No Unity APIs or allocation in callbacks.
        sealed class PreviewStream
        {
            readonly float[] pcm;
            readonly int channels, rate, attack;
            readonly float gain;
            int cursor, release, released;
            volatile bool finished;
            internal bool Finished => finished;

            internal PreviewStream(AudioClip clip, int rate, float gain, float fade)
            {
                channels = clip.channels;
                this.rate = rate;
                this.gain = gain;
                attack = Mathf.RoundToInt(fade * rate);
                pcm = new float[checked(clip.samples * channels)];
                if (!clip.GetData(pcm, 0)) throw new InvalidOperationException("Cannot read clip samples.");
            }

            internal void SetPosition(int frame) => cursor = frame * channels;
            internal void StartRelease(float seconds) =>
                Volatile.Write(ref release, Mathf.Max(1, Mathf.RoundToInt(seconds * rate)));

            internal void Read(float[] buffer)
            {
                int duration = Volatile.Read(ref release);
                for (int i = 0; i < buffer.Length; i += channels)
                {
                    if (cursor >= pcm.Length) cursor = 0;
                    float level = gain;
                    if (attack > 0) level *= Math.Min(1f, (float)(cursor / channels) / attack);
                    if (duration > 0)
                    {
                        level *= Math.Max(0, 1f - (float)released / duration);
                        if (++released >= duration) finished = true;
                    }
                    for (int ch = 0; ch < channels; ch++) buffer[i + ch] = pcm[cursor++] * level;
                }
            }
        }
    }
}
