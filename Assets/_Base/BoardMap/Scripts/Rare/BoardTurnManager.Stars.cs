using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    internal enum StarEvent : byte { Taco, Dance, Giant, Voltage, Sans, EmojiMeteor }

    internal static class StarTiming
    {
        public const float Reveal = 1.55f, Teaser = 2.8f, Sigma = 1.8f, SixSeven = 7f;
        public const float Rise = 3.6f, Travel = .32f, Disco = 30f, Burn = 20f;
        public const float MeteorIntro = 6.4f;
        // Taco rain and meteors clear themselves after a minute; every screen counts it on server time.
        public const float Weather = 60f;
        public static float Duration(StarEvent kind) => kind switch
        {
            StarEvent.Dance => Teaser + Disco,
            StarEvent.Sans => 7.5f,
            StarEvent.EmojiMeteor => MeteorIntro,
            StarEvent.Voltage => Teaser + Sigma + SixSeven + 1.25f,
            StarEvent.Giant => Rise + Travel + 1.8f,
            _ => 1.8f
        };
    }

    public sealed partial class BoardTurnManager
    {
        internal StarEventView StarView { get; set; }
        readonly System.Random starRandom = new System.Random();
        readonly List<StarEvent> availableEvents = new List<StarEvent>(6);
        readonly List<int> laserTargets = new List<int>();
        Action finishStar;
        ulong starActor;
        int starTicket;
        bool choosingStar, tacoActive, giantActive, sansActive, meteorsActive;
        double starUntil, nextLaser, tacoUntil, meteorsUntil;

        bool OfferStarCards(ulong actor, BoardPathNode tile, Action finish)
        {
            // BoardMapBuilder names the recessed gold star tiles Tile_NNN_Roulette.
            if (!tile.name.EndsWith("_Roulette", StringComparison.Ordinal)) return false;
            availableEvents.Clear();
            if (!tacoActive) availableEvents.Add(StarEvent.Taco);
            if (!giantActive) availableEvents.Add(StarEvent.Giant);
            if (!sansActive) availableEvents.Add(StarEvent.Sans);
            if (!meteorsActive) availableEvents.Add(StarEvent.EmojiMeteor);
            availableEvents.Add(StarEvent.Dance);
            availableEvents.Add(StarEvent.Voltage);
            finishStar = finish;
            starActor = actor;
            choosingStar = true;
            starUntil = NetworkManager.ServerTime.Time + 20;
            ShowStarCardsRpc(++starTicket, actor, SlotOf(actor));
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ShowStarCardsRpc(int ticket, ulong actor, int slot)
        {
            if (StarView) StarView.Offer(ticket, slot, NetworkManager.LocalClientId == actor);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        internal void PickStarRpc(int ticket, RpcParams rpc = default)
        {
            if (!choosingStar || ticket != starTicket ||
                Phase.Value != BoardTurnPhase.MiniGame || rpc.Receive.SenderClientId != starActor ||
                ActiveClientId.Value != starActor || NetworkManager.ServerTime.Time >= starUntil) return;
            ResolveStar();
        }

        void ResolveStar()
        {
            choosingStar = false;
            StarEvent kind = availableEvents[starRandom.Next(availableEvents.Count)];
            if (kind == StarEvent.Sans) sansActive = true;
            double start = NetworkManager.ServerTime.Time + StarTiming.Reveal;
            if (kind == StarEvent.EmojiMeteor) { meteorsActive = true; meteorsUntil = start + StarTiming.Weather; }
            starUntil = start + StarTiming.Duration(kind);
            if (kind == StarEvent.Taco) { tacoActive = true; tacoUntil = start + StarTiming.Weather; }
            if (kind == StarEvent.Giant)
            {
                nextLaser = start + StarTiming.Rise;
                if (!giantActive)
                {
                    giantActive = true;
                    BoardEraMap map = maps[MapIndex.Value];
                    Transform group = map.Group("Buildings");
                    if (group)
                        for (int i = 0; i < group.childCount; i++)
                            if (CanScorch(map, group.GetChild(i))) laserTargets.Add(i);
                }
            }
            RevealStarRpc(starTicket, kind, MapIndex.Value, start, starRandom.Next());
        }

        internal static bool CanScorch(BoardEraMap map, Transform building)
        {
            if (building.parent != map.Group("Buildings") || !building.gameObject.activeSelf ||
                building.name.StartsWith("Landmark_", StringComparison.Ordinal) ||
                !building.GetComponentInChildren<MeshRenderer>(true)) return false;
            for (int i = 0; i < map.Graph.Count; i++)
            {
                var mark = map.Graph[i].Landmark;
                if (mark && (mark.IsChildOf(building) || building.IsChildOf(mark))) return false;
            }
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void RevealStarRpc(int ticket, StarEvent kind, int map, double start, int seed)
        {
            if (StarView) StarView.Reveal(ticket, kind, maps[map], start, seed);
        }

        void TickStarEvents()
        {
            double now = NetworkManager.ServerTime.Time;
            if (now >= tacoUntil) tacoActive = false;
            if (now >= meteorsUntil) meteorsActive = false;
            if (finishStar != null)
            {
                if (ActiveClientId.Value != starActor || Phase.Value != BoardTurnPhase.MiniGame)
                {
                    choosingStar = false;
                    finishStar = null;
                    CloseStarRpc(starTicket);
                }
                else if (now >= starUntil)
                {
                    if (choosingStar) ResolveStar();
                    else
                    {
                        var finish = finishStar;
                        finishStar = null;
                        CloseStarRpc(starTicket);
                        finish();
                    }
                }
            }
            if (!giantActive || now < nextLaser || laserTargets.Count == 0 || rules?.Active == null ||
                Phase.Value == BoardTurnPhase.Waiting || Phase.Value == BoardTurnPhase.MapChange) return;
            var map = maps[MapIndex.Value];
            var origin = map.Graph[rules.Active.Tile].StandPoint.position;
            if (Phase.Value == BoardTurnPhase.Moving && StarView)
                origin = StarView.PawnPosition(SlotOf(rules.Active.ClientId), origin);
            int target = PickLaserTarget(map.Group("Buildings"), origin);
            if (target < 0) return;
            nextLaser = now + 30;
            LaserStarRpc(MapIndex.Value, target, now);
            laserTargets.Remove(target);
        }

        int PickLaserTarget(Transform buildings, Vector3 origin)
        {
            if (!buildings) return -1;
            // Rank on the ground plane so hills and tall roofs don't distort proximity.
            var nearby = new List<(int child, float distance)>(laserTargets.Count);
            foreach (int child in laserTargets)
            {
                if (child >= buildings.childCount) continue;
                var building = buildings.GetChild(child);
                if (!building.gameObject.activeSelf) continue;
                var delta = building.position - origin;
                nearby.Add((child, delta.x * delta.x + delta.z * delta.z));
            }
            if (nearby.Count == 0) return -1;
            nearby.Sort((a, b) => a.distance.CompareTo(b.distance));
            // Prefer a close hit, with occasional variation among immediate neighbours.
            int roll = starRandom.Next(100);
            int rank = roll < 60 ? 0 : roll < 88 ? 1 : 2;
            float limit = Mathf.Max(100f, nearby[0].distance * 2.25f);
            rank = Mathf.Min(rank, nearby.Count - 1);
            while (rank > 0 && nearby[rank].distance > limit) rank--;
            return nearby[rank].child;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void LaserStarRpc(int map, int child, double time)
        {
            if (StarView) StarView.FireAt(maps[map], child, time);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void CloseStarRpc(int ticket)
        {
            if (StarView) StarView.Close(ticket);
        }

        void ResetStarEvents()
        {
            finishStar = null;
            choosingStar = tacoActive = giantActive = sansActive = meteorsActive = false;
            laserTargets.Clear();
            if (StarView) StarView.ClearMap();
        }
    }
}
