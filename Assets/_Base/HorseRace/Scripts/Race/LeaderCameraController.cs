using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorseRace.Racing
{
	[DefaultExecutionOrder(50)]
	public class LeaderCameraController : MonoBehaviour
	{
		[Serializable]
		public class HorseCamera
		{
			public HorseLapRunner horse;

			public CinemachineCamera camera;
		}

		private const float RagdollBlendDuration = 0.5f;

		[SerializeField]
		private HorseCamera[] _horseCameras;

		[SerializeField]
		private CinemachineBrain _brain;

		[SerializeField]
		[Min(0.5f)]
		[Tooltip("래그돌 카메라로 전환하는 시간을 포함한 전체 표시 시간입니다.")]
		private float _ragdollShotDuration = 1f;

		[SerializeField]
		private int _leaderPriority = 20;

		[SerializeField]
		private int _standbyPriority;

		[SerializeField]
		[Min(0f)]
		private float _progressEpsilon = 0.0001f;

		[SerializeField]
		[Min(0f)]
		[Tooltip("좌우 방향키를 누르고 있을 때의 카메라 회전 속도(도/초)입니다.")]
		private float _manualOrbitSpeed = 90f;

		[SerializeField]
		[Min(0f)]
		[Tooltip("위아래 방향키를 누르고 있을 때의 시야각 변화 속도(도/초)입니다.")]
		private float _manualZoomSpeed = 40f;

		[SerializeField]
		[Range(1f, 179f)]
		private float _minimumFieldOfView = 35f;

		[SerializeField]
		[Range(1f, 179f)]
		private float _maximumFieldOfView = 105f;

		[SerializeField]
		[Min(1f)]
		private float _winnerOrbitRadius = 7f;

		[SerializeField]
		[Min(0f)]
		private float _winnerOrbitHeight = 3.5f;

		[SerializeField]
		private float _winnerOrbitSpeed = 25f;

		private int _currentIndex = -1;

		private int _winnerIndex = -1;

		private int _effectFocusIndex = -1;

		private float _effectFocusDistanceScale = 1f;

		private float _effectFocusBaseFieldOfView;

		private float _effectFocusZoomOut;

		private bool _previousIgnoreTimeScale;

		private float _orbitAngle;

		private CinemachineCamera _encounterWinnerCamera;

		private Transform _encounterWinnerTarget;

		private Transform _encounterFramingTarget;

		private CameraTarget _originalWinnerCameraTarget;

		private float _encounterOrbitRadius;

		private CinemachineCamera _ragdollCamera;

		private Transform _ragdollBody;

		private Transform _ragdollTrackingTarget;

		private Transform _originalFollow;

		private Vector3 _ragdollStartPosition;

		private float _ragdollTransitionStart;

		private float _ragdollShotEndTime;

		private float _ragdollRestoreTime;

		private bool _blendRagdollTarget;

		private (CinemachineCamera camera, CinemachineFollow follow, Vector3 initialOffset, float initialFieldOfView)[] _cameraSettings;

		/// <summary>방향키로 카메라를 돌리고 당기는 조작</summary>
		public bool ManualControl { get; set; } = true;

		public HorseLapRunner CurrentLeader { get; private set; }

		/// <summary>
		/// 방향키로 돌리기 전의 선두 카메라 시점. 차와 비행기가 나타날 자리를 정하는 데 쓴다.
		/// 실제 카메라는 화면 비율과 조작에 따라 컴퓨터마다 달라서 승부에 쓰면 안 된다.
		/// </summary>
		internal Pose GetRaceView()
		{
			int index = Mathf.Max(0, _currentIndex);
			Transform horse = _horseCameras[index].horse.MovementRoot;
			Vector3 position = horse.position + horse.rotation * _cameraSettings[index].initialOffset;
			return new Pose(position, Quaternion.LookRotation(horse.position + Vector3.up * 1.2f - position));
		}

		internal float RaceViewFieldOfView => _cameraSettings[Mathf.Max(0, _currentIndex)].initialFieldOfView;

		private void OnEnable()
		{
			_currentIndex = -1;
			_winnerIndex = -1;
			_orbitAngle = 0f;
			CurrentLeader = null;
			if (_brain == null)
			{
				Camera.main?.TryGetComponent<CinemachineBrain>(out _brain);
			}
			CinemachineCore.BlendCreatedEvent.AddListener(OnBlendCreated);
			int num = _horseCameras?.Length ?? 0;
			_cameraSettings = new (CinemachineCamera, CinemachineFollow, Vector3, float)[num];
			for (int i = 0; i < num; i++)
			{
				CinemachineCamera cinemachineCamera = _horseCameras[i]?.camera;
				if (!(cinemachineCamera == null))
				{
					cinemachineCamera.TryGetComponent<CinemachineFollow>(out var component);
					Vector3 item = ((component != null) ? component.FollowOffset : Vector3.zero);
					_cameraSettings[i] = (camera: cinemachineCamera, follow: component, initialOffset: item, initialFieldOfView: cinemachineCamera.Lens.FieldOfView);
				}
			}
		}

		private void OnDisable()
		{
			CinemachineCore.BlendCreatedEvent.RemoveListener(OnBlendCreated);
			ClearEffectFocus();
			StopRagdollFocus();
			RestoreRagdollCamera();
			RestoreEncounterWinnerCamera();
			if (_cameraSettings == null)
			{
				return;
			}
			(CinemachineCamera, CinemachineFollow, Vector3, float)[] cameraSettings = _cameraSettings;
			for (int i = 0; i < cameraSettings.Length; i++)
			{
				var (cinemachineCamera, cinemachineFollow, followOffset, fieldOfView) = cameraSettings[i];
				if (cinemachineCamera != null)
				{
					cinemachineCamera.Lens.FieldOfView = fieldOfView;
				}
				if (cinemachineFollow != null)
				{
					cinemachineFollow.FollowOffset = followOffset;
				}
			}
		}

		internal void FocusEffectCaster(HorseLapRunner caster)
		{
			if (!isActiveAndEnabled || _horseCameras == null)
			{
				return;
			}
			for (int i = 0; i < _horseCameras.Length; i++)
			{
				if (IsAvailable(i) && !(_horseCameras[i].horse != caster))
				{
					ClearEffectFocus();
					StopRagdollFocus();
					RestoreRagdollCamera();
					_effectFocusIndex = i;
					_effectFocusBaseFieldOfView = _horseCameras[i].camera.Lens.FieldOfView;
					if (_brain != null)
					{
						_previousIgnoreTimeScale = _brain.IgnoreTimeScale;
						_brain.IgnoreTimeScale = true;
					}
					break;
				}
			}
		}

		internal void StopEffectFocus(HorseLapRunner caster)
		{
			if (_effectFocusIndex >= 0 && _horseCameras[_effectFocusIndex]?.horse == caster)
			{
				ClearEffectFocus();
			}
		}

		internal void SetEffectFocusFraming(HorseLapRunner caster, float distanceScale, float zoomOutDegrees)
		{
			if (_effectFocusIndex >= 0 && _horseCameras[_effectFocusIndex]?.horse == caster)
			{
				_effectFocusDistanceScale = distanceScale;
				_effectFocusZoomOut = zoomOutDegrees;
			}
		}

		private void ClearEffectFocus()
		{
			if (_effectFocusIndex >= 0)
			{
				CinemachineCamera cinemachineCamera = _horseCameras[_effectFocusIndex]?.camera;
				if (cinemachineCamera != null)
				{
					cinemachineCamera.Lens.FieldOfView = _effectFocusBaseFieldOfView;
				}
				if (_brain != null)
				{
					_brain.IgnoreTimeScale = _previousIgnoreTimeScale;
				}
			}
			_effectFocusIndex = -1;
			_effectFocusDistanceScale = 1f;
			_effectFocusZoomOut = 0f;
		}

		internal void FocusRagdoll(HorseLapRunner horse, Transform body)
		{
			if (!isActiveAndEnabled || horse == null || body == null || _horseCameras == null || _ragdollCamera != null)
			{
				return;
			}
			HorseCamera[] horseCameras = _horseCameras;
			foreach (HorseCamera horseCamera in horseCameras)
			{
				if (horseCamera != null && !(horseCamera.horse != horse) && !(horseCamera.camera == null) && horseCamera.camera.gameObject.activeInHierarchy)
				{
					_ragdollCamera = horseCamera.camera;
					_ragdollBody = body;
					_originalFollow = horseCamera.camera.Follow;
					Transform transform = ((_originalFollow != null) ? _originalFollow : horse.MovementRoot);
					_blendRagdollTarget = _brain != null && _brain.IsLiveChild(horseCamera.camera);
					_ragdollStartPosition = transform.position;
					_ragdollTransitionStart = Time.time;
					_ragdollShotEndTime = Time.time + _ragdollShotDuration;
					if (_ragdollTrackingTarget == null)
					{
						_ragdollTrackingTarget = new GameObject("Ragdoll Camera Target").transform;
						_ragdollTrackingTarget.SetParent(base.transform, worldPositionStays: false);
					}
					Vector3 position = (_blendRagdollTarget ? _ragdollStartPosition : body.position);
					_ragdollTrackingTarget.SetPositionAndRotation(position, transform.rotation);
					horseCamera.camera.Follow = _ragdollTrackingTarget;
					horseCamera.camera.Priority.Value = Mathf.Max(_leaderPriority, _standbyPriority) + 1;
					horseCamera.camera.enabled = true;
					break;
				}
			}
		}

		internal void StopRagdollFocus()
		{
			if (!(_ragdollCamera == null) && !(_ragdollShotEndTime <= 0f))
			{
				_ragdollShotEndTime = 0f;
				_ragdollRestoreTime = Time.time + 0.5f;
				_ragdollCamera.enabled = false;
			}
		}

		private void RestoreRagdollCamera()
		{
			if (!(_ragdollCamera == null))
			{
				_ragdollCamera.Follow = _originalFollow;
				_ragdollCamera.Priority.Value = _standbyPriority;
				_ragdollCamera = null;
				_ragdollBody = null;
				_originalFollow = null;
			}
		}

		private void OnBlendCreated(CinemachineCore.BlendEventParams args)
		{
			if (_brain != null && args.Origin == _brain && _ragdollCamera != null && args.Blend.Uses(_ragdollCamera))
			{
				args.Blend.Duration = 0.5f;
			}
		}

		private void UpdateRagdollFocus()
		{
			if (!(_ragdollCamera == null))
			{
				if (_ragdollBody == null || Time.time >= _ragdollShotEndTime)
				{
					StopRagdollFocus();
				}
				if (_ragdollShotEndTime <= 0f && Time.time >= _ragdollRestoreTime && (_brain == null || !_brain.IsLiveChild(_ragdollCamera)))
				{
					RestoreRagdollCamera();
				}
				else if (!(_ragdollBody == null))
				{
					float t = (_blendRagdollTarget ? Mathf.InverseLerp(_ragdollTransitionStart, _ragdollTransitionStart + 0.5f, Time.time) : 1f);
					_ragdollTrackingTarget.position = Vector3.Lerp(_ragdollStartPosition, _ragdollBody.position, Mathf.SmoothStep(0f, 1f, t));
				}
			}
		}

		private void OnDestroy()
		{
			if (_ragdollTrackingTarget != null)
			{
				UnityEngine.Object.Destroy(_ragdollTrackingTarget.gameObject);
			}
		}

		public void FocusWinner(HorseLapRunner winner)
		{
			if (_horseCameras == null || winner == null)
			{
				return;
			}
			for (int i = 0; i < _horseCameras.Length; i++)
			{
				if (IsAvailable(i) && !(_horseCameras[i].horse != winner))
				{
					RestoreEncounterWinnerCamera();
					_winnerIndex = i;
					break;
				}
			}
		}

		internal void FocusEncounterWinner(Transform winner, bool frameModel = false)
		{
			if (isActiveAndEnabled && !(winner == null) && _horseCameras != null)
			{
				int num = _currentIndex;
				if (num < 0 || num >= _horseCameras.Length || !HasActiveCamera(_horseCameras[num]))
				{
					num = Array.FindIndex(_horseCameras, HasActiveCamera);
				}
				if (num >= 0)
				{
					StopRagdollFocus();
					RestoreRagdollCamera();
					RestoreEncounterWinnerCamera();
					_winnerIndex = num;
					_encounterWinnerTarget = winner;
					_encounterWinnerCamera = _horseCameras[num].camera;
					_originalWinnerCameraTarget = _encounterWinnerCamera.Target;
					_encounterOrbitRadius = _winnerOrbitRadius;
					Transform trackingTarget = (frameModel ? FrameEncounterModel(winner, _encounterWinnerCamera.Lens.FieldOfView) : winner);
					_encounterWinnerCamera.Target = new CameraTarget
					{
						TrackingTarget = trackingTarget
					};
					_encounterWinnerCamera.enabled = true;
				}
			}
		}

		private Transform FrameEncounterModel(Transform winner, float verticalFov)
		{
			Bounds bounds = default;
			bool flag = false;
			Renderer[] componentsInChildren = winner.GetComponentsInChildren<Renderer>();
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer.enabled && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer))
				{
					if (flag)
					{
						bounds.Encapsulate(renderer.bounds);
					}
					else
					{
						bounds = renderer.bounds;
					}
					flag = true;
				}
			}
			if (!flag)
			{
				return winner;
			}
			float num = Mathf.Min(verticalFov, 60f) * 0.5f * (MathF.PI / 180f);
			float num2 = (float)Screen.width / (float)Mathf.Max(1, Screen.height);
			float b = Mathf.Atan(Mathf.Tan(num) * num2);
			float f = Mathf.Max(0.01f, Mathf.Min(num, b));
			_encounterOrbitRadius = Mathf.Max(_winnerOrbitRadius, bounds.extents.magnitude * 1.1f / Mathf.Sin(f));
			_encounterFramingTarget = new GameObject("Encounter Winner Camera Target").transform;
			_encounterFramingTarget.SetParent(winner, worldPositionStays: false);
			_encounterFramingTarget.position = bounds.center;
			return _encounterFramingTarget;
		}

		private void RestoreEncounterWinnerCamera()
		{
			if (_encounterFramingTarget != null)
			{
				UnityEngine.Object.Destroy(_encounterFramingTarget.gameObject);
			}
			_encounterFramingTarget = null;
			if (!(_encounterWinnerCamera == null))
			{
				_encounterWinnerCamera.Target = _originalWinnerCameraTarget;
				_encounterWinnerCamera = null;
				_encounterWinnerTarget = null;
				_winnerIndex = -1;
			}
		}

		private void LateUpdate()
		{
			if (_horseCameras == null || _horseCameras.Length == 0)
			{
				return;
			}
			int num = (IsRacing(_currentIndex) ? _currentIndex : (-1));
			float num2 = ((num >= 0) ? _horseCameras[num].horse.RacePosition : float.NegativeInfinity);
			for (int i = 0; i < _horseCameras.Length; i++)
			{
				if (IsRacing(i))
				{
					float racePosition = _horseCameras[i].horse.RacePosition;
					if (racePosition > num2 + _progressEpsilon)
					{
						num = i;
						num2 = racePosition;
					}
				}
			}
			if (num < 0)
			{
				num = (IsAvailable(_currentIndex) ? _currentIndex : (-1));
				int num3 = 0;
				while (num < 0 && num3 < _horseCameras.Length)
				{
					if (IsAvailable(num3))
					{
						num = num3;
					}
					num3++;
				}
			}
			if (_encounterWinnerTarget == null)
			{
				RestoreEncounterWinnerCamera();
			}
			bool flag = _encounterWinnerTarget != null && _encounterWinnerCamera != null;
			bool flag2 = flag || IsAvailable(_winnerIndex);
			if (flag2)
			{
				num = _winnerIndex;
			}
			bool flag3 = !flag2 && IsRacing(_effectFocusIndex);
			int num4 = (flag3 ? _effectFocusIndex : num);
			UpdateRagdollFocus();
			UpdateCameraControls(num4, flag2, flag3);
			for (int j = 0; j < _horseCameras.Length; j++)
			{
				HorseCamera horseCamera = _horseCameras[j];
				if (horseCamera == null || horseCamera.camera == null)
				{
					continue;
				}
				int num5;
				if (!flag3 && horseCamera.camera == _ragdollCamera)
				{
					num5 = ((_ragdollShotEndTime > 0f) ? 1 : 0);
					if (num5 != 0)
					{
						goto IL_01ca;
					}
				}
				else
				{
					num5 = 0;
				}
				if (IsAvailable(j))
				{
					goto IL_01ca;
				}
				int num6 = ((flag && j == _winnerIndex) ? 1 : 0);
				goto IL_01cb;
				IL_01cb:
				bool flag4 = (byte)num6 != 0;
				if (horseCamera.camera.enabled != flag4)
				{
					horseCamera.camera.enabled = flag4;
				}
				int num7;
				if (num5 != 0)
				{
					num7 = Mathf.Max(_leaderPriority, _standbyPriority) + 1;
				}
				else
				{
					num7 = ((j == num4) ? _leaderPriority : _standbyPriority);
				}
				if (horseCamera.camera.Priority.Value != num7)
				{
					horseCamera.camera.Priority = num7;
				}
				continue;
				IL_01ca:
				num6 = 1;
				goto IL_01cb;
			}
			_currentIndex = num;
			CurrentLeader = ((num >= 0 && !flag) ? _horseCameras[num].horse : null);
		}

		private void UpdateCameraControls(int leader, bool hasWinner, bool showingEffect)
		{
			if (leader < 0)
			{
				return;
			}
			float num = (hasWinner ? _winnerOrbitSpeed : 0f);
			float num2 = 0f;
			Keyboard current = ManualControl ? Keyboard.current : null;
			if (current != null)
			{
				bool isPressed = current.leftArrowKey.isPressed;
				bool isPressed2 = current.rightArrowKey.isPressed;
				if (isPressed | isPressed2)
				{
					num = ((isPressed2 ? 1f : 0f) - (isPressed ? 1f : 0f)) * _manualOrbitSpeed;
				}
				num2 = ((current.downArrowKey.isPressed ? 1f : 0f) - (current.upArrowKey.isPressed ? 1f : 0f)) * _manualZoomSpeed * Time.deltaTime;
			}
			_orbitAngle = Mathf.Repeat(_orbitAngle + num * Time.deltaTime, 360f);
			Quaternion quaternion = Quaternion.AngleAxis(_orbitAngle, Vector3.up);
			float min = Mathf.Min(_minimumFieldOfView, _maximumFieldOfView);
			float num3 = Mathf.Max(_minimumFieldOfView, _maximumFieldOfView);
			for (int i = 0; i < _cameraSettings.Length; i++)
			{
				var (cinemachineCamera, cinemachineFollow, vector, _) = _cameraSettings[i];
				if (cinemachineCamera != null)
				{
					if (i == _effectFocusIndex)
					{
						if (num2 != 0f)
						{
							_effectFocusBaseFieldOfView = Mathf.Clamp(_effectFocusBaseFieldOfView + num2, min, num3);
						}
						float a = (showingEffect ? _effectFocusZoomOut : 0f);
						float b = Mathf.Max(0f, num3 - _effectFocusBaseFieldOfView);
						cinemachineCamera.Lens.FieldOfView = _effectFocusBaseFieldOfView + Mathf.Min(a, b);
					}
					else if (num2 != 0f)
					{
						cinemachineCamera.Lens.FieldOfView = Mathf.Clamp(cinemachineCamera.Lens.FieldOfView + num2, min, num3);
					}
				}
				if (cinemachineFollow == null)
				{
					continue;
				}
				if (hasWinner && i == leader)
				{
					Vector3 vector2 = new Vector3(vector.x, 0f, vector.z).normalized;
					if (vector2 == Vector3.zero)
					{
						vector2 = Vector3.forward;
					}
					float num4 = ((cinemachineCamera == _encounterWinnerCamera) ? _encounterOrbitRadius : _winnerOrbitRadius);
					vector = vector2 * num4 + Vector3.up * _winnerOrbitHeight;
				}
				else if (showingEffect && i == leader)
				{
					vector *= _effectFocusDistanceScale;
				}
				cinemachineFollow.FollowOffset = quaternion * vector;
			}
		}

		private bool IsAvailable(int index)
		{
			if (index < 0 || index >= _horseCameras.Length)
			{
				return false;
			}
			HorseCamera horseCamera = _horseCameras[index];
			if (HasActiveCamera(horseCamera) && horseCamera.horse != null && horseCamera.horse.isActiveAndEnabled)
			{
				return !horseCamera.horse.IsEliminated;
			}
			return false;
		}

		private static bool HasActiveCamera(HorseCamera entry)
		{
			if (entry != null && entry.camera != null)
			{
				return entry.camera.gameObject.activeInHierarchy;
			}
			return false;
		}

		private bool IsRacing(int index)
		{
			if (IsAvailable(index) && _horseCameras[index].horse.IsRunning)
			{
				return !_horseCameras[index].horse.HasFinished;
			}
			return false;
		}
	}
}
