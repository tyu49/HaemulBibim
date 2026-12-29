using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class KHGLandingPreview
{
    [Serializable]
    public sealed class ShopItem
    {
        public string Id;
        public string Name;
        [Min(0)] public int Price;
        [Min(0)] public int SettlementValue;
        public Sprite Image;
        public string Description;
    }

    [SerializeField] ShopItem[] shopItems = Array.Empty<ShopItem>();
    [SerializeField] ShopItem[] clubGifts = Array.Empty<ShopItem>();
    [SerializeField, Min(1)] int bagCapacity = 5;
    readonly Dictionary<ulong, List<ShopItem>> inventory = new();

    List<ShopItem> Bag(ulong actor)
    {
        if (!inventory.TryGetValue(actor, out var bag)) inventory[actor] = bag = new List<ShopItem>();
        return bag;
    }

    void OpenShop(ulong actor)
    {
        if (shopItems.Length == 0)
        {
            ShowInformation(actor, "백화점", "아이템 판매 목록을 준비하고 있습니다.");
            return;
        }
        var available = new List<ShopItem>();
        var labels = new List<string>();
        foreach (var item in shopItems)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) continue;
            available.Add(item);
            labels.Add($"{item.Name} · {item.Price}만 원 · {item.Description}");
        }
        labels.Add("나가기");
        OfferDecision(actor, "백화점", $"현금 {status.GetMoney(actor)}만 원 · 가방 {Bag(actor).Count}/{bagCapacity}",
            labels.ToArray(), index =>
            {
                if (index >= available.Count) return;
                var item = available[index];
                if (status.GetMoney(actor) < item.Price)
                { ShowInformation(actor, "백화점", "잔액이 부족합니다."); return; }
                if (Bag(actor).Count >= bagCapacity)
                { ShowInformation(actor, "백화점", "가방이 가득 찼습니다."); return; }
                status.AddMoney(actor, -item.Price);
                Bag(actor).Add(item);
                ShowInformation(actor, "백화점", $"{item.Name}을 구매했습니다. {item.Price}만 원 지출");
            }, labels.Count - 1);
    }

    void OpenClub(ulong actor)
    {
        var available = new List<ShopItem>();
        foreach (var gift in clubGifts)
            if (gift != null && !string.IsNullOrEmpty(gift.Id)) available.Add(gift);
        if (available.Count == 0)
        { ShowInformation(actor, "동호회", "아이템 선물 목록을 준비하고 있습니다."); return; }
        var item = available[UnityEngine.Random.Range(0, available.Count)];
        var bag = Bag(actor);
        if (bag.Count < bagCapacity)
        {
            bag.Add(item);
            ShowInformation(actor, "동호회", $"{item.Name}을 선물로 받았습니다.");
            return;
        }
        var options = new List<string>();
        foreach (var existing in bag) options.Add(existing.Name + " 대신 받기");
        options.Add("선물 받지 않기");
        OfferDecision(actor, "동호회", "가방이 가득 찼습니다. 교체할 아이템을 고르세요.",
            options.ToArray(), index =>
            {
                if (index >= bag.Count) return;
                bag[index] = item;
                ShowInformation(actor, "동호회", $"{item.Name}을 선물로 받았습니다.");
            }, options.Count - 1);
    }

    void OpenSchool(ulong actor, int map, int tile)
    {
        OfferDecision(actor, "학교", "수업 또는 진로 선택을 진행하세요.",
            new[] { "교과 과정 · 무작위 능력치 +2", "성인 · 대학 또는 사회 진출", "계속하기" },
            index =>
            {
                if (index == 1) { OpenAdult(actor); return; }
                if (index != 0) return;
                if (!schoolVisits.Add((actor, map, tile)))
                { ShowInformation(actor, "학교", "이 학교의 교과 과정은 이미 마쳤습니다."); return; }
                var type = StatTypes[UnityEngine.Random.Range(0, StatTypes.Length)];
                ShowInformation(actor, "학교", ChangeStat(actor, type, 2));
            }, 2);
    }

    Texture2D DecisionArtwork(string title)
    {
        string facilityName = title == "법정" ? "법원" : title;
        var image = LoadFacilityArtwork(facilityName);
        if (image) return image;
        string fixedFile = title switch
        {
            "성인" => "03_성인",
            "취업" => "04_취업 경쟁",
            "학교" => "02_교과 과정",
            _ => null
        };
        if (fixedFile != null) return Resources.Load<Texture2D>("KHGFixedEvents/" + fixedFile);
        foreach (var card in randomEvents)
            if (card && card.EventName == title && card.EventImage) return card.EventImage.texture;
        return null;
    }
}

