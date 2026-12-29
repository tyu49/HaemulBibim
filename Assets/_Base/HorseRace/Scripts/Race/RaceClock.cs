using UnityEngine;

namespace HorseRace.Racing
{
	/// <summary>
	/// 모든 컴퓨터에서 경주가 똑같이 흘러가게 하는 시계와 난수.
	/// 경주 중에는 한 프레임을 항상 1/60초로 세고, 승부에 영향을 주는 난수는 방장이 정한 시드에서만 뽑는다.
	/// 소리나 래그돌처럼 승부와 무관한 난수는 UnityEngine.Random을 그대로 쓴다.
	/// </summary>
	internal static class RaceClock
	{
		private const int FrameRate = 60;

		private const float Step = 1f / FrameRate;

		/// <summary>난수를 뽑는 쪽마다 줄을 따로 쓴다. 한쪽이 몇 번 뽑았는지가 다른 쪽 결과를 바꾸지 않는다. 말은 자기 번호(1~3)를 쓴다.</summary>
		internal const int FlowStream = 0;

		internal const int EffectStream = 4;

		internal const int EncounterStream = 5;

		internal const int SharkStream = 6;

		internal const int CarStream = 7;

		internal const int HurdleStream = 8;

		private static readonly System.Random[] _streams = new System.Random[9];

		private static bool _running;

		private static float _savedCaptureDeltaTime;

		private static float _savedFixedDeltaTime;

		private static int _savedVSync;

		private static int _savedFrameRate;

		/// <summary>경주 시작부터 흐른 게임 시간. 시간 정지 중에는 멈춘다.</summary>
		internal static float Now { get; private set; }

		/// <summary>시간 정지 중에도 흐르는 시간</summary>
		internal static double RealNow { get; private set; }

		internal static float UnscaledDeltaTime => _running ? Step : Time.unscaledDeltaTime;

		// Domain Reload가 꺼져 있어 이전 Play의 값을 직접 지운다.
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics() => _running = false;

		/// <summary>고정 프레임을 켜고 난수를 시드로 맞춘다. End를 부를 때까지 게임 전체가 60프레임으로 돈다.</summary>
		internal static void Begin(int seed)
		{
			if (!_running)
			{
				_savedCaptureDeltaTime = Time.captureDeltaTime;
				_savedFixedDeltaTime = Time.fixedDeltaTime;
				_savedVSync = QualitySettings.vSyncCount;
				_savedFrameRate = Application.targetFrameRate;
				_running = true;
			}
			// 주사율이 60이 아닌 모니터에서도 빨라지거나 느려지지 않게 수직 동기화 대신 프레임 제한을 쓴다.
			QualitySettings.vSyncCount = 0;
			Application.targetFrameRate = FrameRate;
			Time.captureDeltaTime = Step;
			Time.fixedDeltaTime = Step;
			for (int i = 0; i < _streams.Length; i++)
			{
				_streams[i] = new System.Random(unchecked(seed + i * 7919));
			}
			ResetTime();
		}

		/// <summary>출발하는 순간을 0초로 맞춘다. 카운트다운 길이가 한 프레임 달라도 경주에는 영향이 없다.</summary>
		internal static void ResetTime()
		{
			Now = 0f;
			RealNow = 0.0;
		}

		internal static void Tick()
		{
			Now += Time.deltaTime;
			RealNow += UnscaledDeltaTime;
		}

		internal static void End()
		{
			if (!_running)
			{
				return;
			}
			_running = false;
			Time.captureDeltaTime = _savedCaptureDeltaTime;
			Time.fixedDeltaTime = _savedFixedDeltaTime;
			QualitySettings.vSyncCount = _savedVSync;
			Application.targetFrameRate = _savedFrameRate;
		}

		/// <summary>0 이상 1 미만</summary>
		internal static float Value(int stream) => (float)(_streams[stream] ??= new System.Random()).NextDouble();

		internal static float Range(int stream, float min, float max) => min + (max - min) * Value(stream);

		internal static int Range(int stream, int min, int max) => (_streams[stream] ??= new System.Random()).Next(min, max);
	}
}
