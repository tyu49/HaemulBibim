using UnityEngine;

namespace HorseRace.Racing.CoreSystem
{
	[CreateAssetMenu(fileName = "Anim param", menuName = "SO/Animate/Anim param", order = 0)]
	public class AnimParamSO : ScriptableObject
	{
		[field: SerializeField]
		public string ParamName { get; private set; }

		[field: SerializeField]
		public int ParamHash { get; private set; }

		private void OnEnable()
		{
			UpdateHash();
		}

		private void OnValidate()
		{
			UpdateHash();
		}

		private void UpdateHash()
		{
			ParamHash = ((!string.IsNullOrWhiteSpace(ParamName)) ? Animator.StringToHash(ParamName) : 0);
		}
	}
}
