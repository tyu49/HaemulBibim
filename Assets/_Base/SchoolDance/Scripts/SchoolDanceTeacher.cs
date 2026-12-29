using System;
using System.Collections;
using PrimeTween;
using TMPro;
using UnityEngine;

namespace HaemulBibim.SchoolDance
{
    /// <summary>칠판에 글을 쓰다가 멈칫하고, 돌아보고, 걸린 학생을 리볼버로 쏘는 선생님. 언제 무엇을 할지는 규칙이 정한다.</summary>
    [RequireComponent(typeof(Animator))]
    public sealed class SchoolDanceTeacher : MonoBehaviour
    {
        private const float LettersPerSecond = 6.5f;

        [SerializeField] private Renderer revolver;
        [SerializeField] private Renderer chalk;
        [SerializeField] private Transform hand;
        [SerializeField] private Light muzzleLight;
        [SerializeField] private ParticleSystem muzzleSmoke;
        [Tooltip("총알이 지나간 자리")]
        [SerializeField] private LineRenderer tracer;

        [Header("칠판")]
        [SerializeField] private TextMeshPro writing;
        [SerializeField, TextArea(3, 5)] private string[] pages;
        [Tooltip("글을 쓰며 오가는 범위")]
        [SerializeField] private Vector2 walkRange = new(-1.9f, 1.3f);
        [Tooltip("오른손이 몸에서 벗어난 거리")]
        [SerializeField] private float handOffset = 0.42f;

        private Animator animator;
        private Vector3 home;
        private float letters, yaw, targetYaw, turnSpeed, wipe;
        private int page;
        private bool isWriting;

        public Vector3 Face => transform.position + Vector3.up * 1.1f;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            home = transform.position;
            transform.position = home + Vector3.right * walkRange.x;
            tracer.enabled = muzzleLight.enabled = false;
            ShowPage(0);
            Hold(false);
            Write();
        }

        public void SetState(TeacherState state)
        {
            StopAllCoroutines();
            Hold(false);
            isWriting = false;
            switch (state)
            {
                case TeacherState.Writing:
                    Write();
                    break;
                case TeacherState.Halting:
                    animator.CrossFadeInFixedTime("TeacherHalt", 0.04f, 0, 0f);
                    break;
                case TeacherState.Watching:
                    // 천천히 도는 것보다 한순간에 돌아보는 쪽이 무섭다.
                    Turn(180f, 1500f);
                    animator.CrossFadeInFixedTime("TeacherWatch", 0.08f, 0, 0f);
                    break;
            }
        }

        /// <summary>총을 뽑아 차례로 쏘고 연기를 분다. shoot는 맞는 순간마다 부른다.</summary>
        public void Shoot(SchoolDanceSeat[] targets, Action<SchoolDanceSeat> aim, Action<SchoolDanceSeat> shoot, Action draw)
        {
            StopAllCoroutines();
            isWriting = false;
            StartCoroutine(ShootAll(targets, aim, shoot, draw));
        }

        private IEnumerator ShootAll(SchoolDanceSeat[] targets, Action<SchoolDanceSeat> aim, Action<SchoolDanceSeat> shoot, Action draw)
        {
            Hold(true);
            animator.CrossFadeInFixedTime("TeacherDraw", 0.05f, 0, 0f);
            Turn(YawTo(targets[0].Chest), 900f);
            draw();
            yield return new WaitForSeconds(SchoolDanceRules.DrawSeconds);
            foreach (SchoolDanceSeat target in targets)
            {
                Turn(YawTo(target.Chest), 1200f);
                aim(target);
                yield return new WaitForSeconds(0.3f);
                Fire(target.Chest);
                shoot(target);
                yield return new WaitForSeconds(SchoolDanceRules.ShotSeconds - 0.3f);
            }
            animator.CrossFadeInFixedTime("TeacherBlow", 0.12f, 0, 0f);
        }

        private void Fire(Vector3 target)
        {
            animator.Play("TeacherFire", 0, 0f);
            Vector3 muzzle = hand.position + (target - hand.position).normalized * 0.42f + Vector3.up * 0.06f;
            muzzleLight.transform.position = muzzleSmoke.transform.position = muzzle;
            muzzleSmoke.transform.rotation = Quaternion.LookRotation(target - muzzle);
            muzzleSmoke.Emit(22);
            tracer.SetPosition(0, muzzle);
            tracer.SetPosition(1, target);
            tracer.enabled = muzzleLight.enabled = true;
            Tween.Delay(this, 0.07f, teacher => teacher.tracer.enabled = teacher.muzzleLight.enabled = false);
        }

        private void Write()
        {
            isWriting = true;
            Turn(0f, 620f);
            animator.CrossFadeInFixedTime("TeacherWrite", 0.18f, 0);
        }

        private void Turn(float degrees, float speed)
        {
            targetYaw = degrees;
            turnSpeed = speed;
        }

        private float YawTo(Vector3 point)
        {
            Vector3 way = point - transform.position;
            return Mathf.Repeat(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 360f);
        }

        private void Hold(bool gun)
        {
            revolver.enabled = gun;
            chalk.enabled = !gun;
        }

        private void ShowPage(int index)
        {
            page = index % pages.Length;
            writing.text = pages[page];
            writing.maxVisibleCharacters = 0;
            writing.ForceMeshUpdate();
            letters = 0f;
        }

        private void Update()
        {
            yaw = Mathf.MoveTowards(yaw, targetYaw, turnSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (!isWriting || yaw > 40f) return;

            int count = writing.textInfo.characterCount;
            if (letters >= count)
            {
                // 다 쓰면 잠깐 두었다가 지우고 다음 글을 쓴다.
                if ((wipe += Time.deltaTime) < 1f) return;
                wipe = 0f;
                ShowPage(page + 1);
                return;
            }

            letters += LettersPerSecond * Time.deltaTime;
            writing.maxVisibleCharacters = (int)letters;
            TMP_CharacterInfo letter = writing.textInfo.characterInfo[Mathf.Clamp((int)letters, 0, count - 1)];
            float x = writing.transform.TransformPoint((letter.bottomLeft + letter.topRight) * 0.5f).x - handOffset;
            Vector3 position = transform.position;
            position.x = Mathf.MoveTowards(position.x, Mathf.Clamp(x, home.x + walkRange.x, home.x + walkRange.y), 2.6f * Time.deltaTime);
            transform.position = position;
        }
    }
}
