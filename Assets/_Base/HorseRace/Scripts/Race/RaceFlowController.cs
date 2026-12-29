using System;
using System.Collections;
using GGMLib.EventSystem;
using HorseRace.Racing.CoreSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace HorseRace.Racing
{
	[DefaultExecutionOrder(-100)]
	[DisallowMultipleComponent]
	public class RaceFlowController : MonoBehaviour
	{
		public enum RaceState
		{
			Waiting,
			Countdown,
			Racing,
			Finished,
			Reloading
		}

		public enum RoundMode
		{
			Normal,
			Minigame
		}

		[Serializable]
		public class HorseEntry
		{
			[Min(1f)]
			public int number = 1;

			public HorseLapRunner runner;
		}

		private const int MaxCarChargeSpawnsPerRound = 2;

		private static bool _forceNextSansRound;

		private bool _startsSansFromShortcut;

		private int _carChargeSpawnCount;

		[SerializeField]
		private HorseEntry[] _horses;

		[SerializeField]
		[Tooltip("이 경주에서 사용할 결승 판정 컴포넌트입니다.")]
		private RaceFinishLine _finishLine;

		[FormerlySerializedAs("_eventDirector")]
		[SerializeField]
		private RaceEventDirector _effectEventDirector;

		[SerializeField]
		private ExternalEncounterDirector _encounterEventDirector;

		[SerializeField]
		private ObstacleJumpMinigame _minigame;

		[SerializeField]
		[Range(0f, 100f)]
		[Tooltip("샌즈전이 무작위로 선택될 확률입니다.")]
		private float _minigameChancePercent = 10f;

		[SerializeField]
		private LeaderCameraController _cameraController;

		[SerializeField]
		private RaceStatusUI _statusUI;

		[SerializeField]
		private RaceBgmManager _bgm;

		[SerializeField]
		private GameEventChannelSO _soundChannel;

		[SerializeField]
		private SoundClipSO _countdownSound;

		[SerializeField]
		private SoundClipSO _goSound;

		[SerializeField]
		private SoundClipSO _victorySound;

		[SerializeField]
		private SoundClipSO _horseRagdollSound;

		[SerializeField]
		private RaceRankingUI _rankingUI;

		[SerializeField]
		private ExplosionEventSO _finishExplosion;

		[SerializeField]
		[Min(0.1f)]
		private float _countdownStepDuration = 1f;

		[SerializeField]
		[Tooltip("GO! 때 지정한 테스트 이벤트를 한 번 실행합니다. 테스트 경주에서는 자동 이벤트 추첨과 미니게임을 건너뜁니다.")]
		private bool _forceEventAtGo;

		[SerializeField]
		private HorseEventSO _goTestEvent;

		/// <summary>Space로 출발·재시작하는 원본 조작. 경마장에서는 끄고 TryStartRace를 부른다.</summary>
		public bool KeyboardControl { get; set; } = true;

		/// <summary>승부가 난 순간 한 번 알린다. 우승자가 없으면 None</summary>
		public event Action<HorseRaceBet> Finished;

		public RaceState State { get; private set; }

		public RoundMode Mode { get; private set; }

		public HorseLapRunner Winner { get; private set; }

		public int WinnerNumber { get; private set; }

		internal LeaderCameraController CameraController => _cameraController;

		internal RaceBgmManager BgmManager => _bgm;

		internal bool CanSpawnCarCharge
		{
			get
			{
				if (State == RaceState.Racing)
				{
					return _carChargeSpawnCount < 2;
				}
				return false;
			}
		}

		internal SharkChaseActor ActiveShark
		{
			get
			{
				if (!(_encounterEventDirector != null))
				{
					return null;
				}
				return _encounterEventDirector.ActiveShark;
			}
		}

		internal bool TryRegisterCarChargeSpawn()
		{
			if (!CanSpawnCarCharge)
			{
				return false;
			}
			_carChargeSpawnCount++;
			return true;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetSansShortcut()
		{
			_forceNextSansRound = false;
		}

		private void Awake()
		{
			State = RaceState.Waiting;
			Mode = RoundMode.Normal;
			Winner = null;
			WinnerNumber = 0;
			SetEventDirectorsEnabled(active: false);
			if (_horses == null)
			{
				return;
			}
			HorseEntry[] horses = _horses;
			foreach (HorseEntry horseEntry in horses)
			{
				if (horseEntry != null && !(horseEntry.runner == null))
				{
					horseEntry.runner.StartOnPlay = false;
					horseEntry.runner.RaceNumber = horseEntry.number;
					horseEntry.runner.ContinueAfterFinish = true;
				}
			}
		}

		private void OnEnable()
		{
			SubscribeHorses();
			if (_finishLine != null)
			{
				_finishLine.BindRace(this);
			}
		}

		private void SubscribeHorses()
		{
			if (_horses == null)
			{
				return;
			}
			HorseEntry[] horses = _horses;
			foreach (HorseEntry horseEntry in horses)
			{
				if (horseEntry != null && !(horseEntry.runner == null))
				{
					horseEntry.runner.LapCompleted -= OnLapCompleted;
					horseEntry.runner.LapCompleted += OnLapCompleted;
					horseEntry.runner.Eliminated -= OnEliminated;
					horseEntry.runner.Eliminated += OnEliminated;
					if (horseEntry.runner.TryGetComponent<HorseRagdollModule>(out var component))
					{
						component.RagdollStarted -= OnRagdollStarted;
						component.RagdollStarted += OnRagdollStarted;
					}
				}
			}
		}

		private void Start()
		{
			SubscribeHorses();
			if (_finishLine != null)
			{
				_finishLine.BindRace(this);
			}
			else
			{
				Debug.LogError("RaceFlowController의 Finish Line에 결승선 컴포넌트를 지정하세요.", this);
			}
			if (_horses != null)
			{
				HorseEntry[] horses = _horses;
				foreach (HorseEntry horseEntry in horses)
				{
					if (horseEntry != null && horseEntry.runner != null && horseEntry.runner.isActiveAndEnabled)
					{
						horseEntry.runner.SetFinishLine(_finishLine);
						horseEntry.runner.PrepareLap();
					}
				}
			}
			_statusUI?.ShowWaiting();
			_bgm?.PlayBeforeRace();
			_rankingUI?.Initialize(_horses);
		}

		private void Update()
		{
			RaceClock.Tick();
			Keyboard current = Keyboard.current;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
			// 다음 경주를 샌즈전으로 만드는 테스트 키. 배포판에서는 베팅에 유리해지므로 뺀다.
			if (current != null && current.f10Key.wasPressedThisFrame)
			{
				_forceNextSansRound = true;
			}
#endif
			if (KeyboardControl && current != null && current.spaceKey.wasPressedThisFrame)
			{
				if (State == RaceState.Waiting)
				{
					TryStartRace();
				}
				else if (State == RaceState.Finished)
				{
					State = RaceState.Reloading;
					SceneManager.LoadSceneAsync(gameObject.scene.path, LoadSceneMode.Single);
				}
			}
			CheckRaceResult();
		}

		/// <summary>대기 중이면 3, 2, 1, GO! 카운트다운을 시작한다.</summary>
		public bool TryStartRace() => TryStartRace(UnityEngine.Random.Range(1, int.MaxValue));

		/// <summary>같은 시드로 부르면 어느 컴퓨터에서나 같은 경주가 된다.</summary>
		public bool TryStartRace(int seed)
		{
			if (State != RaceState.Waiting)
			{
				return false;
			}
			if (_finishLine == null || !_finishLine.IsReady)
			{
				Debug.LogError("활성 RaceFinishLine과 판정용 BoxCollider를 연결해야 출발할 수 있습니다.", this);
				return false;
			}
			State = RaceState.Countdown;
			RaceClock.Begin(seed);
			StartCoroutine(Countdown());
			return true;
		}

		private void LateUpdate()
		{
			CheckRaceResult();
			if (State == RaceState.Racing)
			{
				_rankingUI?.UpdateRanks();
			}
		}

		internal void CheckFinishContacts(RaceFinishLine finishLine)
		{
			if (finishLine != _finishLine || State != RaceState.Racing || _horses == null)
			{
				return;
			}
			HorseLapRunner horseLapRunner = null;
			float num = float.PositiveInfinity;
			HorseEntry[] horses = _horses;
			for (int i = 0; i < horses.Length; i++)
			{
				HorseLapRunner horseLapRunner2 = horses[i]?.runner;
				if (IsRacingHorse(horseLapRunner2) && horseLapRunner2.TryGetFinishContact(finishLine, out var fraction) && fraction < num)
				{
					horseLapRunner = horseLapRunner2;
					num = fraction;
				}
			}
			if (horseLapRunner != null)
			{
				horseLapRunner.CompleteRace(finishLine);
			}
		}

		private void CheckRaceResult(HorseLapRunner lastEliminated = null)
		{
			if (State != RaceState.Racing)
			{
				return;
			}
			if (_horses != null)
			{
				HorseEntry[] horses = _horses;
				foreach (HorseEntry horseEntry in horses)
				{
					if (horseEntry != null && horseEntry.runner != null && horseEntry.runner.HasFinished && !horseEntry.runner.IsEliminated)
					{
						FinishRace(horseEntry.runner);
						return;
					}
				}
			}
			if (!HasRunningHorse())
			{
				FinishRace(null, lastEliminated);
			}
		}

		private IEnumerator Countdown()
		{
			float stepDuration = Mathf.Max(0.1f, _countdownStepDuration);
			_startsSansFromShortcut = _forceNextSansRound && CanStartSansRound();
			if (_startsSansFromShortcut)
			{
				_forceNextSansRound = false;
			}
			HorseEventSO goTestEvent = (_forceEventAtGo ? _goTestEvent : null);
			if (!_startsSansFromShortcut && _forceEventAtGo && goTestEvent == null)
			{
				Debug.LogWarning("GO 테스트에 사용할 HorseEventSO를 지정하세요.", this);
			}
			RoundMode roundMode = (_startsSansFromShortcut ? RoundMode.Minigame : SelectRoundMode(goTestEvent != null));
			if (_goSound != null)
			{
				_goSound.PreloadAudio();
			}
			WaitForSeconds wait = new WaitForSeconds(stepDuration);
			for (int count = 3; count > 0; count--)
			{
				_statusUI?.ShowCountdown(count, stepDuration);
				PlaySound(_countdownSound);
				if (roundMode == RoundMode.Minigame && _minigame != null && _minigame.isActiveAndEnabled)
				{
					switch (count)
					{
					case 3:
						_minigame.PrepareSans();
						break;
					case 2:
						_minigame.PrepareFirstObstacle();
						break;
					}
				}
				yield return wait;
			}
			if (_finishLine == null || !_finishLine.IsReady)
			{
				RestoreSansShortcut();
				if (roundMode == RoundMode.Minigame && _minigame != null)
				{
					_minigame.EndRound();
				}
				State = RaceState.Waiting;
				_statusUI?.ShowWaiting();
				Debug.LogError("카운트다운 중 결승선이 비활성화되어 출발을 취소했습니다.", this);
				yield break;
			}
			Mode = ((roundMode != RoundMode.Minigame || CanStartSansRound()) ? roundMode : RoundMode.Normal);
			_carChargeSpawnCount = 0;
			RaceClock.ResetTime();
			State = RaceState.Racing;
			if (_horses != null)
			{
				HorseEntry[] horses = _horses;
				foreach (HorseEntry horseEntry in horses)
				{
					if (horseEntry != null && horseEntry.runner != null && horseEntry.runner.isActiveAndEnabled)
					{
						horseEntry.runner.StartPreparedLap();
					}
				}
			}
			if (!HasRunningHorse())
			{
				RestoreSansShortcut();
				FinishRace(null);
				yield break;
			}
			bool flag = Mode == RoundMode.Normal && goTestEvent != null;
			if (Mode == RoundMode.Normal)
			{
				RestoreSansShortcut();
				if (_effectEventDirector != null)
				{
					_effectEventDirector.AutomaticDrawsEnabled = !flag;
				}
				if (_encounterEventDirector != null)
				{
					_encounterEventDirector.AutomaticDrawsEnabled = !flag;
				}
				_encounterEventDirector?.BeginRound();
				SetEventDirectorsEnabled(active: true);
			}
			else
			{
				_startsSansFromShortcut = false;
				SetEventDirectorsEnabled(active: false);
				_minigame.BeginRound(_horses, _finishLine.Center);
			}
			_bgm?.PlayRace(Mode == RoundMode.Minigame);
			_statusUI?.ShowGo(stepDuration);
			PlaySound(_goSound);
			if (flag)
			{
				HorseEventDirectorBase horseEventDirectorBase = ((goTestEvent.Category == HorseEventCategory.ExternalEncounter) ? ((HorseEventDirectorBase)_encounterEventDirector) : ((HorseEventDirectorBase)_effectEventDirector));
				if (horseEventDirectorBase == null || !horseEventDirectorBase.TryGrantForcedEvent(goTestEvent))
				{
					Debug.LogWarning("GO 테스트 이벤트 '" + goTestEvent.name + "'의 매니저 또는 적용 조건을 확인하세요.", this);
				}
			}
		}

		internal void PlaySound(SoundClipSO sound, bool ignoreListenerPause = false)
		{
			if (_soundChannel != null && sound != null)
			{
				_soundChannel.RaiseEvent(new PlaySoundEvent(sound, null, ignoreListenerPause));
			}
		}

		private RoundMode SelectRoundMode(bool forceEvent)
		{
			if (forceEvent || !CanStartSansRound())
			{
				return RoundMode.Normal;
			}
			float num = _minigameChancePercent * 0.01f;
			if (num <= 0f || (num < 1f && RaceClock.Value(RaceClock.FlowStream) >= num))
			{
				return RoundMode.Normal;
			}
			return RoundMode.Minigame;
		}

		private bool CanStartSansRound()
		{
			if (_minigame != null)
			{
				return _minigame.isActiveAndEnabled;
			}
			return false;
		}

		private void RestoreSansShortcut()
		{
			if (_startsSansFromShortcut)
			{
				_forceNextSansRound = true;
				_startsSansFromShortcut = false;
			}
		}

		private void OnLapCompleted(HorseLapRunner horse)
		{
			if (State == RaceState.Racing)
			{
				FinishRace(horse);
			}
		}

		private void OnEliminated(HorseLapRunner horse)
		{
			CheckRaceResult(horse);
		}

		private void OnRagdollStarted(HorseLapRunner horse, Transform body)
		{
			PlaySound(_horseRagdollSound);
			if (State == RaceState.Racing)
			{
				_cameraController?.FocusRagdoll(horse, body);
			}
		}

		internal HorseLapRunner GetRacingLeader(Predicate<HorseLapRunner> exclude = null)
		{
			if (State != RaceState.Racing || _horses == null)
			{
				return null;
			}
			HorseLapRunner horseLapRunner = null;
			float num = float.NegativeInfinity;
			HorseEntry[] horses = _horses;
			for (int i = 0; i < horses.Length; i++)
			{
				HorseLapRunner horseLapRunner2 = horses[i]?.runner;
				if (IsRacingHorse(horseLapRunner2) && (exclude == null || !exclude(horseLapRunner2)))
				{
					float racePosition = horseLapRunner2.RacePosition;
					if (horseLapRunner == null || racePosition > num)
					{
						horseLapRunner = horseLapRunner2;
						num = racePosition;
					}
				}
			}
			return horseLapRunner;
		}

		private static bool IsRacingHorse(HorseLapRunner runner)
		{
			if (runner != null && runner.isActiveAndEnabled && runner.IsRunning && !runner.IsEliminated)
			{
				return !runner.HasFinished;
			}
			return false;
		}

		private bool HasRunningHorse()
		{
			if (_horses != null)
			{
				HorseEntry[] horses = _horses;
				for (int i = 0; i < horses.Length; i++)
				{
					if (IsRacingHorse(horses[i]?.runner))
					{
						return true;
					}
				}
			}
			return false;
		}

		internal void FinishWithEncounterWinner(Transform winner, string message, HorseRaceBet bet)
		{
			FinishRace(null, null, winner, message, bet);
		}

		private void FinishRace(HorseLapRunner winner, HorseLapRunner lastEliminated = null, Transform encounterWinner = null, string encounterWinnerMessage = null, HorseRaceBet encounterBet = HorseRaceBet.None)
		{
			if (State != RaceState.Racing)
			{
				return;
			}
			State = RaceState.Finished;
			Winner = winner;
			bool flag = winner == null && encounterWinner == null && Mode == RoundMode.Minigame && _minigame != null && _minigame.Sans != null;
			if (flag)
			{
				encounterWinner = _minigame.Sans;
				encounterWinnerMessage = "샌즈 승리!";
				encounterBet = HorseRaceBet.Sans;
			}
			HorseEventSO horseEventSO = ((lastEliminated != null) ? lastEliminated.EliminationCause : null);
			SharkChaseActor sharkChaseActor = ((!(winner == null) || !(encounterWinner == null) || !WereAllHorsesEliminated()) ? null : _encounterEventDirector?.PreserveSharkWinner());
			if (winner != null || encounterWinner != null || sharkChaseActor != null)
			{
				if (winner != null)
				{
					_bgm?.PlayFinish();
				}
				else
				{
					_bgm?.Stop();
				}
				PlaySound(_victorySound);
			}
			Transform transform = ((!(winner == null) || !(encounterWinner == null) || !(sharkChaseActor == null)) ? null : lastEliminated?.PreserveEliminationSource());
			_rankingUI?.UpdateRanks(winner);
			_cameraController?.StopRagdollFocus();
			SetEventDirectorsEnabled(active: false);
			if (Mode == RoundMode.Minigame && _minigame != null)
			{
				_minigame.EndRound(flag || winner != null);
				if (winner != null)
				{
					_minigame.CollapseSans();
				}
			}
			if (_horses != null)
			{
				HorseEntry[] horses = _horses;
				foreach (HorseEntry horseEntry in horses)
				{
					if (horseEntry == null || horseEntry.runner == null)
					{
						continue;
					}
					if (horseEntry.runner == winner)
					{
						WinnerNumber = horseEntry.number;
					}
					else if (!horseEntry.runner.HasFinished && !horseEntry.runner.IsEliminated && horseEntry.runner.isActiveAndEnabled)
					{
						if (winner != null && Mode == RoundMode.Normal)
						{
							ExplodeUnfinishedHorse(horseEntry.runner);
						}
						else
						{
							horseEntry.runner.StopLap();
						}
					}
				}
			}
			if (winner != null)
			{
				_statusUI?.ShowWinner(WinnerNumber);
				_cameraController?.FocusWinner(winner);
				Finished?.Invoke((HorseRaceBet)WinnerNumber);
				return;
			}
			if (sharkChaseActor != null)
			{
				_statusUI?.ShowSharkWinner(sharkChaseActor.WinnerMessage);
				_cameraController?.FocusEncounterWinner(sharkChaseActor.transform, frameModel: true);
				Finished?.Invoke(HorseRaceBet.Bukang);
				return;
			}
			if (encounterWinner != null)
			{
				_statusUI?.ShowEncounterWinner(encounterWinnerMessage);
				_cameraController?.FocusEncounterWinner(encounterWinner, frameModel: true);
				Finished?.Invoke(encounterBet);
				return;
			}
			_statusUI?.ShowNoWinner((horseEventSO is SharkChaseEventSO) ? null : horseEventSO?.NoWinnerMessage);
			if (transform != null)
			{
				_cameraController?.FocusEncounterWinner(transform, frameModel: true);
			}
			// 마지막 말을 쓰러뜨린 쪽이 버스나 비행기면 그쪽의 승리다.
			Finished?.Invoke(horseEventSO switch
			{
				CarChargeEventSO => HorseRaceBet.Bus,
				WingAscensionEventSO => HorseRaceBet.Plane,
				_ => HorseRaceBet.None
			});
		}

		private bool WereAllHorsesEliminated()
		{
			if (_horses == null)
			{
				return false;
			}
			bool result = false;
			HorseEntry[] horses = _horses;
			for (int i = 0; i < horses.Length; i++)
			{
				HorseLapRunner horseLapRunner = horses[i]?.runner;
				if (!(horseLapRunner == null))
				{
					if (!horseLapRunner.IsEliminated)
					{
						return false;
					}
					result = true;
				}
			}
			return result;
		}

		private void ExplodeUnfinishedHorse(HorseLapRunner horse)
		{
			if (!(_finishExplosion != null) || !_finishExplosion.TryExplode(horse, allowStopped: true))
			{
				Debug.LogError(horse.name + "의 경기 종료 폭발에 실패했습니다. Finish Explosion 연결과 래그돌 뼈 설정을 확인하세요.", this);
				HorseRagdollModule component = horse.GetComponent<HorseRagdollModule>();
				if (!(component != null) || !component.Launch(new Vector3(UnityEngine.Random.Range(-8f, 8f), 10f, 12f), 0.5f, 3f, 4f, 20f, 30f, 35f, 1.5f, _finishExplosion, allowStopped: true))
				{
					horse.Eliminate(_finishExplosion, allowStopped: true);
				}
			}
		}

		private void SetEventDirectorsEnabled(bool active)
		{
			if (_effectEventDirector != null)
			{
				_effectEventDirector.enabled = active;
			}
			if (_encounterEventDirector != null)
			{
				_encounterEventDirector.enabled = active;
			}
		}

		/// <summary>승부가 난 뒤 고정 프레임을 풀고 원래 프레임으로 돌아간다.</summary>
		public void ReleaseClock() => RaceClock.End();

		private void OnDisable()
		{
			RaceClock.End();
			RestoreSansShortcut();
			_bgm?.Stop();
			if (_finishLine != null)
			{
				_finishLine.UnbindRace(this);
			}
			StopAllCoroutines();
			if (State == RaceState.Countdown || State == RaceState.Racing)
			{
				_statusUI?.Hide();
			}
			_cameraController?.StopRagdollFocus();
			SetEventDirectorsEnabled(active: false);
			if (_minigame != null)
			{
				_minigame.EndRound();
			}
			if (_horses == null)
			{
				return;
			}
			HorseEntry[] horses = _horses;
			foreach (HorseEntry horseEntry in horses)
			{
				if (horseEntry != null && !(horseEntry.runner == null))
				{
					horseEntry.runner.LapCompleted -= OnLapCompleted;
					horseEntry.runner.Eliminated -= OnEliminated;
					if (horseEntry.runner.TryGetComponent<HorseRagdollModule>(out var component))
					{
						component.RagdollStarted -= OnRagdollStarted;
					}
				}
			}
		}
	}
}
