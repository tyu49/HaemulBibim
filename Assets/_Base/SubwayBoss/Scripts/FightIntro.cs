using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HaemulBibim.SubwayBoss
{
    /// <summary>싸움 전의 연출. 부서진 전동차 너머로 들리는 단소 소리, 정신을 차리는 일행, 일어서는 단소살인마.</summary>
    public sealed class FightIntro : MonoBehaviour
    {
        [SerializeField] private AudioSource effects;
        [SerializeField] private AudioClip tune, titleSound, step;

        /// <summary>mine의 등 뒤에서 끝난다.</summary>
        public IEnumerator Play(FightCamera view, BossView boss, IReadOnlyList<HeroView> heroes, int mine, Action title)
        {
            BossState start = FightMatch.StartBoss(heroes.Count);
            var seat = new Vector3(start.X, 0f, start.Z);
            boss.Place(seat, 180f);
            var stands = new Vector3[heroes.Count];
            for (int i = 0; i < heroes.Count; i++)
            {
                HeroState hero = FightMatch.StartOf(i, heroes.Count);
                stands[i] = new Vector3(hero.X, 0f, hero.Z);
                heroes[i].Place(stands[i], 0f, "HeroIdle");
                heroes[i].PlayOnce("HeroKnocked", 900, 0.5f);
            }

            // 1. 달빛 아래 앉아 단소를 부는 뒷모습에서 옆얼굴로 돌아 들어간다.
            effects.PlayOneShot(tune);
            for (float t = 0f; t < 3.4f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 3.4f), angle = Mathf.Lerp(35f, 118f, k) * Mathf.Deg2Rad, away = Mathf.Lerp(9.5f, 5.2f, k);
                boss.PlayLoop("BossSit");
                foreach (HeroView hero in heroes) hero.PlayOnce("HeroKnocked", 900, 0.5f);
                view.LookAt(seat + new Vector3(Mathf.Sin(angle) * away, Mathf.Lerp(3.4f, 1.3f, k), Mathf.Cos(angle) * away), seat + Vector3.up * Mathf.Lerp(1.4f, 1.75f, k), Mathf.Lerp(46f, 36f, k));
                yield return null;
            }

            // 2. 일행이 하나씩 일어선다.
            Vector3 middle = new(0f, 0f, stands[0].z);
            for (float t = 0f; t < 1.7f; t += Time.deltaTime)
            {
                float k = t / 1.7f;
                boss.PlayLoop("BossSit");
                for (int i = 0; i < heroes.Count; i++)
                    if (t < 1.15f + i * 0.08f) heroes[i].PlayOnce("HeroKnocked", 900, 0.5f + Mathf.Max(0f, t - i * 0.08f));
                    else heroes[i].Place(stands[i], 0f, "HeroIdle");
                view.LookAt(middle + new Vector3(-2.6f + k * 1.2f, 0.9f + k * 0.4f, 5.4f), middle + new Vector3(0.2f, 0.85f + k * 0.25f, 0f), 44f, 4f - k * 3f);
                yield return null;
            }

            // 3. 아래에서 올려다본 단소살인마가 일어나 단소를 겨눈다.
            bool isTitled = false;
            for (float t = 0f; t < 3.1f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.5f);
                boss.PlayOnce("BossStand", 901, t);
                foreach (HeroView hero in heroes) hero.Place(hero.transform.position, 0f, "HeroIdle");
                if (!isTitled && t >= 1.55f)
                {
                    isTitled = true;
                    title();
                    boss.Roar();
                    effects.PlayOneShot(titleSound);
                    effects.PlayOneShot(step);
                    view.Kick(6f);
                }
                Vector3 face = seat + Vector3.up * Mathf.Lerp(1.9f, 3.0f, k);
                view.LookAt(seat + new Vector3(Mathf.Lerp(1.5f, 0.7f, k), Mathf.Lerp(0.7f, 1.15f, k), -Mathf.Lerp(3.7f, 5.4f, k) + t * 0.12f), face, Mathf.Lerp(40f, 48f, k), Mathf.Lerp(-6f, 2f, k));
                yield return null;
            }
        }
    }
}
