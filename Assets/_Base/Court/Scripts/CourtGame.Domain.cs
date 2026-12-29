using System.Collections;
using PrimeTween;
using UnityEngine;

namespace HaemulBibim.Court
{
    // 열에 한 번, 돈을 적게 낸 쪽이 판결을 뒤집는 연출. 법봉 난타 → 영역전개 → 샌즈 던지기 → 뒤집힌 판결
    public sealed partial class CourtGame
    {
        private static readonly Color Blood = new(1f, 0.1f, 0.12f), SansBlue = new(0.2f, 0.75f, 1f);

        [Header("영역전개")]
        [SerializeField] private GameObject domain;
        [Tooltip("퍼지는 검은 구. 안쪽에서도 보이는 재질을 쓴다.")]
        [SerializeField] private Transform shell;
        [SerializeField] private Transform[] guillotines, blades;
        [Tooltip("단두대 날이 매달려 있는 높이와 떨어진 높이")]
        [SerializeField] private float bladeHigh = 3.3f, bladeLow = 1.0f;
        [Tooltip("발이 원점에 오도록 감싼 샌즈")]
        [SerializeField] private Transform sans;
        [SerializeField] private float sansHeight = 1.7f;
        [SerializeField] private Light sansLight;

        private Color roomSky, roomEquator, roomGround, roomFog, roomBack;

        private void PrepareDomain()
        {
            roomSky = RenderSettings.ambientSkyColor;
            roomEquator = RenderSettings.ambientEquatorColor;
            roomGround = RenderSettings.ambientGroundColor;
            roomFog = RenderSettings.fogColor;
            roomBack = view.backgroundColor;
            domain.SetActive(false);
            shell.gameObject.SetActive(false);
            sans.gameObject.SetActive(false);
        }

        private IEnumerator Overturn(CourtVerdict verdict)
        {
            CourtActor rebel = parties[verdict.Winner], victim = parties[verdict.Favored];
            yield return RefuseToFall(rebel, victim);
            yield return StealGavel(rebel, podiumBlocks[verdict.Winner]);
            yield return HammerMadly(rebel, podiumBlocks[verdict.Winner]);
            yield return ExpandDomain(rebel, victim, SideOf(verdict.Winner));
            yield return SummonSans(rebel);
            yield return ThrowSans(rebel, victim);
            yield return BreakDomain(rebel, victim, verdict.Winner);
        }

        /// <summary>이긴 쪽이 춤추는 뒤에서 진 쪽이 쓰러지지 않고 서 있다. 음악이 끊긴다.</summary>
        private IEnumerator RefuseToFall(CourtActor rebel, CourtActor victim)
        {
            yield return new WaitForSeconds(2.3f);
            Vector3 face = rebel.Head.position + Vector3.up * 0.1f;
            Vector3 forward = rebel.transform.forward;
            Shot(face + forward * 1.9f + Vector3.up * 0.1f, face, 34f, 0f, -forward * 0.9f);
            Tween.AudioPitch(music, 0.55f, 1.2f);
            rebel.Freeze();
            yield return new WaitForSeconds(1.25f);
            music.Stop();
            effects.PlayOneShot(scratchSound);
            // 시그마 얼굴 그대로 춤만 멈춰 돌아본다.
            victim.Play(CourtActor.Idle);
            victim.Hop(victim.transform.position, rebel.transform.position - victim.transform.position, 0.3f, 0.12f);
            crown.gameObject.SetActive(false);
            LightParty(-1, false);
            Tween.LightIntensity(key, keyPower * 0.45f, 0.3f);
            yield return new WaitForSeconds(0.35f);
            rebel.SetEyes(Blood);
            hud.Danger = 0.55f;
            hud.Letterbox(true);
            effects.PlayOneShot(gavelFinalSound, 0.7f);
            Shake(0.8f);
            yield return new WaitForSeconds(0.6f);
        }

        private IEnumerator StealGavel(CourtActor rebel, Transform block)
        {
            Transform stolen = judge.DropGavel();
            Vector3 start = stolen.position, anchor = rebel.transform.InverseTransformPoint(block.position);
            Quaternion turned = stolen.rotation;
            Vector3 middle = (start + block.position) * 0.5f;
            Shot(middle + new Vector3(0f, 0.6f, -3.1f), middle, 52f, 6f, Vector3.forward * 0.2f);
            effects.PlayOneShot(throwSound);
            const float Seconds = 0.5f;
            for (float time = 0f; time < Seconds; time += Time.deltaTime)
            {
                float t = time / Seconds;
                Vector3 end = rebel.transform.TransformPoint(anchor + new Vector3(0f, 0.3f, -0.35f));
                stolen.SetPositionAndRotation(Vector3.Lerp(start, end, t) + Vector3.up * (0.7f * 4f * t * (1f - t)), turned * Quaternion.Euler(-1080f * t, 0f, 0f));
                yield return null;
            }
            effects.PlayOneShot(coinSound);
            rebel.Play(CourtActor.Idle);
            rebel.TakeGavel(stolen, anchor, true);
        }

        /// <summary>점점 빨라지는 법봉 난타. 몇 번 칠 때마다 카메라가 더 가까운 각도로 튄다.</summary>
        private IEnumerator HammerMadly(CourtActor rebel, Transform block)
        {
            const int Hits = 30;
            Vector3 forward = rebel.transform.forward, right = rebel.transform.right, hit = block.position;
            for (int i = 0; i < Hits; i++)
            {
                switch (i)
                {
                    case 0: Shot(hit + forward * 2f + Vector3.up * 0.5f, hit + Vector3.up * 0.25f, 42f, 0f, -forward * 0.3f); break;
                    case 4: Shot(hit + forward * 0.75f - right * 0.75f + Vector3.up * 0.12f, hit + Vector3.up * 0.16f, 44f, 9f, Vector3.zero); break;
                    case 10: Shot(hit + forward * 1.1f + right * 0.4f - Vector3.up * 0.2f, hit + Vector3.up * 0.32f, 50f, -12f, Vector3.zero); break;
                    case 17: Shot(rebel.Head.position + forward * 0.95f + Vector3.up * 0.12f, rebel.Head.position + Vector3.up * 0.1f, 40f, 5f, -forward * 0.25f); break;
                    case 24: Shot(hit + forward * 0.6f + Vector3.up * 1.6f, hit, 48f, 0f, Vector3.down * 0.4f); break;
                }
                float gap = Mathf.Lerp(0.34f, 0.065f, Mathf.Sqrt((float)i / Hits)), high = Mathf.Lerp(1f, 0.5f, (float)i / Hits);
                for (float time = 0f; time < gap; time += Time.deltaTime)
                {
                    rebel.Swing = high * SwingAt(time / gap);
                    yield return null;
                }
                rebel.Swing = 0f;
                float heat = (i + 1f) / Hits;
                effects.PlayOneShot(gavelFastSound, 0.65f + 0.35f * heat);
                Burst(hit, 8 + (int)(26 * heat), Color.Lerp(new Color(1f, 0.8f, 0.4f), Blood, heat));
                Shake(0.45f + 0.75f * heat);
                hud.Danger = 0.55f + 0.45f * heat;
                if (i % 6 == 5) hud.Flash(0.18f + 0.2f * heat, Blood);
                yield return null;
            }
        }

        /// <summary>법봉을 치켜든 채 멈췄다가 마지막 한 방에 검은 구가 법정을 삼킨다.</summary>
        private IEnumerator ExpandDomain(CourtActor rebel, CourtActor victim, float side)
        {
            Vector3 center = rebel.transform.position, forward = rebel.transform.forward;
            Shot(center + forward * 2.1f + Vector3.up * 0.18f, center + Vector3.up * 0.95f, 48f, -4f, -forward * 0.35f);
            // 소리는 0.9초 동안 빨려 들어갔다가 터진다.
            effects.PlayOneShot(domainSound);
            for (float time = 0f; time < 0.9f; time += Time.deltaTime)
            {
                rebel.Swing = Mathf.Min(1.25f, time * 5f) * (time > 0.8f ? 1f - (time - 0.8f) / 0.1f : 1f);
                yield return null;
            }
            rebel.Swing = 0f;
            Shake(1.6f);
            hud.Flash(1f);
            shell.gameObject.SetActive(true);
            shell.position = center + Vector3.up * 0.5f;
            Tween.Scale(shell, Vector3.one * 0.2f, Vector3.one * 40f, 0.75f, Ease.InCubic);
            yield return new WaitForSeconds(0.38f);
            // 구가 카메라를 지나는 순간 법정을 치워, 안쪽에는 법봉을 든 사람만 남긴다.
            courtroom.SetActive(false);
            yield return new WaitForSeconds(0.24f);
            hud.SlamDomainTitle();
            yield return new WaitForSeconds(0.2f);
            // 구 안에서 빈 위쪽을 보며 글자만 남긴다.
            CutTo(new Pose(center + Vector3.up * 9f, Quaternion.LookRotation(Vector3.up, Vector3.forward)), 50f);
            hud.Danger = 0f;

            // 화면이 검은 동안 법정을 영역으로 바꾼다.
            domain.SetActive(true);
            SetMood(true);
            foreach (Transform guillotine in guillotines) SetHeight(guillotine, -5.2f);
            foreach (Transform blade in blades) SetHeight(blade, bladeHigh);
            Vector3 rebelSpot = new(side * 1.55f, 0f, -0.2f), victimSpot = new(-side * 1.55f, 0f, -0.2f);
            rebel.PlaceAt(rebelSpot, (victimSpot - rebelSpot).normalized + TowardCamera * 0.55f);
            victim.PlaceAt(victimSpot, (rebelSpot - victimSpot).normalized + TowardCamera * 0.55f);
            victim.Play(CourtActor.Idle, 0f);
            // 받침이 없으니 법봉은 가슴 앞에 든다.
            rebel.TakeGavel(rebel.DropGavel(), new Vector3(0.2f, 0.42f, 0.45f), false);
            yield return new WaitForSeconds(0.95f);

            shell.gameObject.SetActive(false);
            Vector3 aim = new(0f, 1.35f, 1f);
            Shot(new Vector3(0f, 0.35f, -5.4f), aim, 58f, 0f, new Vector3(0f, 0.35f, 0.9f));
            Shake(1f);
            for (int i = 0; i < guillotines.Length; i++)
            {
                Tween.LocalPositionY(guillotines[i], 0f, 0.5f, Ease.OutBack, startDelay: i * 0.13f);
                Tween.Delay(this, i * 0.13f + 0.12f, self =>
                {
                    self.effects.PlayOneShot(self.bladeSound, 0.5f);
                    self.Shake(0.55f);
                });
            }
            yield return Tremble(victim, guillotines.Length * 0.13f + 1f);
        }

        private static void SetHeight(Transform target, float height)
        {
            Vector3 position = target.localPosition;
            position.y = height;
            target.localPosition = position;
        }

        private static IEnumerator Tremble(CourtActor actor, float seconds)
        {
            Vector3 spot = actor.transform.position;
            for (float time = 0f; time < seconds; time += Time.deltaTime)
            {
                actor.transform.position = spot + new Vector3(Mathf.Sin(Time.time * 70f) * 0.012f, 0f, 0f);
                yield return null;
            }
            actor.transform.position = spot;
        }

        private IEnumerator SummonSans(CourtActor rebel)
        {
            // 가려지지 않게 가운데 쪽으로 비켜 솟는다.
            Vector3 spot = rebel.transform.position + new Vector3(-0.72f * Mathf.Sign(rebel.transform.position.x), 0f, 1.1f);
            sans.gameObject.SetActive(true);
            sans.SetPositionAndRotation(spot + Vector3.down * (sansHeight + 0.4f), Quaternion.LookRotation(TowardCamera));
            sansLight.transform.position = spot + new Vector3(0f, 1.2f, -0.8f);
            sansLight.gameObject.SetActive(true);
            Shot(rebel.transform.position + new Vector3(0f, 0.25f, -2.6f), Vector3.Lerp(rebel.transform.position, spot, 0.5f) + Vector3.up * 1f, 48f, 5f, new Vector3(0f, 0.1f, 0.4f));
            PlayMusic(domainMusic, 0.42f);
            Tween.LightIntensity(sansLight, 0f, 14f, 0.8f);
            Tween.PositionY(sans, 0f, 1.1f, Ease.OutCubic);
            for (float time = 0f; time < 1.1f; time += Time.deltaTime)
            {
                rebel.Swing = Mathf.Min(1.2f, time * 3f);
                Shake(0.35f);
                Burst(spot + new Vector3(Random.Range(-0.5f, 0.5f), 0.05f, 0f), 2, SansBlue);
                yield return null;
            }
            effects.PlayOneShot(sansVoice);
            hud.Flash(0.35f, SansBlue);
            yield return new WaitForSeconds(0.85f);
        }

        private IEnumerator ThrowSans(CourtActor rebel, CourtActor victim)
        {
            // 법봉을 내던지고 샌즈를 머리 위로 번쩍 든다.
            rebel.DropGavel().gameObject.SetActive(false);
            Vector3 from = sans.position, lifted = rebel.transform.position + Vector3.up * 1.42f, toVictim = (victim.transform.position - rebel.transform.position).normalized;
            Vector3 beside = Vector3.Cross(Vector3.up, toVictim);
            Quaternion standing = sans.rotation, lying = Quaternion.LookRotation(Vector3.up, toVictim);
            Vector3 up = new(0.3f, 1.4f, 0.05f), upLeft = new(-0.3f, 1.4f, 0.05f);
            Shot(rebel.transform.position + new Vector3(0f, 0.45f, -3.1f), rebel.transform.position + Vector3.up * 1.05f, 50f, 0f, Vector3.forward * 0.4f);
            for (float time = 0f; time < 0.55f; time += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0f, 1f, time / 0.55f);
                // 눕힌 몸의 한가운데가 손 위에 오게 한다.
                PoseSans(Vector3.Lerp(from + Vector3.up * sansHeight * 0.5f, lifted, t) + Vector3.up * (0.5f * 4f * t * (1f - t)), Quaternion.Slerp(standing, lying, t));
                rebel.Reach(up, upLeft, t);
                yield return null;
            }
            rebel.Reach(up, upLeft, 1f);
            Shake(0.9f);
            effects.PlayOneShot(gavelFinalSound, 0.6f);
            for (float time = 0f; time < 0.6f; time += Time.deltaTime)
            {
                PoseSans(lifted - toVictim * (0.22f * Mathf.SmoothStep(0f, 1f, time / 0.6f)) + Vector3.up * (Mathf.Sin(Time.time * 60f) * 0.015f), lying);
                yield return null;
            }

            // 던지는 사람의 어깨 너머에서 맞는 사람을 본다.
            victim.Freeze();
            Shot(rebel.transform.position - toVictim * 1.5f - beside * 0.75f * Mathf.Sign(Vector3.Dot(beside, Vector3.forward)) + Vector3.up * 1.25f, victim.transform.position + Vector3.up * 0.7f, 50f, -8f, toVictim * 0.7f);
            effects.PlayOneShot(throwSound);
            Vector3 target = victim.transform.position + Vector3.up * 0.72f;
            Vector3 down = new(0.22f, 0.75f, 0.42f), downLeft = new(-0.22f, 0.75f, 0.42f);
            const float Flight = 0.62f;
            Vector3 release = lifted - toVictim * 0.22f;
            for (float time = 0f; time < Flight; time += Time.deltaTime)
            {
                float t = time / Flight, swing = Mathf.Clamp01(t * 4f);
                PoseSans(Vector3.Lerp(release, target, t) + Vector3.up * (0.35f * 4f * t * (1f - t)), Quaternion.AngleAxis(720f * t, beside) * lying);
                rebel.Reach(Vector3.Lerp(up, down, swing), Vector3.Lerp(upLeft, downLeft, swing), 1f - Mathf.Clamp01((t - 0.6f) / 0.4f));
                yield return null;
            }

            rebel.Reach(up, upLeft, 0f);
            hud.Flash(1f);
            effects.PlayOneShot(impactSound);
            Shake(2.1f);
            Burst(target, 160, SansBlue);
            victim.RemoveSigma();
            victim.Play(CourtActor.Fall, 0f);
            victim.Hop(victim.transform.position + toVictim * 0.7f, -toVictim, 0.7f, 0.5f);
            Vector3 middle = victim.transform.position + toVictim * 0.35f;
            Shot(middle + new Vector3(0f, 0.55f, -3.4f), middle + Vector3.up * 0.6f, 50f, 7f, Vector3.forward * 0.3f);
            foreach (Transform blade in blades) Tween.LocalPositionY(blade, bladeLow, 0.28f, Ease.InQuad);
            Tween.Delay(this, 0.28f, self =>
            {
                self.effects.PlayOneShot(self.bladeSound);
                self.Shake(1f);
            });
            // 맞고 튕겨 나간 샌즈는 빙글빙글 돌며 하늘로 사라진다.
            for (float time = 0f; time < 1.3f; time += Time.deltaTime)
            {
                PoseSans(target + new Vector3(toVictim.x * 1.6f, 4.8f, 1.5f) * time, Quaternion.AngleAxis(1100f * time, beside + Vector3.up * 0.3f) * lying);
                yield return null;
            }
            sans.gameObject.SetActive(false);
        }

        // sans의 원점은 발이므로 몸의 한가운데를 center에 맞춘다.
        private void PoseSans(Vector3 center, Quaternion rotation) =>
            sans.SetPositionAndRotation(center - rotation * Vector3.up * (sansHeight * 0.5f), rotation);

        /// <summary>영역이 깨지고 법정으로 돌아온다. 판결이 뒤집혀 있다.</summary>
        private IEnumerator BreakDomain(CourtActor rebel, CourtActor victim, int winner)
        {
            gavel.gameObject.SetActive(true);
            rebel.TakeGavel(gavel, new Vector3(0.2f, 0.42f, 0.45f), true);
            rebel.Play(CourtActor.Idle);
            Vector3 forward = rebel.transform.forward, spot = rebel.transform.position;
            Shot(spot + forward * 1.9f + Vector3.up * 0.35f, spot + Vector3.up * 0.75f, 46f, -5f, -forward * 0.4f);
            for (float time = 0f; time < 0.7f; time += Time.deltaTime)
            {
                rebel.Swing = 1.2f * SwingAt(time / 0.7f);
                yield return null;
            }
            rebel.Swing = 0f;
            music.Stop();
            effects.PlayOneShot(gavelFinalSound);
            effects.PlayOneShot(shatterSound);
            Shake(1.4f);
            hud.Flash(1f);

            domain.SetActive(false);
            sansLight.gameObject.SetActive(false);
            courtroom.SetActive(true);
            SetMood(false);
            hud.Danger = 0f;
            hud.Letterbox(false);
            key.intensity = keyPower;
            LeaveBeard();
            rebel.DropGavel().gameObject.SetActive(false);
            rebel.SetEyes(null);
            rebel.PlaceAt(FrontOf(winner), TowardCamera);
            victim.PlaceAt(FrontOf(1 - winner), TowardCamera);
            victim.Lie();
            StartDance(winner);
            LightParty(winner, false);
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>판사는 충격에 수염이 돌아가 머리 위로 올라가 있다.</summary>
        private void LeaveBeard()
        {
            judge.Play(CourtActor.Idle, 0f);
            // 머리 가운데는 Head 뼈보다 0.18 위에 있다.
            beard.RotateAround(judge.Head.position + judge.transform.up * 0.18f, judge.transform.right, -118f);
        }

        private void SetMood(bool inDomain)
        {
            RenderSettings.ambientSkyColor = inDomain ? new Color(0.42f, 0.2f, 0.26f) : roomSky;
            RenderSettings.ambientEquatorColor = inDomain ? new Color(0.36f, 0.1f, 0.14f) : roomEquator;
            RenderSettings.ambientGroundColor = inDomain ? new Color(0.4f, 0.04f, 0.07f) : roomGround;
            RenderSettings.fogColor = inDomain ? new Color(0.05f, 0f, 0.015f) : roomFog;
            view.backgroundColor = inDomain ? new Color(0.02f, 0f, 0.008f) : roomBack;
            key.intensity = keyPower * (inDomain ? 0.6f : 1f);
        }
    }
}
