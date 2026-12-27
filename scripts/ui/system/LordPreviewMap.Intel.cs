using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;
using ThreeKingdom.Data;
using Layer = ThreeKingdom.Core.CouncilIntel.Layer;
using Stock = ThreeKingdom.Core.CouncilIntel.Stock;
using Risk = ThreeKingdom.Core.CouncilIntel.Risk;

namespace ThreeKingdom.UI;

internal sealed partial class LordPreviewMap
{
    private sealed record Mark(string Tag, string Detail, Color Color);
    private readonly Dictionary<int, Mark> _marks = new();
    private CouncilSiege.Support[] _support = [];
    private int _defending;
    internal Layer IntelLayer { get; private set; }
    internal string LayerKey { get; private set; } = "";
    internal int SupportTarget => _defending;
    internal static string StockName(Stock stock, bool zh) => zh ? stock switch
    {
        Stock.Grain => "官糧", Stock.Gold => "金", Stock.Horses => "戰馬", Stock.Wood => "木材",
        Stock.Metal => "金屬", Stock.Stone => "石材", Stock.Parts => "零件", Stock.Siege => "攻城器械", _ => "糧車"
    } : stock.ToString();

    internal void SetIntel(Layer layer, Stock stock, FactionPolicy policy, bool secondary)
    {
        if (_world is not { } w || _text is not { } t) return;
        IntelLayer = layer;
        _marks.Clear();
        _support = [];
        _defending = 0;
        QueueRedraw();
        bool zh = t.IsTraditionalChinese;
        string L(string chinese, string english) => zh ? chinese : english;
        int objective = secondary && _secondary > 0 ? _secondary : _objective;
        string Unknown() => L("？", "?");
        LayerKey = "";
        if (layer == Layer.Realm) return;
        if (layer == Layer.Support)
        {
            if (objective == 0 || w.GetCity(objective) is not { } target)
            {
                LayerKey = L("先指定攻城目標", "Set a target first");
                return;
            }
            _defending = objective;
            _support = CouncilSiege.Reinforcements(w, _selected, target);
            int total = _support.Sum(s => s.Troops ?? 0), unseen = _support.Count(s => s.Troops == null);
            LayerKey = t.GetCityName(target) + L($"　估援 {total:N0} · 未明 {unseen}", $" · Est. {total:N0} · Unknown {unseen}");
            _marks[objective] = new(L("據點", "Target"), LayerKey, new("ff7455"));
            foreach (var source in _support)
            {
                string count = source.Troops?.ToString("N0") ?? Unknown();
                _marks[source.CityId] = new("+" + count, L("可能援軍 ", "Potential support ") + count + " → " +
                    t.GetCityName(target), source.Troops == null ? new("b7b5b1") : new("ffad40"));
            }
            return;
        }
        if (layer == Layer.Threat)
        {
            LayerKey = L("我城　紅 高 · 橙 戒備 · 灰 未明", "Red high · Amber guarded · Grey unknown");
            foreach (var city in w.Cities.Where(c => c.OwnerFactionId == _selected))
            {
                int excluded = city.Id == _focus ? objective : 0;
                var e = CouncilIntel.Threat(w, _selected, city, policy, excluded)!;
                var (tag, color) = e.Level switch
                {
                    Risk.High => (L("高危", "High"), "ff5c47"),
                    Risk.Guarded => (L("戒備", "Guard"), "ffb043"),
                    Risk.Unknown => (L("未明", "?"), "c5c4c2"),
                    Risk.Low => (L("低危", "Low"), "8ad899"),
                    _ => (L("內地", "Safe"), "69b8c5")
                };
                string text = tag + (excluded > 0 ? L(" · 出兵後留守 ", " · After sortie ") : L(" · 駐軍 ", " · Troops ")) +
                    $"{e.Remaining:N0}" + L($" · 已知最強鄰軍 {e.Strongest:N0} · 未明 {e.Unseen}", $" · Known peak {e.Strongest:N0} · Unknown {e.Unseen}");
                if (e.Borders.Length > 0) text += "\n" + string.Join(" · ", e.Borders.Select(x =>
                    t.GetCityName(w.GetCity(x)!) + " " + (w.CanFactionViewCity(_selected, x) ? w.GetCity(x)!.Troops.ToString("N0") : Unknown())));
                _marks[city.Id] = new(tag, text, new(color));
            }
            return;
        }
        bool supply = layer == Layer.Supply;
        var known = new Dictionary<int, (int Value, string Detail)>();
        foreach (var city in w.Cities)
        {
            if (supply && CouncilIntel.Inventory(w, _selected, city, stock) is int amount)
            {
                string info = StockName(stock, zh) + $" {amount:N0}";
                if (stock == Stock.Siege) info += L($" · 衝車 {city.RamCount} · 雲梯 {city.LadderCount} · 投石車 {city.CatapultCount}",
                    $" · Rams {city.RamCount} · Ladders {city.LadderCount} · Catapults {city.CatapultCount}");
                known[city.Id] = (amount, info);
            }
            else if (!supply && CouncilIntel.Military(w, _selected, city, policy, city.Id == _focus ? objective : 0) is { } strength)
            {
                string info = L($"駐軍 {strength.Troops:N0} · 城防 {strength.Defense}", $"Troops {strength.Troops:N0} · Defense {strength.Defense}");
                if (strength.Mobile is int mobile) info += L($" · 可調 {mobile:N0}", $" · Mobile {mobile:N0}");
                known[city.Id] = (strength.Troops, info);
            }
            else _marks[city.Id] = new(Unknown(), L("情報不足 ？", "Unknown ?"), new("999899"));
        }
        int peak = known.Values.Select(x => x.Value).DefaultIfEmpty().Max();
        LayerKey = (supply ? StockName(stock, zh) : L("駐軍", "Troops")) +
            L($" · 已知最高 {peak:N0}", $" · Known max {peak:N0}");
        foreach (var (id, entry) in known)
        {
            float ratio = entry.Value / (float)Math.Max(1, peak);
            _marks[id] = new(entry.Value.ToString("N0"), entry.Detail,
                new Color("4b5961").Lerp(new Color(supply ? "6af4be" : "ff9e42"), Mathf.Sqrt(ratio)));
        }
    }

    private void DrawSupport()
    {
        if (_world?.GetCity(_defending) is not { } target) return;
        foreach (var source in _support)
        {
            if (_world.GetCity(source.CityId) is not { } from) continue;
            var points = Array.ConvertAll(Road(from, target), AtlasPoint);
            if (points.Length >= 2)
                DrawDirection(points, true, source.Troops == null ? new Color("c3c2bd") : new Color("ffb33e"));
        }
    }
}
