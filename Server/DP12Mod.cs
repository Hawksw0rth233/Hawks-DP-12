using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;

namespace Hawks.DP12;

[Injectable(TypePriority = OnLoadOrder.Preload + 1)]
public class DP12Mod(CustomItemService customItems, TemplateTable templates, TradersTable traders,
    BotTable bots, ISptLogger<DP12Mod> logger) : IOnLoad
{
    const string Root = "6d1212000000000000000001", Feed = "6d1212000000000000000002";
    const string Fde = "6d1212000000000000000003";
    const string Host = "6259b864ebedf17603599e88", HostFeed = "625ff2ccb8c587128c1a01dd";
    const string Offer = "6d1212000000000000000011";
    const string Full = "6d1212000000000000000061", Door = "6d1212000000000000000062";
    const string ChokeDonor = "619d36da53b4d42ee724fae4";
    const string FullName = "Standard Manufacturing DP-12 Flush Mount Choke (Full .700)";
    const string DoorName = "Standard Manufacturing DP-12 Doorbuster Tactical Choke Pair";
    const int Price = 75000;
    const string Peacekeeper = "5935c25fb3acc3127c3d8cd9";
    const string Dollars = "5696686a4bdc2da3298b456a";

    static string Key(int n) => $"6d1212000000000000{n:D6}";

    static string PartDescription(int number, string lang, bool fde = false)
    {
        string Text(string en, string ch, string ja) => lang switch
        {
            "ch" => ch,
            "ja" or "jp" => ja,
            _ => en
        };
        if (number is >= 120 and <= 125)
        {
            int section = (number - 120) / 2;
            int count = 7 + 2 * section;
            string side = number % 2 == 0 ? Text("left", "左", "左") : Text("right", "右", "右");
            string position = section switch
            {
                0 => Text("front of the standard forend", "标准护木前段", "標準フォアエンド前部"),
                1 => Text("middle of the standard forend", "标准护木中段", "標準フォアエンド中央"),
                _ => Text("rear mounting point on the DP-12 itself", "DP-12 枪身后段", "DP-12本体後部")
            };
            string finish = fde ? Text("FDE", "沙色", "FDE") : Text("black", "黑色", "ブラック");
            return Text(
                $"A {finish} M-LOK rail section for the {position}, on the {side} side. Its {count} Picatinny slots let the shooter position a light or laser along the rail.",
                $"安装在{position}{side}侧的{finish} M-LOK 转接导轨。外侧设有 {count} 个皮卡汀尼槽位，供安装战术灯或激光指示器。",
                $"{position}の{side}側に取り付けるM-LOK対応のピカティニーレール。{count}スロットで、ライトやレーザーサイトの取り付けに使用する。カラーは{finish}。");
        }
        string body = number switch
        {
            100 => Text(
                "The factory pair of 12-gauge barrels for the DP-12. Each barrel sits above its own magazine tube. At 840 g, this is the lightest of the four assemblies.",
                "DP-12 原配的两根 12 铅径枪管水平并列，各自下方都有一根管式弹仓。整组重 840 克，是四款枪管中最轻的一款。",
                "DP-12純正の12ゲージ水平二連銃身。左右の銃身の下にそれぞれ管状弾倉を備える。重量は840gで、4種類の中で最も軽い。"),
            101 => Text(
                "The 6 Revolt adds 46 g to the front of the DP-12 over the factory barrels. The extra weight slightly softens recoil and improves accuracy at a small cost to handling.",
                "6 Revolt 并列枪管比原厂组件重 46 克。增加的重量集中在枪身前部，略微减轻后坐力并提高精度，操控稍显迟缓。",
                "純正品より46g重いDP-12用の6 Revolt水平二連銃身。先端が重くなる分、取り回しはやや劣るが、反動が軽くなり精度もわずかに向上する。"),
            102 => Text(
                "The FORGE TAC Gemini twin barrels offer better accuracy than the 6 Revolt with much the same handling and recoil. The pair weighs 894 g.",
                "FORGE TAC Gemini 双枪管组件重 894 克。操控和后坐表现与 6 Revolt 相近，射击精度略胜一筹。",
                "FORGE TAC製のGemini水平二連銃身。重量は894g。6 Revoltと同程度の取り回しと反動で、より高い精度を得られる。"),
            103 => Text(
                "At 899 g, the FORGE TAC Sentry is the heaviest barrel set for the DP-12. It offers the best accuracy and recoil control of the four, but takes more effort to bring on target.",
                "FORGE TAC Sentry 是四款组件中最重的一款，两根枪管合计 899 克。精度和后坐控制表现最好，举枪时也更费力。",
                "FORGE TAC製のSentry水平二連銃身。899gと4種類の中で最も重く、構えにくくなる一方、精度と反動制御に最も優れる。"),
            110 => Text(
                "The standard sliding forend for the DP-12. It accepts a foregrip underneath and has two M-LOK rail mounting points on each side, one at the front and one in the middle.",
                "DP-12 原厂泵动护木。底部可安装前握把，左右两侧的前段和中段各有一处 M-LOK 导轨安装位。",
                "DP-12純正の可動式フォアエンド。下面にフォアグリップを装着でき、左右両側の前部と中央にはM-LOKレール用の取り付け部がある。"),
            111 => Text(
                "The FTAC Ultralight trims 65 g from the standard forend, making the DP-12 quicker to handle at the expense of slightly more recoil. It retains the underside foregrip mount.",
                "FTAC Ultralight 比原厂护木轻 65 克，举枪更轻快，代价是后坐力略有增加。底部保留了前握把安装位。",
                "純正品より65g軽いFTAC Ultralight。反動はやや増すが、素早く構えられる。下面にはフォアグリップを装着可能。"),
            112 => Text(
                "The 320 g FSS R9-0 Bulldog is the heaviest DP-12 forend. It helps tame recoil during follow-up shots but slows handling. A foregrip can be fitted underneath.",
                "FSS R9-0 Bulldog 重 320 克，是四款护木中最重的一款。连续击发时更容易控制后坐力，但操控较为笨重。底部可加装前握把。",
                "重量320gのFSS R9-0 Bulldogは4種類の中で最も重い。取り回しは重くなるが、連射時の反動を抑えやすい。下面にフォアグリップを装着できる。"),
            113 => Text(
                "The FTAC Close Quarters weighs 246 g and accepts a foregrip underneath. It improves handling over the factory forend while taking a little of the kick out of the DP-12.",
                "FTAC Close Quarters 泵动护木重 246 克，底部可安装前握把。与原厂护木相比，操控更灵活，后坐力也略有降低。",
                "重量246gのFTAC Close Quarters。純正品より取り回しが良く、反動もわずかに軽減する。下面にフォアグリップを装着できる。"),
            61 => Text(
                "A matched pair of Standard Manufacturing Full .700 chokes. They sit flush with the muzzles of the DP-12 and give both barrels a tighter shot pattern.",
                "Standard Manufacturing 为 DP-12 配套生产的两枚 .700 英寸全缩喉缩。装好后端面与枪口齐平，可收紧左右两管的霰弹散布。",
                "Standard Manufacturing製のDP-12用フルチョーク（.700インチ）2本組。装着すると銃口と面一になり、左右両方の銃身で散弾の広がりを抑える。"),
            62 => Text(
                "Standard Manufacturing’s Doorbuster set fits both DP-12 barrels. The toothed tips project beyond the muzzles. The pair reduces recoil slightly but adds 150 g at the front.",
                "Standard Manufacturing Doorbuster 战术喉缩套装，左右枪管各装一枚，齿状前端伸出枪口。可略微减轻后坐力，同时为枪身前端增加 150 克重量。",
                "DP-12の左右の銃身に装着するStandard Manufacturing製Doorbusterチョークのセット。鋸歯状の先端が銃口から突き出す。反動をやや軽減するが、銃の前部が150g重くなる。"),
            _ => throw new ArgumentOutOfRangeException(nameof(number))
        };
        if (number is < 110 or > 113) return body;
        return body + (fde ? Text(" Flat dark earth finish.", "沙色款。", "カラーはFDE。")
                           : Text(" Black finish.", "黑色款。", "カラーはブラック。"));
    }

    sealed record Part(int Number, string File, string Label, int Price, double Kg, int Ergo = 0, int Recoil = 0, int Accuracy = 0);

    void AddHardware(List<Slot> slots)
    {
        const string barrel = "6259c2c1d714855d182bad85";
        const string guard = "6259c4347d6aab70bc23a190";
        const string mount = "5b7be47f5acfc400170e2dd2";
        const string tubeSlot = "mod_barrel_000", slideSlot = "mod_handguard_000";
        var shop = traders.GetTrader("54cb50c76803fa8b248b4571")!.Assort;
        Slot Socket(string owner, string name, int number, string donor, string source, params int[] allowed)
        {
            var slot = Rail(source, donor, 1);
            if (allowed.Length != 0)
                foreach (var f in slot.Properties!.Filters!) f.Filter = [.. allowed.Select(n => new SPTarkov.Server.Core.Models.Common.MongoId(Key(n)))];
            slot.Id = Key(number);
            slot.Parent = owner;
            slot.Name = name;
            slot.Required = name == tubeSlot || name == slideSlot;
            return slot;
        }
        Slot Mount(string owner, int index) => Socket(owner, $"mod_mount_{index:D3}", (owner == Key(510) ? 700 : 300) + index, Host, "mod_mount", 120 + index, 520 + index);
        var parts = new List<Part> {
            new(100,"barrel_dp12_std","Standard",14500,.84),
            new(101,"barrel_dp12_revolt","6 Revolt",18200,.886,-1,-1,1),
            new(102,"barrel_dp12_gemini","FORGE TAC Gemini",19600,.894,-1,-1,2),
            new(103,"barrel_dp12_sentry","FORGE TAC Sentry",21300,.899,-2,-2,3),
            new(110,"handguard_dp12_std","Standard",6200,.26),
            new(111,"handguard_dp12_light","FTAC Ultralight",10200,.195,4,1),
            new(112,"handguard_dp12_stable","FSS R9-0 Bulldog",11700,.32,-2,-3),
            new(113,"handguard_dp12_tactical","FTAC Close Quarters",11300,.246,2,-1)
        };
        string[] regions = ["front", "middle", "rear"];
        string[] zh = ["前段", "中段", "后段"];
        string[] ja = ["前部", "中央", "後部"];
        for (int i = 0; i < 6; i++)
        {
            var side = i % 2 == 0 ? "left" : "right";
            parts.Add(new(120 + i, $"mount_dp12_{regions[i / 2]}_{side}", $"M-LOK {7 + i / 2 * 2} {(i % 2 == 0 ? "L" : "R")}", 2300 + i / 2 * 500, .042 + i / 2 * .011));
        }
        foreach (var p in parts)
            foreach (var finish in p.Number < 110 ? new[] { 0 } : new[] { 0, 400 })
            {
                var id = Key(p.Number + finish);
                var file = p.File + (finish == 0 ? "" : "_fde");
                var donor = p.Number < 110 ? barrel : p.Number < 120 ? guard : mount;
                var i = p.Number - 120;
                var dir = i % 2 == 0 ? "左" : "右";
                var label = p.Label == "Standard" ? "标准型" : p.Label;
                var jp = p.Label == "Standard" ? "標準型" : p.Label;
                var locales = new Dictionary<string, LocaleDetails>();
                void Text(string code, string title)
                {
                    var tint = donor == barrel ? "" : finish == 0 ? code switch { "ch" => "（黑色）", "ja" => "（ブラック）", _ => " (Black)" }
                        : code == "ch" ? "（沙色）" : " (FDE)";
                    locales[code] = new() { Name = "DP-12 " + title + tint, ShortName = p.Label + (finish == 0 ? "" : " FDE"), Description = PartDescription(p.Number, code, finish != 0) };
                }
                if (donor == barrel)
                {
                    Text("en", p.Label + " twin barrel assembly (12ga)");
                    Text("ch", label + " 12 铅径双枪管组件");
                    Text("ja", jp + " 12ゲージ並列銃身");
                }
                else if (donor == guard)
                {
                    Text("en", p.Label + " sliding forend");
                    Text("ch", label + " 泵动护木");
                    Text("ja", jp + " フォアエンド");
                }
                else
                {
                    Text("en", p.Label + " Picatinny rail (" + regions[i / 2] + ")");
                    Text("ch", dir + zh[i / 2] + " M-LOK " + (7 + i / 2 * 2) + " 槽皮卡汀尼导轨");
                    Text("ja", dir + ja[i / 2] + " M-LOK " + (7 + i / 2 * 2) + " スロットレール");
                }
                locales["jp"] = locales["ja"];
                var result = customItems.CreateItemFromClone(new()
                {
                    ItemTplToClone = donor,
                    NewId = id,
                    NewItemName = file,
                    ParentId = templates.Items[donor].Parent,
                    HandbookParentId = templates.Handbook.Items.First(x => x.Id == donor).ParentId,
                    HandbookPriceRoubles = p.Price,
                    FleaPriceRoubles = p.Price,
                    Locales = locales
                });
                if (!result.Success) throw new InvalidOperationException(string.Join("; ", result.Errors));
                var props = templates.Items[id].Properties!;
                props.Prefab = new() { Path = $"assets/weapons/hawksdp12/{file}.bundle", Rcid = "" };
                props.Weight = p.Kg; props.Recoil = p.Recoil; props.Ergonomics = p.Ergo; props.Accuracy = p.Accuracy;
                props.ExtraSizeLeft = 0; props.Velocity = 0; props.HeatFactor = 1; props.DurabilityBurnModificator = 1;
                props.Slots = [];
                if (donor == barrel)
                {
                    props.CenterOfImpact = templates.Items[Root].Properties!.CenterOfImpact;
                    props.ShotgunDispersion = 1;
                    props.Slots = [Socket(id, "mod_muzzle", 600 + p.Number - 100, "612368f58b401f4f51239b33", "mod_muzzle", 61, 62)];
                }
                if (donor == guard)
                {
                    var grip = Socket(id, "mod_foregrip", 340 + p.Number + finish, "5b7be4895acfc400170e2dd5", "mod_foregrip");
                    props.Slots = p.Number == 110 ? [grip, .. Enumerable.Range(0, 4).Select(j => Mount(id, j))] : [grip];
                }
                if (donor == mount)
                {
                    props.Slots = [Socket(id, "mod_tactical", 320 + i + finish, mount, "mod_tactical")];
                }
                var offer = Key(p.Number + 100 + finish);
                shop.Items.Add(new Item
                {
                    Id = offer,
                    Template = id,
                    ParentId = "hideout",
                    SlotId = "hideout",
                    Upd = new() { UnlimitedCount = true, StackObjectsCount = 999999 }
                });
                shop.BarterScheme[offer] = [[new() { Template = "5449016a4bdc2d6f028b456f", Count = p.Price }]];
                shop.LoyalLevelItems[offer] = 1;
            }
        slots.Add(Socket(Root, tubeSlot, 310, Host, "mod_barrel", 100, 101, 102, 103));
        slots.Add(Socket(Root, slideSlot, 311, Host, "mod_handguard", 110, 111, 112, 113, 510, 511, 512, 513));
        slots.Add(Mount(Root, 4));
        slots.Add(Mount(Root, 5));
        var guns = traders.GetTrader(Peacekeeper)!.Assort;
        guns.Items.Add(new Item { Id = Key(13), Template = Key(100), ParentId = Offer, SlotId = tubeSlot });
        guns.Items.Add(new Item { Id = Key(14), Template = Key(110), ParentId = Offer, SlotId = slideSlot });
    }

    Slot Rail(string name, string source, int index)
    {
        var original = templates.Items[source].Properties!.Slots!.Single(x => x.Name == name);
        var filters = original.Properties!.Filters!.Select(rule =>
        {
            var copy = rule with { Filter = [.. rule.Filter!] };
            return copy;
        }).ToList();
        return original with
        {
            Parent = Root,
            Id = "6d121200000000000000004" + index,
            Required = false,
            Properties = original.Properties with { Filters = filters }
        };
    }

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        Register(HostFeed, Feed, 5000);
        Register(Host, Root, Price);
        var props = templates.Items[Root].Properties!;
        var baseline = templates.Items[Host].Properties!;
        // Disable heat-induced stoppages and permanent overheat wear only on this template.
        props.AllowOverheat = false;
        props.HeatFactorByShot = 0;
        props.CoolFactorGun = baseline.CoolFactorGun * 2;
        var slot = props.Slots!.Single(s => s.Name == "mod_magazine");
        slot.Parent = Root;
        slot.Required = true;
        foreach (var rule in slot.Properties!.Filters!) rule.Filter = [Feed];
        var slots = new List<Slot> { slot };
        props.FoldedSlot = "";

        slots.Add(Rail("mod_sight_front", "6895bd19d55f0ebf6a0c0306", 2));
        slots.Add(Rail("mod_sight_rear", "55d355e64bdc2d962f8b4569", 3));
        slots.Add(Rail("mod_scope", "55d355e64bdc2d962f8b4569", 4));
        slots.Add(Rail("mod_tactical", "653ece125a1690d9d90491e8", 5));

        props.Slots = slots;

        props.Height = 2;
        props.Prefab = new() { Path = "assets/weapons/hawksdp12/weapon_hawks_dp12_container.bundle", Rcid = "" };
        var primary = templates.Items["55d7217a4bdc2d86028b456d"].Properties!.Slots!
            .Where(s => s.Name is "FirstPrimaryWeapon" or "SecondPrimaryWeapon").ToList();
        if (primary.Count != 2) throw new InvalidOperationException("Missing primary inventory slots");
        foreach (var primarySlot in primary)
            foreach (var rule in primarySlot.Properties!.Filters!) rule.Filter!.Add(Root);
        props.DefMagType = Feed;
        // 9.5 lb including empty magazine.
        templates.Items[Feed].Properties!.Weight = 0.085;
        props.Weight = 3.124;
        props.RecoilForceUp = 103;
        props.RecoilForceBack = 182; // round(595 * 103 / 336)
        // EFT reads this as int. Cycle applies the fractional cone at shot time.
        props.ShotgunDispersion = 1;
        props.Width = 5;
        props.WeapFireType = ["semiauto"];
        var originalChamber = props.Chambers!.Single();
        props.Chambers = [
            originalChamber with { Parent = Root, Id = "6d1212000000000000000051" },
            originalChamber with { Parent = Root, Id = "6d1212000000000000000052", Name = "patron_in_weapon_001" }
        ];
        templates.Items[Feed].Properties!.Prefab = new() { Path = "assets/weapons/hawksdp12/mag_hawks_dp12.bundle", Rcid = "" };
        var stack = templates.Items[Feed].Properties!.Cartridges!.Single();
        stack.Parent = Feed;
        stack.MaxCount = 14;
        var shop = traders.GetTrader("54cb50c76803fa8b248b4571")!.Assort;
        var guns = traders.GetTrader(Peacekeeper)!.Assort;
        var rate = templates.Handbook.Items.First(entry => entry.Id == Dollars).Price;
        if (rate is not > 0) throw new InvalidOperationException("Invalid USD handbook rate");
        var usdPrice = Math.Round(Price / rate.Value, MidpointRounding.AwayFromZero);
        guns.Items.Add(new Item
        {
            Id = Offer,
            Template = Root,
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new() { FireMode = new() { FireMode = "semiauto" }, UnlimitedCount = true, StackObjectsCount = 999999 }
        });
        guns.Items.Add(new Item
        {
            Id = "6d1212000000000000000012",
            Template = Feed,
            ParentId = Offer,
            SlotId = "mod_magazine"
        });
        guns.BarterScheme[Offer] = [[new() { Template = Dollars, Count = usdPrice }]];
        guns.LoyalLevelItems[Offer] = 1;
        void AddPair(string id, string offer, string file, string title, string label,
            string zh, string ja, int price, double weight, int accuracy, int recoil, int ergo)
        {
            var locales = new Dictionary<string, LocaleDetails>();
            void AddText(string lang, string suffix)
            {
                var name = title + " " + suffix;
                locales[lang] = new() { Name = name, ShortName = label, Description = PartDescription(id == Full ? 61 : 62, lang) };
            }
            AddText("en", id == Full ? "12ga (pair)" : "12ga");
            AddText("ch", zh + "（双管套装）");
            AddText("ja", ja + "（2本組）");
            locales["jp"] = locales["ja"];
            var result = customItems.CreateItemFromClone(new()
            {
                ItemTplToClone = ChokeDonor,
                NewId = id,
                NewItemName = file,
                ParentId = templates.Items[ChokeDonor].Parent,
                HandbookParentId = templates.Handbook.Items.First(x => x.Id == ChokeDonor).ParentId,
                HandbookPriceRoubles = price,
                FleaPriceRoubles = price,
                Locales = locales
            });
            if (!result.Success) throw new InvalidOperationException(string.Join("; ", result.Errors));
            var part = templates.Items[id].Properties!;
            part.Prefab = new() { Path = $"assets/weapons/hawksdp12/{file}.bundle", Rcid = "" };
            part.Weight = weight;
            part.Accuracy = accuracy;
            part.Recoil = recoil;
            part.Ergonomics = ergo;
            part.HeatFactor = 1;
            part.DurabilityBurnModificator = 1;
            shop.Items.Add(new Item
            {
                Id = offer,
                Template = id,
                ParentId = "hideout",
                SlotId = "hideout",
                Upd = new() { UnlimitedCount = true, StackObjectsCount = 999999 }
            });
            shop.BarterScheme[offer] = [[new() { Template = "5449016a4bdc2d6f028b456f", Count = price }]];
            shop.LoyalLevelItems[offer] = 1;
        }
        AddPair(Full, "6d1212000000000000000071", "muzzle_dp12_full", FullName,
            "Full .700", "全缩喉缩", "フルチョーク", 6500, 0.060, 12, 0, 0);
        AddPair(Door, "6d1212000000000000000072", "muzzle_dp12_doorbuster", DoorName,
            "Doorbuster", "战术破门喉缩", "ブリーチングチョーク", 12000, 0.150, 3, -2, -2);
        AddHardware(slots);
        props.Slots = slots;
        Register(Root, Fde, Price);
        var tan = templates.Items[Fde].Properties!;
        tan.Prefab = new() { Path = "assets/weapons/hawksdp12/weapon_hawks_dp12_fde_container.bundle", Rcid = "" };
        tan.Slots = [.. slots.Select((slot, i) => slot with { Id = Key(900 + i), Parent = Fde })];
        tan.Chambers = [.. props.Chambers!.Select((slot, i) => slot with { Id = Key(920 + i), Parent = Fde })];
        foreach (var primarySlot in primary)
            foreach (var rule in primarySlot.Properties!.Filters!) rule.Filter!.Add(Fde);
        foreach (var child in guns.Items.Where(i => i.Id == Offer || i.ParentId == Offer).ToArray())
        {
            var root = child.Id == Offer;
            guns.Items.Add(child with
            {
                Id = root ? Key(21) : child.SlotId == "mod_magazine" ? Key(22) : child.SlotId == "mod_barrel_000" ? Key(23) : Key(24),
                ParentId = root ? "hideout" : Key(21),
                Template = root ? Fde : child.SlotId == "mod_handguard_000" ? Key(510) : child.Template
            });
        }
        guns.BarterScheme[Key(21)] = [[new() { Template = Dollars, Count = usdPrice }]];
        guns.LoyalLevelItems[Key(21)] = 1;
        int pools = 0;
        foreach (var bot in bots.Types.Values)
        {
            var inv = bot?.BotInventory;
            if (inv?.Equipment == null || inv.Mods == null) continue;
            foreach (var pool in inv.Equipment.Values)
                if (pool.TryGetValue(Host, out var weight)) { pool[Root] = weight; pool[Fde] = weight; pools++; }
            inv.Mods[Root] = new() { ["mod_magazine"] = [Feed], ["mod_barrel_000"] = [Key(100)], ["mod_handguard_000"] = [Key(110)] };
            inv.Mods[Fde] = new() { ["mod_magazine"] = [Feed], ["mod_barrel_000"] = [Key(100)], ["mod_handguard_000"] = [Key(510)] };
            if (inv.Mods.TryGetValue(HostFeed, out var feed)) inv.Mods[Feed] = feed;
        }
        if (templates.Items[HostFeed].Properties!.Cartridges!.Single().MaxCount != 5 ||
            templates.Items[Host].Properties!.Slots!.Count() < 2)
            throw new InvalidOperationException("DP-12 clone isolation failed");
        if (primary.Any(s => !s.Properties!.Filters!.Any(r => r.Filter!.Contains(Root))) ||
            props.Slots.Count() != 9 || guns.Items.Count(i => i.ParentId == Offer) != 3 ||
            guns.Items.Count(i => i.ParentId == Key(21)) != 3)
            throw new InvalidOperationException("DP12 control setup failed");
        logger.Success($"[Hawks DP12] Registered {Root}, V2 hardware, {stack.MaxCount} + 2, Peacekeeper LL1, {usdPrice} USD, bot pools {pools}");
        return Task.CompletedTask;
    }

    void Register(string donor, string id, int price)
    {
        var handbook = templates.Handbook.Items.First(x => x.Id == donor);
        var locales = new Dictionary<string, LocaleDetails>();
        void Localize(string lang, string title, string feed)
        {
            var name = id == Feed ? feed : title + (id == Fde ? (lang == "ch" ? "（沙色）" : " (FDE)") : lang switch { "ch" => "（黑色）", "ja" => "（ブラック）", _ => " (Black)" });
            locales[lang] = new()
            {
                Name = name,
                ShortName = id == Fde ? "DP-12 FDE" : id == Root ? "DP-12" : "DP-12 14",
                Description = (lang, id != Feed) switch
                {
                    ("ch", true) => "美国 Standard Manufacturing 公司生产的 DP-12 将两支并列的 12 铅径枪管装进了一副无托机匣。两根管式弹仓各自为对应的枪膛供弹。扣动一次扳机只击发一发，第二发无需拉动护木即可打出。随后往复一次护木，两枚弹壳便从下方抛出，两侧枪膛也随之重新装填。",
                    ("ja" or "jp", true) => "米国のStandard Manufacturing社が製造するブルパップ式の水平二連散弾銃。左右の12ゲージ銃身には、それぞれ専用の管状弾倉が備わる。引き金は一つで、二度続けて引けばポンプ操作を挟まずに二発撃てる。射撃後にフォアエンドを一往復させると、二つの空薬莢が下に排出され、左右の薬室に次弾が送り込まれる。",
                    (_, true) => "Built in Connecticut by Standard Manufacturing, the DP-12 pairs two side-by-side 12-gauge barrels with a bullpup action. Each barrel feeds from its own magazine tube. A single trigger fires one barrel per pull, allowing a quick follow-up shot before the shooter has to work the slide. One stroke ejects both hulls through the bottom of the receiver and reloads both chambers.",
                    ("ch", false) => "DP-12 的两根并列管式弹仓，每管可装 7 发 12/70 霰弹。左右枪膛各可另装一发。",
                    ("ja" or "jp", false) => "DP-12用の左右一対の管状弾倉。12/70弾を各7発収納し、左右の薬室にさらに1発ずつ装填できる。",
                    _ => "A pair of magazine tubes for the DP-12. Each holds seven 12/70 shells, with room for one more in each chamber."
                }
            };
        }
        Localize("en", "Standard Manufacturing DP-12 12ga shotgun", "DP-12 internal magazine");
        Localize("ch", "Standard Manufacturing DP-12 12铅径霰弹枪", "DP-12 内置弹仓");
        Localize("ja", "Standard Manufacturing DP-12 12ゲージショットガン", "DP-12 内蔵マガジン");
        locales["jp"] = locales["ja"];
        var result = customItems.CreateItemFromClone(new()
        {
            ItemTplToClone = donor,
            NewId = id,
            NewItemName = id == Fde ? "hawks_dp12_fde" : id == Root ? "hawks_dp12" : "hawks_dp12_feed",
            ParentId = templates.Items[donor].Parent,
            HandbookParentId = handbook.ParentId,
            HandbookPriceRoubles = price,
            FleaPriceRoubles = price,
            Locales = locales
        });
        if (!result.Success) throw new InvalidOperationException(string.Join("; ", result.Errors));
    }

    internal static void MigrateGrip(IEnumerable<Item> items)
    {
        var list = items.ToList();
        foreach (var gun in list.Where(i => i.Template == Root || i.Template == Fde))
        {
            var barrel = list.FirstOrDefault(i => i.ParentId == gun.Id.ToString() && i.SlotId == "mod_barrel_000"
                && Enumerable.Range(100, 4).Any(n => i.Template == Key(n)));
            if (barrel != null && !list.Any(i => i.ParentId == barrel.Id.ToString() && i.SlotId == "mod_muzzle"))
            {
                var muzzle = list.FirstOrDefault(i => i.ParentId == gun.Id.ToString() && i.SlotId == "mod_muzzle"
                    && (i.Template == Full || i.Template == Door));
                if (muzzle != null) muzzle.ParentId = barrel.Id;
            }
            var guard = list.FirstOrDefault(i => i.ParentId == gun.Id.ToString() && i.SlotId == "mod_handguard_000"
                && Enumerable.Range(110, 4).Any(n => i.Template == Key(n) || i.Template == Key(n + 400)));
            if (guard == null || list.Any(i => i.ParentId == guard.Id.ToString() && i.SlotId == "mod_foregrip")) continue;
            var grip = list.FirstOrDefault(i => i.ParentId == gun.Id.ToString() && i.SlotId == "mod_foregrip");
            if (grip != null) grip.ParentId = guard.Id;
        }
    }
}

[Injectable(TypePriority = OnLoadOrder.PostLoad)]
public sealed class GripMigration(SPTarkov.Server.Core.Servers.SaveServer saves) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        foreach (var (_, profile) in saves.GetProfiles())
            if (profile.CharacterData?.PmcData?.Inventory?.Items is { } items)
                DP12Mod.MigrateGrip(items);
        return Task.CompletedTask;
    }
}
