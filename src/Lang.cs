using System.Collections.Generic;

namespace DarkFogTuner
{
    public enum Language { English, Chinese, Turkish }

    // The panel's own texts; the English text is the key. Names the game has for Dark Fog settings are the game's.
    public static class Lang
    {
        public static Language Current = Language.English;

        // English -> { Chinese, Turkish }
        static readonly Dictionary<string, string[]> texts = new Dictionary<string, string[]>
        {
            ["Dark Fog settings"] = new[] { "黑雾设置", "Karanlık Sis ayarları" },
            ["This save has no combat mode."] = new[] { "此存档未开启战斗模式。", "Bu kayıtta savaş modu yok." },
            ["Dummy"] = new[] { "活靶子", "Uysal" },
            ["Passive"] = new[] { "被动", "Pasif" },
            ["Torpid"] = new[] { "消极", "Durgun" },
            ["Normal"] = new[] { "正常", "Normal" },
            ["Sharp"] = new[] { "敏锐", "Saldırgan" },
            ["Rampage"] = new[] { "狂暴", "Çılgın" },
            ["Easy"] = new[] { "简单", "Kolay" },
            ["Hard"] = new[] { "困难", "Zor" },
            ["Extreme"] = new[] { "极限", "Aşırı" },
            ["Aggressiveness"] = new[] { "攻击性", "Saldırganlık" },
            ["Attack frequency"] = new[] { "攻击频率", "Saldırı sıklığı" },
            ["Fleet size"] = new[] { "舰队规模", "Filo büyüklüğü" },
            ["Fleet growth per wave"] = new[] { "每波舰队增长", "Dalga başına filo artışı" },
            ["Spread to other stars"] = new[] { "向其他恒星扩张", "Diğer yıldızlara yayılma" },
            ["Ground bases landing"] = new[] { "行星基地登陆", "Gezegen üssü inişi" },
            ["Ground bases per planet"] = new[] { "每颗行星的基地数", "Gezegen başına üs" },
            ["Build and replication speed"] = new[] { "建造与复制速度", "İnşa ve üretim hızı" },
            ["Power threat (ground bases)"] = new[] { "电力威胁（行星基地）", "Enerji tehdidi (üsler)" },
            ["Threat from combat"] = new[] { "战斗威胁", "Savaş tehdidi" },
            ["Experience from combat"] = new[] { "战斗经验", "Savaş deneyimi" },
            ["Unit capacity"] = new[] { "单位容量", "Birim kapasitesi" },
            ["Free unit production"] = new[] { "免费单位生产", "Bedava birim üretimi" },
            ["Enemy damage"] = new[] { "敌人伤害", "Düşman hasarı" },
            ["Enemy durability"] = new[] { "敌人耐久", "Düşman dayanıklılığı" },
            ["New hive level"] = new[] { "新巢穴等级", "Yeni kovan seviyesi" },
            ["New hive head start"] = new[] { "新巢穴初始生长", "Yeni kovan başlangıç gelişimi" },
            ["Threat level (all hives, bases)"] = new[] { "威胁度（所有巢穴和基地）", "Tehdit seviyesi (kovan, üs)" },
            ["Profile name"] = new[] { "方案名称", "Profil adı" },
            ["Save profile"] = new[] { "保存方案", "Profili kaydet" },
            ["Delete profile"] = new[] { "删除方案", "Profili sil" },
            ["Type a name for the profile first."] = new[] { "请先输入方案名称。", "Önce profil için bir ad yaz." },
            ["All {0} profiles are in use: delete one, or save under one of their names."] = new[] { "{0} 个方案都已占用：请删除一个，或用已有名称保存。", "{0} profilin hepsi dolu: birini sil ya da var olan bir adla kaydet." },
            ["Profile saved: {0}"] = new[] { "方案已保存：{0}", "Profil kaydedildi: {0}" },
            ["Click a profile, or type its name, to choose which one to delete."] = new[] { "请点击方案或输入其名称，以选择要删除的方案。", "Silinecek profili seçmek için ona tıkla ya da adını yaz." },
            ["Profile deleted: {0}"] = new[] { "方案已删除：{0}", "Profil silindi: {0}" },
            ["Difficulty {0}    Metadata ×{1}"] = new[] { "难度系数 {0}    元数据 ×{1}", "Zorluk {0}    Meta veri ×{1}" },
            ["Difficulty {0}    Metadata ×{1} (live ×{2})"] = new[] { "难度系数 {0}    元数据 ×{1}（当前 ×{2}）", "Zorluk {0}    Meta veri ×{1} (şu an ×{2})" },
            ["Applies when you release the mouse. Threat level fills every attack meter once; 100% starts attacks. Hive count and starting hives are fixed at new game."] = new[]
            {
                "松开鼠标后生效。威胁度会一次性填充所有攻击进度，100% 将开始攻击。巢穴数量和初始巢穴在新游戏时已固定。",
                "Fareyi bırakınca uygulanır. Tehdit seviyesi tüm saldırı göstergelerini bir kez doldurur, %100 saldırı başlatır. Kovan sayısı ve ilk kovanlar yeni oyunda belirlenir."
            },
            ["Dummy never fights back: attack and enemy damage settings do nothing."] = new[] { "活靶子从不还手：攻击和敌人伤害设置不起作用。", "Uysal hiç karşılık vermez: saldırı ve düşman hasarı ayarları etkisizdir." },
            ["Passive never starts raids: attack settings have no effect (still defends)."] = new[] { "被动不会主动进攻：攻击设置无效（仍会防御）。", "Pasif saldırı başlatmaz: saldırı ayarları etkisizdir (yine savunur)." },
            ["Ground bases landing 0: no new ground bases; bases already built stay."] = new[] { "行星基地登陆为 0：不再有新基地；已有基地保留。", "Gezegen üssü inişi 0: yeni üs kurulmaz, kurulmuş üsler kalır." },
            ["Bases only land in star systems with a hive: raise Spread to reach empty systems."] = new[] { "基地只会登陆有巢穴的恒星系：提高扩张才能到达空的恒星系。", "Üsler yalnız kovanı olan sistemlere iner: boş sistemler için yayılmayı artır." },
            ["Many landings need many relays: raise Build and replication speed too."] = new[] { "大量登陆需要大量中继站：请同时提高建造与复制速度。", "Çok iniş çok aktarma istasyonu ister: inşa ve üretim hızını da artır." },
            ["Spread 0: no new hives in other star systems."] = new[] { "扩张为 0：其他恒星系不再出现新巢穴。", "Yayılma 0: diğer yıldız sistemlerinde yeni kovan kurulmaz." },
            ["Bigger fleets need units: raise Unit capacity and Free unit production too."] = new[] { "更大的舰队需要单位：请同时提高单位容量和免费单位生产。", "Büyük filo birim ister: birim kapasitesini ve bedava üretimi de artır." },
            ["Very high unit capacity or production can lower the frame rate."] = new[] { "过高的单位容量或产量可能降低帧率。", "Çok yüksek birim kapasitesi ya da üretimi kare hızını düşürebilir." },
            ["New hive level only affects hives founded from now on."] = new[] { "新巢穴等级只影响今后建立的巢穴。", "Yeni kovan seviyesi yalnız bundan sonra kurulan kovanları etkiler." },
            ["New hive head start is only read at galaxy generation, not in-game."] = new[] { "新巢穴初始生长只在生成星区时读取，游戏中无效。", "Yeni kovan başlangıç gelişimi yalnız galaksi oluşurken okunur." },
        };

        public static string T(string english)
        {
            int idx = (int)Current - 1;
            return idx >= 0 && texts.TryGetValue(english, out var t) && idx < t.Length ? t[idx] : english;
        }

        public static string F(string english, params object[] args) => string.Format(System.Globalization.CultureInfo.InvariantCulture, T(english), args);

        public static IEnumerable<KeyValuePair<string, string[]>> All => texts;
    }
}
