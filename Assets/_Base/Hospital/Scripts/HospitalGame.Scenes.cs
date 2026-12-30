using System.Collections;
using HaemulBibim.Court;
using UnityEngine;

namespace HaemulBibim.Hospital
{
    /// <summary>인트로, 붙잡히는 순간, 문을 나서는 순간, 바깥에서 맞는 끝.</summary>
    public sealed partial class HospitalGame
    {
        private const float DarkAt = 3.45f, ChangeAt = 2.5f, RoleSeconds = 1.75f, ScareSeconds = 0.95f;
        private static readonly Color RedGlow = new(1f, 0.16f, 0.1f), GreenGlow = new(0.4f, 1f, 0.6f), RedEyes = new(1f, 0.05f, 0.02f), YellowEyes = new(1f, 0.92f, 0.25f), BloodFlash = new(0.75f, 0.02f, 0f, 0.6f);

        // 가운데는 문 앞에 설 괴물의 자리로 비워 둔다.
        private static readonly float[] LandX = { -1.2f, 1.2f, -2.45f };

        [Header("바깥")]
        [SerializeField] private GameObject outside;
        [SerializeField] private CourtActor[] visitors;
        [SerializeField] private Transform frontView, endView, doorstep;
        [SerializeField] private Transform[] frontLeaves;
        private Vector3 endAt;
        [SerializeField] private Light sign, doorGlow, moon, faceLight;

        // ---------- 인트로: 번개가 칠 때 한 명이 뒤를 돌아본다. 다음 번개에 그 자리에는 괴물이 서 있다 ----------

        private IEnumerator PlayIntro()
        {
            ShowOutside(true);
            for (int i = 0; i < players.Length; i++)
            {
                visitors[i].PlaceAt(Slot(i), Vector3.back);
                visitors[i].Play(CourtActor.Idle, 0f);
            }
            SetLeaves(frontLeaves, 0f);
            doorGlow.enabled = faceLight.enabled = false;
            ambience.Play();
            hud.Cover(0f, 0.5f);

            CourtActor chosen = visitors[monsterSeat];
            Vector3 face = Slot(monsterSeat) + Vector3.up * 0.95f, near = face + new Vector3(0.12f, 0.06f, 1.75f);
            float moonPower = moon.intensity;
            bool hasThunder = false, hasTurned = false, hasChanged = false;
            for (float t = 0f; t < DarkAt; t += Time.deltaTime)
            {
                float walk = Mathf.SmoothStep(0f, 1f, t / 1.5f), close = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.72f, 2.0f, t));
                Vector3 far = Vector3.Lerp(frontView.position, frontView.position + frontView.forward * 1.6f, walk);
                view.transform.SetPositionAndRotation(Vector3.Lerp(far, near, close) + Random.insideUnitSphere * (close * 0.012f), Quaternion.Slerp(frontView.rotation, Quaternion.LookRotation(face - near), close));
                view.fieldOfView = Mathf.Lerp(46f, 34f, close);
                // 첫 번개에는 모두 문을 보고 있고, 두 번째 번개에는 한 명이 이쪽을 보고 있다.
                bool isBolt = t is > 0.35f and < 0.43f or > 0.5f and < 0.62f or > 1.5f and < 1.6f or > 1.66f and < 1.95f or > ChangeAt and < ChangeAt + 0.1f or > ChangeAt + 0.16f and < ChangeAt + 0.5f;
                moon.intensity = moonPower * (isBolt ? 9f : 1f);
                sign.intensity = Mathf.PerlinNoise(t * 9f, 2f) > 0.45f ? 6f : 0.4f;
                if (!hasThunder && t > 0.35f)
                {
                    hasThunder = true;
                    effects.PlayOneShot(thunderSound);
                }
                if (!hasTurned && t > 1.5f)
                {
                    hasTurned = true;
                    chosen.PlaceAt(Slot(monsterSeat), Vector3.forward);
                    chosen.Freeze();
                    chosen.SetEyes(EyesOf(chosen));
                    faceLight.enabled = true;
                    faceLight.transform.position = face + new Vector3(0f, -0.35f, 0.75f);
                    effects.PlayOneShot(alertSound);
                    effects.PlayOneShot(thunderSound, 0.8f);
                }
                if (!hasChanged && t > ChangeAt)
                {
                    hasChanged = true;
                    chosen.gameObject.SetActive(false);
                    faceLight.enabled = false;
                    monster.SetFirstPerson(false);
                    monster.transform.SetParent(outside.transform);
                    monster.Lunge();
                    effects.PlayOneShot(caughtSound, 0.7f);
                    effects.PlayOneShot(thunderSound);
                }
                if (hasChanged)
                {
                    // 사람 눈높이에 있던 화면이 훌쩍 큰 얼굴을 올려다본다.
                    float rise = Mathf.SmoothStep(0f, 1f, (t - ChangeAt) / 0.22f);
                    Vector3 stand = Slot(monsterSeat);
                    monster.Show(new Vector2(stand.x, stand.z - 0.2f), 0f, true, false, false, false);
                    view.transform.rotation = Quaternion.Slerp(Quaternion.LookRotation(face - near), Quaternion.LookRotation(monster.HeadPosition - near), rise) * Quaternion.Euler(0f, 0f, Random.Range(-2.5f, 2.5f));
                    view.fieldOfView = Mathf.Lerp(34f, 62f, rise) - (t - ChangeAt) * 9f;
                }
                yield return null;
            }
            moon.intensity = moonPower;
            faceLight.enabled = false;
            hud.Cover(1f, 0f);
            chosen.gameObject.SetActive(true);
            monster.transform.SetParent(inside.transform);
            monster.SetFirstPerson(IsMonster);
            hud.ShowRole(IsMonster, players[monsterSeat].Name);
            yield return new WaitForSeconds(RoleSeconds);

            ShowOutside(false);
            monster.SetSounds(true);
            Present(0f);
            effects.PlayOneShot(clickSound);
            // 눈꺼풀이 열리듯 어둠이 걷힌다. 괴물은 풀려날 때까지 어둠 속에서 소리만 본다.
            hud.HideRole();
            hud.Cover(IsMonster ? 0.82f : 0f, 0.8f);
            yield return new WaitForSeconds(IntroSeconds - DarkAt - RoleSeconds);

            hud.ShowPlay(IsMonster);
            chaseMusic.Play();
            isPlaying = true;
            if (!IsMonster) yield break;
            yield return new WaitForSeconds(HospitalRules.HeadStart(players.Length) - 0.2f);
            if (isFinished) yield break;
            effects.PlayOneShot(alertSound, 0.6f);
            hud.Cover(0f, 0.35f);
        }

        // 몸이 붉은 사람은 빨간 눈이 묻히므로 노랗게 빛난다.
        private static Color EyesOf(CourtActor actor) => actor.BodyColor.r > 0.6f && actor.BodyColor.g < 0.5f ? YellowEyes : RedEyes;

        // 문 앞에 옆으로 나란히 선다.
        private Vector3 Slot(int index) => new((index - (players.Length - 1) * 0.5f) * -1.05f, 0f, doorstep.position.z + 3.1f);

        private void ShowOutside(bool isOutside)
        {
            outside.SetActive(isOutside);
            inside.SetActive(!isOutside);
            foreach (Light light in flashlight) light.enabled = !isOutside;
        }

        private static void SetLeaves(Transform[] leaves, float angle, int first = 0)
        {
            leaves[first].localRotation = Quaternion.Euler(0f, angle, 0f);
            leaves[first + 1].localRotation = Quaternion.Euler(0f, 180f - angle, 0f);
        }

        // ---------- 붙잡히는 순간 ----------

        public void Catch(int victim)
        {
            if (!isPlaying && !isFinished) return;
            if (victim == viewSeat) StartCoroutine(PlayScare(victim, false));
            else if (ViewsMonster)
            {
                effects.PlayOneShot(caughtSound, 0.6f);
                hud.Flash(BloodFlash, 0.3f);
                shake = 0.8f;
            }
            else Say(caughtSound, now.People[monsterSeat].Position, 1f);
        }

        // 괴물의 얼굴이 화면을 채운다. 목숨이 남아 있으면 바로 뿌리치고 달아난다.
        private IEnumerator PlayScare(int victim, bool isLast)
        {
            busy++;
            isScared = true;
            Transform eye = view.transform;
            Vector2 here = new(eye.position.x, eye.position.z), way = isLast ? HospitalRules.Facing(eye.eulerAngles.y) : (now.People[monsterSeat].Position - here).normalized;
            if (way == Vector2.zero) way = HospitalRules.Facing(eye.eulerAngles.y);
            // 사물함에서 끌려 나올 때는 문 앞에서 바깥을 보게 한다. 안에 있으면 문짝과 벽이 얼굴을 가린다.
            foreach (HospitalPlan.Item locker in plan.Of("locker"))
            {
                if (Vector2.Distance(locker.Position, here) > 0.6f) continue;
                here = locker.Position + locker.Forward * 0.6f;
                way = locker.Forward;
            }
            // 벽 속이면 뚫린 쪽을 찾는다.
            for (int i = 0; i < 12 && !plan.CanSee(here, here + way * 1.5f); i++) way = Quaternion.Euler(0f, 0f, 30f) * way;
            float facing = Mathf.Atan2(-way.x, -way.y) * Mathf.Rad2Deg;
            monster.SetPower(1f);
            monster.Lunge();
            effects.PlayOneShot(caughtSound);
            hud.Flash(BloodFlash, 0.35f);
            Quaternion from = eye.rotation;
            var stand = new Vector3(here.x, eye.position.y, here.y);
            for (float t = 0f; t < ScareSeconds; t += Time.deltaTime)
            {
                float lunge = Mathf.Lerp(2.4f, 1.62f, Mathf.Clamp01(t / 0.16f)) - t * 0.16f;
                monster.Show(here + way * lunge, facing, true, true, false, false);
                Quaternion toFace = Quaternion.LookRotation(monster.HeadPosition + Vector3.down * 0.12f - stand);
                eye.SetPositionAndRotation(stand + Random.insideUnitSphere * 0.035f, Quaternion.Slerp(from, toFace, t / 0.1f) * Quaternion.Euler(0f, 0f, Random.Range(-5f, 5f)));
                view.fieldOfView = Mathf.Lerp(74f, 50f, t / 0.9f);
                yield return null;
            }
            hud.Cover(1f, 0f);
            bool isOut = isLast || now.People[victim].State != PersonState.Active;
            if (victim == seat)
            {
                // 괴물을 등지고 깨어난다.
                yaw = Mathf.Atan2(-way.x, -way.y) * Mathf.Rad2Deg;
                pitch = 0f;
            }
            yield return new WaitForSeconds(isOut ? 0.7f : 0.12f);
            isScared = false;
            if (!isLast)
            {
                if (isOut) WatchNext();
                hud.Cover(0f, isOut ? 0.5f : 0.3f);
                shake = 0.8f;
            }
            busy--;
        }

        // 아직 병동에 있는 사람의 눈으로 옮겨 간다. 아무도 없으면 곧 끝난다.
        private void WatchNext()
        {
            for (int i = 0; i < now.People.Length; i++)
            {
                if (i == monsterSeat || now.People[i].State != PersonState.Active) continue;
                viewSeat = i;
                stepFrom = now.People[i].Position;
                hud.ShowWatch(players[i].Name);
                return;
            }
        }

        // ---------- 문을 나서는 순간 ----------

        private IEnumerator PlayLeave(int who)
        {
            busy++;
            Vector2 at = now.People[who].Position;
            System.Collections.Generic.IReadOnlyList<HospitalPlan.Item> exits = plan.Of("exit");
            int index = 0;
            for (int i = 1; i < exits.Count; i++)
                if ((exits[i].Position - at).sqrMagnitude < (exits[index].Position - at).sqrMagnitude) index = i;
            bool isMine = who == viewSeat;
            if (isMine) effects.PlayOneShot(doorSound, 0.7f);
            else Say(doorSound, at, 1f);
            isScared |= isMine;
            Transform eye = view.transform;
            Vector3 door = new(exits[index].Position.x, HospitalRules.EyeHeight, exits[index].Position.y), start = eye.position;
            Quaternion from = eye.rotation, to = Quaternion.Euler(0f, exits[index].Yaw + 180f, 0f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float p = Mathf.SmoothStep(0f, 1f, t / 0.6f);
                SetLeaves(exitLeaves, p * 95f, index * 2);
                if (isMine) eye.SetPositionAndRotation(Vector3.Lerp(start, door, p * 0.8f), Quaternion.Slerp(from, to, p * 1.6f));
                yield return null;
            }
            if (isMine)
            {
                hud.Flash(Color.white, 1.1f);
                isScared = false;
                WatchNext();
            }
            busy--;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                SetLeaves(exitLeaves, Mathf.Lerp(95f, 0f, t), index * 2);
                yield return null;
            }
        }

        // ---------- 끝 ----------

        /// <summary>모두 나갔거나 붙잡혔거나, 시간이 다 됐다. 자리마다 결과와 보상이 온다.</summary>
        public void Finish(PersonState[] states, int[] money, int[] health)
        {
            if (isFinished) return;
            isFinished = true;
            StartCoroutine(PlayEnd(states, money, health));
        }

        private IEnumerator PlayEnd(PersonState[] states, int[] money, int[] health)
        {
            // 마지막 사람이 붙잡히거나 나가는 장면까지 보고 끝낸다.
            yield return new WaitForSeconds(isOnline ? ViewDelay + 0.1f : 0.05f);
            float limit = Time.time + 3f;
            while (busy > 0 && Time.time < limit) yield return null;
            isPlaying = false;
            FreeCursor();
            hud.HidePlay();
            chaseMusic.Stop();

            bool isTimeUp = false;
            for (int i = 0; i < states.Length; i++) isTimeUp |= i != monsterSeat && states[i] == PersonState.Active;
            if (isTimeUp) yield return PlayTimeUp(states[viewSeat] == PersonState.Active && !ViewsMonster);
            monster.SetSounds(false);
            ambience.Stop();
            hud.Cover(1f, 0.15f);
            yield return new WaitForSeconds(0.45f);
            yield return PlayOutside(states, money, health);
            ResultShown?.Invoke();
            if (isOnline) yield break;
            hud.ShowRetry();
            canRestart = true;
        }

        // 불이 모두 나가고, 조용해진 뒤 바로 앞에서 켜진다.
        private IEnumerator PlayTimeUp(bool isMe)
        {
            foreach (Light light in flashlight) light.enabled = false;
            foreach (Light light in tubes) light.enabled = false;
            foreach (Light light in guides) light.enabled = false;
            foreach (Renderer model in tubeModels) model.enabled = false;
            foreach (Renderer model in guideModels) model.enabled = false;
            monster.SetSounds(false);
            monster.SetPower(0f);
            ambience.Stop();
            effects.PlayOneShot(clickSound);
            yield return new WaitForSeconds(1.1f);
            if (isMe) yield return PlayScare(viewSeat, true);
        }

        // 나간 사람은 춤추고, 못 나간 사람은 한 명씩 내던져진다. 괴물이었던 사람은 마지막에 문 앞에 선다.
        private IEnumerator PlayOutside(PersonState[] states, int[] money, int[] health)
        {
            ShowOutside(true);
            SetLeaves(frontLeaves, 0f);
            view.fieldOfView = 44f;
            // 사람이 적으면 더 가까이서 본다.
            endAt = endView.position + endView.forward * ((4 - states.Length) * 0.75f);
            view.transform.SetPositionAndRotation(endAt, endView.rotation);
            doorGlow.enabled = faceLight.enabled = false;
            foreach (CourtActor visitor in visitors) visitor.gameObject.SetActive(false);
            hud.Cover(0f, 0.25f);
            yield return new WaitForSeconds(0.4f);

            int escaped = 0, people = states.Length - 1;
            for (int i = 0; i < states.Length; i++) if (i != monsterSeat && states[i] == PersonState.Escaped) escaped++;
            doorGlow.enabled = true;
            doorGlow.color = escaped > 0 ? GreenGlow : RedGlow;
            effects.PlayOneShot(doorSound, 0.5f);
            Vector3 inDoor = doorstep.position + Vector3.back * 0.6f;
            StartCoroutine(SwingFront(0f, 110f, 0.18f));

            // 살아 나온 사람이 먼저 뛰쳐나온다.
            int place = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < states.Length; i++)
                {
                    bool isOut = states[i] == PersonState.Escaped;
                    if (i == monsterSeat || isOut != (pass == 0)) continue;
                    var land = new Vector3(LandX[place++], 0f, doorstep.position.z + 2.5f);
                    CourtActor actor = visitors[i];
                    actor.gameObject.SetActive(true);
                    actor.PlaceAt(inDoor, Vector3.forward);
                    actor.Play(isOut ? CourtActor.Idle : CourtActor.Fall, 0f);
                    actor.Hop(land, Vector3.forward, isOut ? 0.5f : 0.6f, isOut ? 0.8f : 1.3f);
                    effects.PlayOneShot(throwSound);
                    StartCoroutine(Land(actor, land, isOut ? 0.5f : 0.6f, isOut, i, money[i], health[i]));
                    yield return new WaitForSeconds(0.3f);
                }
                if (pass == 0 && escaped > 0 && escaped < people)
                {
                    yield return new WaitForSeconds(0.25f);
                    doorGlow.color = RedGlow;
                }
            }
            yield return new WaitForSeconds(0.55f);

            bool hasWon = escaped == 0, hasLost = escaped == people;
            CourtActor hunter = visitors[monsterSeat];
            hunter.gameObject.SetActive(true);
            hunter.PlaceAt(inDoor, Vector3.forward);
            hunter.SetEyes(EyesOf(hunter));
            hunter.Play(CourtActor.Idle, 0f);
            doorGlow.color = RedGlow;
            hunter.Hop(doorstep.position, Vector3.forward, 0.4f, 0.3f);
            effects.PlayOneShot(alertSound, hasLost ? 0.3f : 0.7f);
            yield return new WaitForSeconds(0.42f);
            hunter.Play(hasWon ? CourtActor.Victory : hasLost ? CourtActor.Fall : CourtActor.Balance);
            hud.ShowReward(monsterSeat, doorstep.position + Vector3.up * 1.75f, money[monsterSeat], health[monsterSeat]);
            effects.PlayOneShot(money[seat] > 0 ? escapeSound : failSound);
            yield return new WaitForSeconds(2.6f);

            // 등 뒤의 문이 저절로 닫힌다.
            yield return SwingFront(110f, 0f, 0.6f);
            effects.PlayOneShot(lockerSound);
            doorGlow.enabled = false;
            yield return new WaitForSeconds(0.8f);
        }

        private IEnumerator Land(CourtActor actor, Vector3 land, float seconds, bool isOut, int who, int money, int health)
        {
            yield return new WaitForSeconds(seconds);
            if (isOut) actor.Play(CourtActor.Victory);
            hud.ShowReward(who, land + Vector3.up * (isOut ? 1.65f : 1.1f), money, health);
            if (isOut) yield break;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                view.transform.position = endAt + Random.insideUnitSphere * (0.05f * (1f - t / 0.25f));
                yield return null;
            }
            view.transform.position = endAt;
        }

        private IEnumerator SwingFront(float from, float to, float seconds)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                SetLeaves(frontLeaves, Mathf.Lerp(from, to, t * t));
                yield return null;
            }
            SetLeaves(frontLeaves, to);
        }
    }
}
