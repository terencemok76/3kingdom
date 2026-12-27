using System.Collections.Generic;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class HudController
{
    private string StabilityTitle(StabilityForecast f)
    {
        var t = _localization!;
        var city = t.GetCityName(f.City);
        var risk = f.FoodGap > 0 ? (f.LoyaltyGap > 0 ? "民忠、官糧" : "官糧") : "民忠";
        return t.IsTraditionalChinese ? $"穩定民心 · {city} · {risk}預警" : $"Stability risk · {city}";
    }

    private string StabilityAdvice(StabilityForecast f)
    {
        bool zh = _localization!.IsTraditionalChinese;
        if (f.TooLate) return zh ? "剩餘月份已不足以完成連續達標要求。" : "Too few months remain to finish the streak.";
        var lines = new List<string>();
        if (f.RecruitLoss > 0) lines.Add(zh ? $"徵兵最多扣 {f.RecruitLoss} 民忠，以下按上限估算。" :
            $"Recruitment may cost up to {f.RecruitLoss} loyalty. Estimates assume the full loss.");
        if (f.QueuedGain > 0) lines.Add(zh ? $"已排程賑濟，結算時民忠 +{f.QueuedGain}。" :
            $"Relief queued for +{f.QueuedGain} loyalty at settlement.");
        if (f.AtRisk)
        {
            lines.Add(zh ? $"下次結算恐中斷連續進度（{f.Quest.Current}/{f.Quest.Goal}），剩 {f.Remaining} 個月。" :
                $"Streak at risk ({f.Quest.Current}/{f.Quest.Goal}). {f.Remaining} months left.");
            if (f.MustMaintain) lines.Add(zh ? "這次中斷就來不及重頭開始。" : "No time to restart if this check fails.");
        }
        else lines.Add(zh ? "按目前命令估算，民忠與官糧達標。" : "Current orders should meet both targets.");
        if (f.FoodGap > 0)
        {
            bool canBuy = f.City.HasMerchant && f.City.MerchantFoodStock > 0;
            lines.Add(zh ? $"官糧缺 {f.FoodGap}，賑濟無法補糧。" +
                (canBuy ? "可向商人買糧，或從他城調糧。" : "本城目前無糧可買，請從他城調糧。") + "請確認結算前能送達。" :
                $"Short {f.FoodGap} grain. Relief cannot refill stores. " +
                (canBuy ? "Buy grain or bring supplies in before settlement." : "No grain for sale. Bring supplies in before settlement."));
        }
        if (f.LoyaltyGap > 0)
        {
            lines.Add(zh ? $"預計民忠 {f.Loyalty}，尚缺 {f.LoyaltyGap}。" : $"Projected loyalty {f.Loyalty}, short by {f.LoyaltyGap}.");
            var (gold, food) = f.Relief();
            if (f.Used) lines.Add(zh ? "本月已賑濟，無法再下令。" : "Relief already used this month.");
            else if (!f.HasOfficer) lines.Add(zh ? "城內沒有可執行賑濟的武將。" : "No officer available for relief.");
            else
            {
                int gain = CommandResolver.ReliefGain(gold, food);
                if (gain > 0) lines.Add(zh ? $"民事 → 施政救濟　建議用金 {gold}、官糧 {food}，民忠 +{gain}。" :
                    $"Civil → Relief with {gold} gold and {food} food gives +{gain} loyalty.");
                if (gain < f.LoyaltyGap) lines.Add(zh ? "保留 500 官糧後，資源不足以補齊民忠。每 100 金或 1000 糧可增加 10 民忠。" :
                    "Keeping 500 food leaves too little for full relief. Each 100 gold or 1000 food adds 10 loyalty.");
            }
        }
        return string.Join("\n", lines);
    }
}
