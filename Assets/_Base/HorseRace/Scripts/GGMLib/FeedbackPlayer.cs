using UnityEngine;

namespace GGMLib.CoreLibrary
{
	public class FeedbackPlayer : MonoBehaviour
	{
		private AbstractFeedback[] _feedbacks;

		private void Awake()
		{
			_feedbacks = ((Component)this).GetComponents<AbstractFeedback>();
		}

		public void PlayAllFeedbacks()
		{
			AbstractFeedback[] feedbacks = _feedbacks;
			for (int i = 0; i < feedbacks.Length; i++)
			{
				feedbacks[i].CreateFeedback();
			}
		}

		public void StopAllFeedbacks()
		{
			AbstractFeedback[] feedbacks = _feedbacks;
			for (int i = 0; i < feedbacks.Length; i++)
			{
				feedbacks[i].StopFeedback();
			}
		}
	}
}
