using UnityEditor;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;

/// <summary>
/// The hub's text, in the four languages the game ships: the "Meta" string table (Assets/Localization/Meta*).
/// Tools > Lobby > Write Meta Strings creates or updates it. Edit the lines here, or in the Localization Tables window
/// after (re-running this would overwrite edits made there).
/// </summary>
public static class MetaLocalization
{
    // key, en, de, ja, zh-Hans
    private static readonly string[][] Lines =
    {
        new[] { "Meta_Codex_Title", "The Codex", "Der Kodex", "写本", "典籍" },
        new[] { "Meta_Codex_Sub", "Ink a page, and it stays written.", "Was mit Tinte geschrieben ist, bleibt.", "インクで記した頁は消えない。", "以墨书写之页，永不褪去。" },
        new[] { "Meta_Codex_Inscribe", "Inscribe", "Einschreiben", "書き記す", "书写" },
        new[] { "Meta_Codex_Complete", "Complete", "Vollendet", "完成", "已完成" },
        new[] { "Meta_Codex_NowNext", "Now: {0}\nNext: {1}", "Jetzt: {0}\nNächster Rang: {1}", "現在：{0}\n次：{1}", "当前：{0}\n下一级：{1}" },
        new[] { "Meta_Codex_Maxed", "Fully inscribed: {0}", "Ganz eingeschrieben: {0}", "最大：{0}", "已写满：{0}" },
        new[] { "Meta_Rank", "Rank {0} of {1}", "Rang {0} von {1}", "ランク {0}/{1}", "等级 {0}/{1}" },
        new[] { "Meta_Held", "Soul Ink held: {0}", "Seelentinte: {0}", "所持ソウルインク：{0}", "持有魂墨：{0}" },

        new[] { "Meta_vitality_Name", "Vitality", "Lebenskraft", "活力", "活力" },
        new[] { "Meta_vitality_Desc", "The knight begins every run with more health.", "Der Ritter beginnt jeden Lauf mit mehr Leben.", "騎士は毎回より多くの体力で挑む。", "骑士每次出发都拥有更多生命。" },
        new[] { "Meta_ferocity_Name", "Ferocity", "Wildheit", "獰猛", "凶猛" },
        new[] { "Meta_ferocity_Desc", "Every blow, fist or arrow, strikes harder.", "Jeder Schlag, ob Faust oder Pfeil, trifft härter.", "拳も矢も、すべての一撃が重くなる。", "无论拳头还是箭矢，每一击都更沉重。" },
        new[] { "Meta_endurance_Name", "Endurance", "Ausdauer", "持久", "耐力" },
        new[] { "Meta_endurance_Desc", "More stamina to run, roll and fight.", "Mehr Ausdauer zum Laufen, Rollen und Kämpfen.", "走り、転がり、戦うためのスタミナが増える。", "更多耐力，用于奔跑、翻滚与战斗。" },
        new[] { "Meta_wellspring_Name", "Wellspring", "Urquell", "湧泉", "源泉" },
        new[] { "Meta_wellspring_Desc", "A deeper well of mana for skills.", "Ein tieferer Manabrunnen für Fertigkeiten.", "スキルのためのマナが増える。", "更深的法力之泉，供技能使用。" },
        new[] { "Meta_satchel_Name", "Satchel", "Umhängetasche", "鞄", "行囊" },
        new[] { "Meta_satchel_Desc", "Room for one more potion.", "Platz für einen weiteren Trank.", "ポーションをもう一本持てる。", "能多带一瓶药水。" },
        new[] { "Meta_inkwell_Name", "Inkwell", "Tintenfass", "インク壺", "墨池" },
        new[] { "Meta_inkwell_Desc", "More Soul Ink from every kill and every room.", "Mehr Seelentinte aus jedem Kill und jedem Raum.", "撃破と部屋からのソウルインクが増える。", "每次击杀与每个房间获得更多魂墨。" },
        new[] { "Meta_fortune_Name", "Fortune", "Glück", "幸運", "幸运" },
        new[] { "Meta_fortune_Desc", "Gauntlets found below are sometimes a rarity better.", "Gefundene Stulpen sind manchmal eine Seltenheit besser.", "見つかる篭手が、時に一段階レアになる。", "找到的护手有时会提升一级稀有度。" },
        new[] { "Meta_epilogue_Name", "Epilogue", "Epilog", "エピローグ", "终章" },
        new[] { "Meta_epilogue_Desc", "When the knight falls, the page turns back and he rises at half health. Once per run for each rank.", "Fällt der Ritter, blättert die Seite zurück, und er steht mit halbem Leben auf. Einmal pro Lauf je Rang.", "騎士が倒れると頁が戻り、体力半分で立ち上がる。ランクごとに一度。", "骑士倒下时书页翻回，他以一半生命重新站起。每级每次冒险一次。" },

        new[] { "Meta_Fx_MaxHealth", "+{0} max health", "+{0} max. Leben", "最大体力 +{0}", "最大生命 +{0}" },
        new[] { "Meta_Fx_Damage", "+{0}% damage", "+{0}% Schaden", "ダメージ +{0}%", "伤害 +{0}%" },
        new[] { "Meta_Fx_Stamina", "+{0} stamina", "+{0} Ausdauer", "スタミナ +{0}", "耐力 +{0}" },
        new[] { "Meta_Fx_Mana", "+{0} mana", "+{0} Mana", "マナ +{0}", "法力 +{0}" },
        new[] { "Meta_Fx_Potions", "+{0} potion", "+{0} Trank", "ポーション +{0}", "药水 +{0}" },
        new[] { "Meta_Fx_InkGain", "+{0}% Soul Ink", "+{0}% Seelentinte", "ソウルインク +{0}%", "魂墨 +{0}%" },
        new[] { "Meta_Fx_Fortune", "{0}% chance of a better gauntlet", "{0}% Chance auf eine bessere Stulpe", "篭手が昇格する確率 {0}%", "护手升级几率 {0}%" },
        new[] { "Meta_Fx_Revive", "{0} revive per run", "{0} Wiederbelebung pro Lauf", "復活 {0}回／回", "每次冒险复活 {0} 次" },

        new[] { "Meta_Bindery_Title", "The Bindery", "Die Buchbinderei", "製本屋", "装订坊" },
        new[] { "Meta_Bindery_Sub", "Trinkets that loaded the dice for the knights before you.", "Talismane, die schon für frühere Ritter die Würfel gezinkt haben.", "先人の騎士たちのために賽を細工した品々。", "曾为前代骑士暗中做手脚的小玩意。" },
        new[] { "Meta_Bindery_Buy", "Buy ({0})", "Kaufen ({0})", "購入（{0}）", "购买（{0}）" },
        new[] { "Meta_Bindery_Wear", "Wear", "Anlegen", "身につける", "佩戴" },
        new[] { "Meta_Bindery_TakeOff", "Take off", "Ablegen", "外す", "摘下" },
        new[] { "Meta_Bindery_Wearing", "Wearing: {0}", "Getragen: {0}", "装備中：{0}", "佩戴中：{0}" },
        new[] { "Meta_Bindery_WearingNone", "Wearing nothing. One accessory goes down with you.", "Nichts angelegt. Ein Accessoire kommt mit hinab.", "何も装備していない。装飾品は一つ持って行ける。", "未佩戴。可带一件饰品下行。" },
        new[] { "Meta_Bindery_XP", "Rooms cleared wearing it: {0} / {1}", "Damit geräumte Räume: {0} / {1}", "装備して突破した部屋：{0} / {1}", "佩戴时清理的房间：{0} / {1}" },
        new[] { "Meta_Bindery_XPHint", "Ranks up as you clear rooms wearing it.", "Steigt im Rang, wenn du damit Räume räumst.", "装備して部屋を突破するとランクが上がる。", "佩戴并清理房间即可升级。" },
        new[] { "Meta_Bindery_RankMax", "Fully ranked", "Höchster Rang", "最大ランク", "已满级" },


        new[] { "Meta_Gem_SpiritBow", "the Spirit Bow", "der Geisterbogen", "スピリットボウ", "灵魂之弓" },
        new[] { "Meta_Gem_Projectile", "Projectile", "Projektil", "投射物", "投射物" },
        new[] { "Meta_Gem_Attunement", "Attunement", "Attunement", "Attunement", "Attunement" },
        new[] { "Meta_Element_Fire", "Fire", "Feuer", "炎", "火焰" },
        new[] { "Meta_Element_Ice", "Ice", "Eis", "氷", "冰霜" },
        new[] { "Meta_Element_Lightning", "Lightning", "Blitz", "雷", "雷电" },
        new[] { "Meta_Element_Wind", "Wind", "Wind", "風", "疾风" },
        new[] { "Meta_Element_Earth", "Earth", "Erd", "大地", "大地" },

        new[] { "Meta_quill_Name", "Fletcher's Quill", "Feder des Pfeilmachers", "矢職人の羽ペン", "箭匠之羽" },
        new[] { "Meta_quill_Desc", "A feather from an arrow that never landed. Promises the Spirit Bow.", "Eine Feder von einem Pfeil, der nie landete. Verspricht den Geisterbogen.", "着地しなかった矢の羽。スピリットボウを約束する。", "取自一支从未落地之箭的羽毛。许诺灵魂之弓。" },
        new[] { "Meta_seal_Name", "Ember Seal", "Glutsiegel", "残火の封蝋", "余烬封印" },
        new[] { "Meta_seal_Desc", "Wax that never cools. Promises Projectile.", "Wachs, das nie erkaltet. Verspricht Projektil.", "決して冷めない蝋。投射物を約束する。", "永不冷却的封蜡。许诺投射物。" },
        new[] { "Meta_locket_Name", "Glass Locket", "Gläsernes Medaillon", "硝子のロケット", "琉璃坠盒" },
        new[] { "Meta_locket_Desc", "Holds a reflection that isn't yours. Promises Attunement.", "Birgt ein Spiegelbild, das nicht deines ist. Verspricht Attunement.", "自分ではない映り身を宿す。Attunementを約束する。", "藏着不属于你的倒影。许诺Attunement。" },
        new[] { "Meta_sigil_fire_Name", "Sigil of Cinders", "Siegel der Asche", "燼の印", "余烬之印" },
        new[] { "Meta_sigil_fire_Desc", "Fire answers when you open a gauntlet chest.", "Feuer antwortet, wenn du eine Stulpentruhe öffnest.", "篭手の宝箱を開けると炎が応える。", "开启护手宝箱时，火焰回应。" },
        new[] { "Meta_sigil_fire_Toast", "A Fire gauntlet waits in the chest.", "Eine Feuerstulpe wartet in der Truhe.", "宝箱に炎の篭手が待っている。", "宝箱中有一副火焰护手。" },
        new[] { "Meta_sigil_ice_Name", "Sigil of Rime", "Siegel des Reifs", "霜の印", "霜华之印" },
        new[] { "Meta_sigil_ice_Desc", "Ice answers when you open a gauntlet chest.", "Eis antwortet, wenn du eine Stulpentruhe öffnest.", "篭手の宝箱を開けると氷が応える。", "开启护手宝箱时，冰霜回应。" },
        new[] { "Meta_sigil_ice_Toast", "An Ice gauntlet waits in the chest.", "Eine Eisstulpe wartet in der Truhe.", "宝箱に氷の篭手が待っている。", "宝箱中有一副冰霜护手。" },
        new[] { "Meta_sigil_lightning_Name", "Sigil of Storms", "Siegel der Stürme", "嵐の印", "风暴之印" },
        new[] { "Meta_sigil_lightning_Desc", "Lightning answers when you open a gauntlet chest.", "Der Blitz antwortet, wenn du eine Stulpentruhe öffnest.", "篭手の宝箱を開けると雷が応える。", "开启护手宝箱时，雷电回应。" },
        new[] { "Meta_sigil_lightning_Toast", "A Lightning gauntlet waits in the chest.", "Eine Blitzstulpe wartet in der Truhe.", "宝箱に雷の篭手が待っている。", "宝箱中有一副雷电护手。" },
        new[] { "Meta_sigil_wind_Name", "Sigil of Gales", "Siegel der Böen", "疾風の印", "疾风之印" },
        new[] { "Meta_sigil_wind_Desc", "Wind answers when you open a gauntlet chest.", "Der Wind antwortet, wenn du eine Stulpentruhe öffnest.", "篭手の宝箱を開けると風が応える。", "开启护手宝箱时，疾风回应。" },
        new[] { "Meta_sigil_wind_Toast", "A Wind gauntlet waits in the chest.", "Eine Windstulpe wartet in der Truhe.", "宝箱に風の篭手が待っている。", "宝箱中有一副疾风护手。" },
        new[] { "Meta_sigil_earth_Name", "Sigil of Stone", "Siegel des Steins", "岩の印", "磐石之印" },
        new[] { "Meta_sigil_earth_Desc", "Earth answers when you open a gauntlet chest.", "Die Erde antwortet, wenn du eine Stulpentruhe öffnest.", "篭手の宝箱を開けると大地が応える。", "开启护手宝箱时，大地回应。" },
        new[] { "Meta_sigil_earth_Toast", "An Earth gauntlet waits in the chest.", "Eine Erdstulpe wartet in der Truhe.", "宝箱に大地の篭手が待っている。", "宝箱中有一副大地护手。" },
        new[] { "Meta_bookmark_Name", "Gilded Bookmark", "Vergoldetes Lesezeichen", "金の栞", "鎏金书签" },

        new[] { "Meta_Summary_Lost", "Chapter Closed", "Kapitel geschlossen", "章の終わり", "本章终" },
        new[] { "Meta_Summary_Won", "The Story Ends Well", "Die Geschichte endet gut", "物語は幸せに終わる", "故事圆满落幕" },
        new[] { "Meta_Summary_Depth", "Reached: {0}", "Erreicht: {0}", "到達：{0}", "抵达：{0}" },
        new[] { "Meta_Depth_1", "the Dungeon", "der Kerker", "地下牢", "地牢" },
        new[] { "Meta_Depth_2", "the Caves", "die Höhlen", "洞窟", "洞窟" },
        new[] { "Meta_Depth_3", "Hell", "die Hölle", "地獄", "地狱" },
        new[] { "Meta_Summary_Stats", "Rooms cleared: {0}\nFoes slain: {1}\nBosses felled: {2}\nTime: {3}", "Räume geräumt: {0}\nFeinde besiegt: {1}\nBosse gefällt: {2}\nZeit: {3}", "突破した部屋：{0}\n倒した敵：{1}\n倒したボス：{2}\n時間：{3}", "清理房间：{0}\n击败敌人：{1}\n击倒首领：{2}\n用时：{3}" },
        new[] { "Meta_Summary_AccXp", "{0}: +{1} rooms toward its next rank", "{0}: +{1} Räume zum nächsten Rang", "{0}：次のランクまで +{1} 部屋", "{0}：距下一级 +{1} 个房间" },
        new[] { "Meta_Summary_RankUp", "{0} reached rank {1}!", "{0} erreicht Rang {1}!", "{0}がランク{1}に到達！", "{0}升至{1}级！" },
        new[] { "Meta_Summary_NoAcc", "No accessory was worn.", "Kein Accessoire getragen.", "装飾品は身につけていなかった。", "未佩戴饰品。" },
        new[] { "Meta_Summary_Lifetime", "Runs {0}  ·  Deaths {1}  ·  Escapes {2}", "Läufe {0}  ·  Tode {1}  ·  Entkommen {2}", "挑戦 {0}  ·  死亡 {1}  ·  脱出 {2}", "冒险 {0}  ·  死亡 {1}  ·  逃出 {2}" },
        new[] { "Meta_Summary_Continue", "Continue", "Weiter", "続ける", "继续" },

        new[] { "Meta_Gate_Title", "Descend?", "Hinabsteigen?", "降りるか？", "下行？" },
        new[] { "Meta_Gate_Sub", "Hell is patient. It is also hungry.", "Die Hölle ist geduldig. Und hungrig.", "地獄は辛抱強い。そして飢えている。", "地狱很有耐心，也很饥饿。" },
        new[] { "Meta_Gate_Go", "Descend", "Hinab", "降りる", "下行" },
        new[] { "Meta_Gate_Stay", "Not yet", "Noch nicht", "まだだ", "还不是时候" },
        new[] { "Meta_Gate_NoAcc", "No accessory worn", "Kein Accessoire", "装飾品なし", "未佩戴饰品" },
        new[] { "Meta_Gate_Pages", "Codex pages inscribed: {0} / {1}", "Eingeschriebene Kodexseiten: {0} / {1}", "記した写本の頁：{0} / {1}", "已书写的典籍页：{0} / {1}" },

        new[] { "Meta_Prompt_Scribe", "{0}  Read the Codex", "{0}  Den Kodex lesen", "{0}  写本を読む", "{0}  阅读典籍" },
        new[] { "Meta_Prompt_Binder", "{0}  Browse the Bindery", "{0}  Die Buchbinderei ansehen", "{0}  製本屋を覗く", "{0}  浏览装订坊" },
        new[] { "Meta_Prompt_Gate", "{0}  Descend into Hell", "{0}  In die Hölle hinabsteigen", "{0}  地獄へ降りる", "{0}  下行至地狱" },
        new[] { "Meta_Revived", "The page turns back. Not yet the end.", "Die Seite blättert zurück. Noch nicht das Ende.", "頁が戻る。まだ終わりではない。", "书页翻回。尚未结束。" },

        new[] { "Meta_Scribe_First", "Another knight. Sit, if the dead can sit. I keep the Codex.", "Noch ein Ritter. Setz dich, wenn Tote sitzen können. Ich hüte den Kodex.", "また騎士か。死者が座れるなら座れ。私は写本の番人だ。", "又一位骑士。坐吧，如果死人能坐的话。我掌管典籍。" },
        new[] { "Meta_Scribe_Hi_1", "Every death is ink. Spend it wisely.", "Jeder Tod ist Tinte. Gib sie weise aus.", "死はすべてインクとなる。賢く使え。", "每一次死亡都是墨水。善用它。" },
        new[] { "Meta_Scribe_Hi_2", "The quill is patient. The pages are not.", "Die Feder ist geduldig. Die Seiten nicht.", "羽ペンは辛抱強い。頁はそうではない。", "羽笔很有耐心，书页可没有。" },
        new[] { "Meta_Scribe_Hi_3", "Your story has many drafts, knight.", "Deine Geschichte hat viele Entwürfe, Ritter.", "騎士よ、お前の物語は書き直しばかりだ。", "骑士，你的故事已经改写了许多稿。" },
        new[] { "Meta_Scribe_Hi_4", "I have written this ending before. Surprise me.", "Dieses Ende habe ich schon geschrieben. Überrasch mich.", "この結末は前にも書いた。驚かせてくれ。", "这个结局我写过了。给我点惊喜。" },
        new[] { "Meta_Scribe_Died", "Back so soon? The ink is still wet.", "Schon zurück? Die Tinte ist noch feucht.", "もう戻ったか？インクがまだ乾いていない。", "这么快就回来了？墨迹未干。" },
        new[] { "Meta_Scribe_Won", "You walked out of Hell. I had to rewrite three chapters.", "Du bist aus der Hölle spaziert. Ich musste drei Kapitel umschreiben.", "地獄から歩いて出たな。三章も書き直す羽目になった。", "你从地狱走了出来。害我重写了三章。" },
        new[] { "Meta_Binder_First", "A customer! Alive-ish! Everything's for sale, Soul Ink only.", "Ein Kunde! Halbwegs lebendig! Alles zu verkaufen, nur gegen Seelentinte.", "客だ！半分生きてる！何でも売るよ、ソウルインク払いでね。", "有客人！半死不活的！什么都卖，只收魂墨。" },
        new[] { "Meta_Binder_Hi_1", "Dice, seals, feathers. Luck, bottled and bound.", "Würfel, Siegel, Federn. Glück, abgefüllt und gebunden.", "賽、封蝋、羽根。運を瓶詰めして綴じたもんさ。", "骰子、封印、羽毛。装瓶成册的好运。" },
        new[] { "Meta_Binder_Hi_2", "No refunds. Especially not for the dead.", "Kein Umtausch. Schon gar nicht für Tote.", "返品はなし。死人なら尚更だ。", "概不退款。死人更不行。" },
        new[] { "Meta_Binder_Hi_3", "Wear it long enough and it learns your hand.", "Trag es lange genug, und es lernt deine Hand.", "長く身につければ、お前の手を覚える。", "戴得够久，它就会认得你的手。" },
        new[] { "Meta_Binder_Hi_4", "I bind books. And bargains.", "Ich binde Bücher. Und Geschäfte.", "本も綴じるし、取引も綴じる。", "我装订书，也装订买卖。" },
        new[] { "Meta_Binder_Died", "Ooh, you came back! Spend anything down there?", "Oh, du bist zurück! Da unten was ausgegeben?", "おお、戻ったか！下で何か使ったか？", "哦，你回来啦！在下面花了什么吗？" },
        new[] { "Meta_Binder_Won", "A survivor! Bad for business. Good for gossip.", "Ein Überlebender! Schlecht fürs Geschäft. Gut für Klatsch.", "生還者だ！商売には悪いが、噂にはいい。", "有人活着出来！对生意不好，对八卦很好。" },

        // ---- accessories (each bends one roll; its rank improves that one result)
        new[] { "Meta_RankGem_1", "The first skill gem of a run is {0}.", "Der erste Fertigkeitsedelstein eines Laufs ist {0}.", "最初のスキル宝石が{0}になる。", "每次冒险的第一颗技能宝石为{0}。" },
        new[] { "Meta_RankGem_2", "...and it arrives at tier 2.", "...und er kommt auf Stufe 2.", "…しかもティア2で届く。", "……并以2阶送达。" },
        new[] { "Meta_RankGem_3", "...and it arrives at tier 3.", "...und er kommt auf Stufe 3.", "…しかもティア3で届く。", "……并以3阶送达。" },
        new[] { "Meta_RankElement_1", "The first gauntlet chest offers a {0} gauntlet.", "Die erste Stulpentruhe bietet eine {0}-Stulpe.", "最初の篭手の宝箱に{0}の篭手が並ぶ。", "第一个护手宝箱必有{0}护手。" },
        new[] { "Meta_RankElement_2", "...and it is at least Rare.", "...und sie ist mindestens selten.", "…しかもレア以上。", "……且至少为稀有。" },
        new[] { "Meta_RankElement_3", "...and it is UltraRare.", "...und sie ist ultraselten.", "…しかもウルトラレア。", "……且为极稀有。" },
        new[] { "Meta_RankDie_1", "Each room cleared: 20% to roll a six for 30 Soul Ink.", "Jeder geräumte Raum: 20 % auf eine Sechs, 30 Seelentinte.", "部屋を突破するたび：20%で6が出て、ソウルインク30。", "每清理一个房间：20%掷出六点，获得30魂墨。" },
        new[] { "Meta_RankDie_2", "25% for 45 Soul Ink.", "25 % für 45 Seelentinte.", "25%でソウルインク45。", "25%获得45魂墨。" },
        new[] { "Meta_RankDie_3", "33% for 60 Soul Ink.", "33 % für 60 Seelentinte.", "33%でソウルインク60。", "33%获得60魂墨。" },
        new[] { "Meta_RankBookmark_1", "The first stat gem reward of each level offers one more gem.", "Die erste Statusedelstein-Belohnung jeder Ebene bietet einen Edelstein mehr.", "各階層で最初のステータス宝石報酬が一つ増える。", "每层第一次属性宝石奖励多一颗可选。" },
        new[] { "Meta_RankBookmark_2", "Every stat gem reward offers one more gem.", "Jede Statusedelstein-Belohnung bietet einen Edelstein mehr.", "すべてのステータス宝石報酬が一つ増える。", "每次属性宝石奖励都多一颗可选。" },
        new[] { "Meta_RankBookmark_3", "Every stat gem reward offers two more gems.", "Jede Statusedelstein-Belohnung bietet zwei Edelsteine mehr.", "すべてのステータス宝石報酬が二つ増える。", "每次属性宝石奖励都多两颗可选。" },
        new[] { "Meta_quill_Toast", "The Spirit Bow, as promised, at tier {0}.", "Der Geisterbogen, wie versprochen, auf Stufe {0}.", "約束どおり、ティア{0}のスピリットボウを。", "如约而至：{0}阶灵魂之弓。" },
        new[] { "Meta_seal_Toast", "Projectile, sealed and delivered at tier {0}.", "Projektil, versiegelt und geliefert, Stufe {0}.", "封をした投射物を届ける。ティア{0}。", "投射物，已封缄送达，{0}阶。" },
        new[] { "Meta_locket_Toast", "Attunement, drawn from the glass at tier {0}.", "Attunement, aus dem Glas gezogen, Stufe {0}.", "硝子から引き出したAttunement。ティア{0}。", "Attunement，自琉璃中取出，{0}阶。" },
        new[] { "Meta_die_Name", "Gambler's Die", "Würfel des Spielers", "博徒の賽", "赌徒骰子" },
        new[] { "Meta_die_Desc", "Every cleared room is a throw. Roll a six and Hell pays out.", "Jeder geräumte Raum ist ein Wurf. Eine Sechs, und die Hölle zahlt aus.", "部屋を突破するたびに一振り。6が出れば地獄が払う。", "每清理一个房间就掷一次。掷出六点，地狱便要付账。" },
        new[] { "Meta_die_Toast", "A six! +{0} Soul Ink.", "Eine Sechs! +{0} Seelentinte.", "6だ！ソウルインク+{0}。", "六点！魂墨+{0}。" },
        new[] { "Meta_bookmark_Desc", "Marks the better page: more stat gems to choose from.", "Markiert die bessere Seite: mehr Statusedelsteine zur Wahl.", "良い頁に挟まる栞：選べるステータス宝石が増える。", "标记更好的一页：可选的属性宝石更多。" },
        new[] { "Meta_bookmark_Toast", "The bookmark adds {0} more to choose from.", "Das Lesezeichen fügt {0} zur Wahl hinzu.", "栞が選択肢を{0}つ増やす。", "书签多添了{0}个选择。" },
        new[] { "Meta_purse_Name", "Ferryman's Purse", "Beutel des Fährmanns", "渡し守の財布", "渡魂人的钱袋" },
        new[] { "Meta_purse_Desc", "Charon's spare change. Every run starts with Obols to spend at the peddler.", "Charons Kleingeld. Jeder Lauf beginnt mit Obolen für den Hausierer.", "カロンの小銭。毎回の探索が、行商人で使えるオボロス入りで始まる。", "卡戎的零钱。每次征程开始时都带着可在行商处花的奥波勒斯。" },
        new[] { "Meta_RankPurse_1", "Start each run with 40 Obols.", "Beginne jeden Lauf mit 40 Obolen.", "探索開始時にオボロス40。", "每次征程开始时持有40奥波勒斯。" },
        new[] { "Meta_RankPurse_2", "...80 Obols.", "...80 Obolen.", "…オボロス80。", "……80奥波勒斯。" },
        new[] { "Meta_RankPurse_3", "...130 Obols.", "...130 Obolen.", "…オボロス130。", "……130奥波勒斯。" },

        // ---- the pause menu
        new[] { "Meta_Pause_Title", "THE KNIGHT RESTS", "DER RITTER RUHT", "騎士、しばし休む", "骑士小憩" },
        new[] { "Meta_Pause_Resume", "RESUME", "WEITER", "再開", "继续" },
        new[] { "Meta_Pause_Settings", "SETTINGS", "OPTIONEN", "設定", "设置" },
        new[] { "Meta_Pause_GiveUp", "GIVE UP", "AUFGEBEN", "諦める", "放弃" },
        new[] { "Meta_Pause_Restart", "RESTART", "NEU STARTEN", "やり直す", "重新开始" },
        new[] { "Meta_Pause_MainMenu", "MAIN MENU", "HAUPTMENÜ", "メインメニュー", "主菜单" },
        new[] { "Meta_Pause_Quit", "QUIT", "BEENDEN", "終了", "退出" },
        new[] { "Meta_Pause_Where", "CHAPTER {0}  ·  {1}", "KAPITEL {0}  ·  {1}", "第{0}章  ·  {1}", "第{0}章  ·  {1}" },
        new[] { "Meta_Pause_Between", "BETWEEN RUNS  ·  THE LIBRARY", "ZWISCHEN DEN LÄUFEN  ·  DIE BIBLIOTHEK", "探索の合間  ·  書庫", "征程之间  ·  书库" },
        new[] { "Meta_Pause_Stats", "{0} Obols   ·   {1} slain   ·   {2} revives   ·   {3}", "{0} Obolen   ·   {1} besiegt   ·   {2} Wiederbelebungen   ·   {3}", "{0}オボロス   ·   {1}体撃破   ·   蘇生{2}回   ·   {3}", "{0}奥波勒斯   ·   击败{1}   ·   复活{2}次   ·   {3}" },
        new[] { "Meta_Pause_Ink", "{0} Soul Ink   ·   {1} runs   ·   {2} escapes", "{0} Seelentinte   ·   {1} Läufe   ·   {2} entkommen", "ソウルインク{0}   ·   挑戦{1}   ·   脱出{2}", "魂墨{0}   ·   冒险{1}   ·   逃出{2}" },
        new[] { "Meta_Pause_Wearing", "Wearing: {0}  {1}", "Getragen: {0}  {1}", "装備：{0}  {1}", "佩戴：{0}  {1}" },
        new[] { "Meta_Pause_WearingNone", "Wearing nothing", "Nichts getragen", "装飾品なし", "未佩戴饰品" },

        // ---- giving up a run (the pause menu's Restart)
        new[] { "Meta_GiveUp_Title", "Give up this run?", "Diesen Lauf aufgeben?", "この探索を諦める？", "放弃本次征程？" },
        new[] { "Meta_GiveUp_Body", "The knight returns to the Library. His Soul Ink is kept; his gear and Obols are lost.", "Der Ritter kehrt in die Bibliothek zurück. Seine Seelentinte bleibt; Ausrüstung und Obolen sind verloren.", "騎士は書庫へ戻る。ソウルインクは残るが、装備とオボロスは失われる。", "骑士将回到书库。魂墨保留，装备和奥波勒斯则会失去。" },
        new[] { "Meta_GiveUp_Yes", "Give up", "Aufgeben", "諦める", "放弃" },
        new[] { "Meta_GiveUp_No", "Keep going", "Weitermachen", "続ける", "继续" },

        // ---- Obols, the run's money, and the peddler who takes them
        new[] { "Meta_Obol_Start", "next run", "nächster Lauf", "次の探索", "下次征程" },
        new[] { "Meta_Prompt_Shop", "{0}  Trade with the peddler", "{0}  Mit dem Hausierer handeln", "{0}  行商人と取引する", "{0}  与行商交易" },
        new[] { "Meta_Shop_Title", "The Peddler", "Der Hausierer", "行商人", "行商" },
        new[] { "Meta_Shop_Sub", "Obols for anything. The dead don't haggle.", "Obolen für alles. Die Toten feilschen nicht.", "オボロスなら何でも。死者は値切らない。", "什么都能用奥波勒斯换。死人不讨价还价。" },
        new[] { "Meta_Shop_Hint", "Click a ware to choose it, then buy.", "Eine Ware anklicken, dann kaufen.", "品物をクリックで選び、買う。", "点击选择商品，然后购买。" },
        new[] { "Meta_Shop_Buy", "Buy", "Kaufen", "買う", "购买" },
        new[] { "Meta_Shop_Leave", "Leave", "Gehen", "立ち去る", "离开" },
        new[] { "Meta_Shop_Price", "{0} Obols", "{0} Obolen", "{0}オボロス", "{0}奥波勒斯" },
        new[] { "Meta_Shop_Sold", "Sold", "Verkauft", "売り切れ", "已售出" },
        new[] { "Meta_Shop_Full", "Not needed", "Nicht nötig", "不要", "无需" },
        new[] { "Meta_Shop_Poor", "Not enough Obols. Hell keeps paying: go and earn some.", "Nicht genug Obolen. Die Hölle zahlt weiter: verdiene welche.", "オボロスが足りない。地獄はまだ払う。稼いでこい。", "奥波勒斯不够。地狱还在付钱：去挣些来。" },
        new[] { "Meta_Ware_Draught", "Healing Draught", "Heiltrank", "癒しの水薬", "治疗药剂" },
        new[] { "Meta_WareDesc_Draught", "One more potion for the belt.", "Ein Trank mehr für den Gürtel.", "ベルトに水薬をもう一本。", "腰带上多一瓶药水。" },
        new[] { "Meta_Ware_Salve", "Ember Salve", "Glutsalbe", "熾火の軟膏", "余烬药膏" },
        new[] { "Meta_WareDesc_Salve", "Heals half your health, here and now.", "Heilt sofort die Hälfte deiner Lebenskraft.", "今すぐ体力の半分を回復。", "立刻恢复一半生命。" },
        new[] { "Meta_Ware_Cache", "Gem Cache", "Edelsteinschatulle", "宝石の小箱", "宝石匣" },
        new[] { "Meta_WareDesc_Cache", "A stat gem reward: pick one of the gems inside.", "Eine Statusedelstein-Belohnung: wähle einen der Edelsteine darin.", "ステータス宝石報酬：中から一つ選ぶ。", "一次属性宝石奖励：从中挑选一颗。" },
        new[] { "Meta_Ware_Polish", "Soul Polish", "Seelenpolitur", "魂の研磨", "灵魂抛光" },
        new[] { "Meta_WareDesc_Polish", "Raise one equipped gem a tier. Paid when it's done.", "Hebt einen ausgerüsteten Edelstein um eine Stufe. Bezahlt, wenn's getan ist.", "装備中の宝石を一段階上げる。済んでから支払い。", "将一颗已装备的宝石提升一阶。完成后付款。" },
        new[] { "Meta_Shrine_Sub", "Lay one gem on the altar. The shrine answers once.", "Lege einen Edelstein auf den Altar. Der Schrein antwortet einmal.", "宝石を一つ祭壇に。祠が応えるのは一度きり。", "将一颗宝石置于祭坛。神龛只回应一次。" },
        new[] { "Meta_Polish_Sub", "The peddler's polish: choose the gem to raise.", "Die Politur des Hausierers: wähle den Edelstein.", "行商人の研磨：上げる宝石を選ぶ。", "行商的抛光：选择要提升的宝石。" },

        // ---- choosing in the books
        new[] { "Meta_Hint_Choose", "Hover to read a page, click to choose it.", "Zum Lesen darüberfahren, zum Wählen klicken.", "触れて読み、クリックで選ぶ。", "悬停阅读，点击选择。" },
        new[] { "Meta_Hint_ClickToChoose", "Click to choose", "Zum Wählen klicken", "クリックで選ぶ", "点击选择" },

        // ---- the Compendium
        new[] { "Meta_Prompt_Compendium", "{0}  Read the Compendium", "{0}  Das Kompendium lesen", "{0}  大全を読む", "{0}  阅读大全" },
        new[] { "Meta_Comp_Title", "The Compendium", "Das Kompendium", "大全", "大全" },
        new[] { "Meta_Comp_Sub", "Everything the knight has met, written down.", "Alles, dem der Ritter begegnet ist, niedergeschrieben.", "騎士が出会ったすべてを記す。", "骑士所遇的一切，尽录于此。" },
        new[] { "Meta_Comp_Tab_Gem", "Gems", "Edelsteine", "宝石", "宝石" },
        new[] { "Meta_Comp_Tab_Gauntlet", "Gauntlets", "Stulpen", "篭手", "护手" },
        new[] { "Meta_Comp_Tab_Foe", "Bestiary", "Bestiarium", "魔物図鑑", "怪物图鉴" },
        new[] { "Meta_Comp_Found", "Discovered {0} / {1}", "Entdeckt {0} / {1}", "発見 {0} / {1}", "已发现 {0} / {1}" },
        new[] { "Meta_Comp_Unknown", "???", "???", "？？？", "？？？" },
        new[] { "Meta_Comp_UnknownDesc", "Not yet seen. It's out there somewhere.", "Noch nicht gesehen. Es ist irgendwo da draußen.", "まだ見ていない。どこかにいる。", "尚未见过。它就在某处。" },
        new[] { "Meta_Comp_SkillGem", "Skill gem", "Fertigkeitsedelstein", "スキル宝石", "技能宝石" },
        new[] { "Meta_Comp_StatGem", "Stat gem", "Statusedelstein", "ステータス宝石", "属性宝石" },
        new[] { "Meta_Comp_Foe", "Foe", "Feind", "魔物", "敌人" },
        new[] { "Meta_Comp_Boss", "Boss", "Boss", "ボス", "首领" },
        new[] { "Meta_Comp_Slain", "Slain: {0}", "Besiegt: {0}", "撃破数：{0}", "已击败：{0}" },
        new[] { "Meta_Comp_Damage", "Damage: {0}", "Schaden: {0}", "ダメージ：{0}", "伤害：{0}" },
        new[] { "Meta_Comp_New", "NEW", "NEU", "NEW", "新" },
        new[] { "Meta_Element_Physical", "No element", "Kein Element", "無属性", "无属性" },

        new[] { "Meta_Gauntlet_Physical", "Plain Gauntlets", "Einfache Stulpen", "素の篭手", "朴素护手" },
        new[] { "Meta_GauntletDesc_Physical", "Iron and stubbornness. No element, no tricks.", "Eisen und Sturheit. Kein Element, keine Tricks.", "鉄と意地だけ。属性も小細工もない。", "钢铁与倔强。无属性，无花招。" },
        new[] { "Meta_Gauntlet_Fire", "Fire Gauntlets", "Feuerstulpen", "炎の篭手", "火焰护手" },
        new[] { "Meta_GauntletDesc_Fire", "Every blow sets the foe alight.", "Jeder Schlag setzt den Feind in Brand.", "一撃ごとに敵を燃え上がらせる。", "每一击都让敌人燃起火焰。" },
        new[] { "Meta_Gauntlet_Ice", "Ice Gauntlets", "Eisstulpen", "氷の篭手", "冰霜护手" },
        new[] { "Meta_GauntletDesc_Ice", "Chills and slows whatever they strike.", "Kühlt und verlangsamt alles, was sie treffen.", "打ったものを凍えさせ、鈍らせる。", "冻结并减缓所击中的一切。" },
        new[] { "Meta_Gauntlet_Lightning", "Lightning Gauntlets", "Blitzstulpen", "雷の篭手", "雷电护手" },
        new[] { "Meta_GauntletDesc_Lightning", "Shocks that leap from foe to foe.", "Schläge, die von Feind zu Feind springen.", "敵から敵へと跳ねる電撃。", "在敌人之间跳跃的电击。" },
        new[] { "Meta_Gauntlet_Wind", "Wind Gauntlets", "Windstulpen", "風の篭手", "疾风护手" },
        new[] { "Meta_GauntletDesc_Wind", "Blows that push and cut like a gale.", "Schläge, die wie ein Sturm schieben und schneiden.", "疾風のように押し、切り裂く。", "如狂风般推开与切割。" },
        new[] { "Meta_Gauntlet_Earth", "Earth Gauntlets", "Erdstulpen", "大地の篭手", "大地护手" },
        new[] { "Meta_GauntletDesc_Earth", "Heavy, steady, and hard to stagger.", "Schwer, standfest und schwer ins Wanken zu bringen.", "重く、揺るがず、怯みにくい。", "沉重、稳固、难以被打晃。" },

        new[] { "Meta_Foe_BasicEnemy", "Demon Grunt", "Dämonenknecht", "デーモン・グラント", "恶魔杂兵" },
        new[] { "Meta_FoeDesc_BasicEnemy", "Hell's rank and file. Alone, a nuisance; in numbers, a funeral.", "Das Fußvolk der Hölle. Allein lästig, in Massen ein Begräbnis.", "地獄の雑兵。一体なら厄介、群れれば葬式。", "地狱的小兵。单个是麻烦，成群便是葬礼。" },
        new[] { "Meta_Foe_EliteEnemy", "Demon Elite", "Dämonenelite", "デーモン・エリート", "恶魔精英" },
        new[] { "Meta_FoeDesc_EliteEnemy", "Bigger, angrier, and it hits back. Watch for the wind-up.", "Größer, wütender, und er schlägt zurück. Achte auf das Ausholen.", "大きく、荒く、打ち返してくる。振りかぶりに注意。", "更大、更凶，还会还手。留意它的蓄力。" },
        new[] { "Meta_Foe_EyeEnemy", "Peeper", "Späher", "ピーパー", "窥视者" },
        new[] { "Meta_FoeDesc_EyeEnemy", "A winged eye that sees everything, and spits fire at what it sees.", "Ein geflügeltes Auge, das alles sieht und auf alles Feuer spuckt.", "すべてを見る翼の目。見たものに火を吐く。", "长着翅膀的眼睛，看见一切，并朝所见之物喷火。" },
        new[] { "Meta_Foe_CasterEnemy", "Caster", "Beschwörer", "キャスター", "施法者" },
        new[] { "Meta_FoeDesc_CasterEnemy", "Keeps its distance and rains down spells. Close the gap.", "Hält Abstand und lässt Zauber regnen. Rück ihm auf den Leib.", "距離を取って呪文を降らせる。間合いを詰めろ。", "保持距离，倾泻法术。拉近距离吧。" },
        new[] { "Meta_Foe_ShieldEnemy", "Shield Skeleton", "Schildskelett", "盾スケルトン", "持盾骷髅" },
        new[] { "Meta_FoeDesc_ShieldEnemy", "Its shield turns blows aside. Break it, or go around it.", "Sein Schild lenkt Schläge ab. Brich ihn oder geh drumherum.", "盾が攻撃を逸らす。砕くか、回り込め。", "它的盾会挡开攻击。打碎它，或绕过去。" },
        new[] { "Meta_Foe_SpinningEnemy", "Whirler", "Wirbler", "ワーラー", "旋刃者" },
        new[] { "Meta_FoeDesc_SpinningEnemy", "A spinning storm of blades. Wait for it to tire.", "Ein wirbelnder Klingensturm. Warte, bis er ermüdet.", "回転する刃の嵐。疲れるまで待て。", "旋转的刃之风暴。等它累了再说。" },
        new[] { "Meta_Foe_BiterEnemy", "Biter", "Beißer", "バイター", "噬咬者" },
        new[] { "Meta_FoeDesc_BiterEnemy", "All teeth and no patience. It lunges from far away.", "Nur Zähne, keine Geduld. Es springt aus großer Entfernung.", "歯ばかりで辛抱がない。遠くから飛びかかる。", "满口利齿，毫无耐心。会从远处扑来。" },
        new[] { "Meta_Foe_DemonBoss", "Brutus", "Brutus", "ブルータス", "布鲁图斯" },
        new[] { "Meta_FoeDesc_DemonBoss", "Warden of the Dungeon. All muscle, all fury, no mercy.", "Wächter des Kerkers. Nur Muskeln, nur Wut, keine Gnade.", "地下牢の番人。筋肉と怒りだけで、慈悲はない。", "地牢的看守。全是肌肉与怒火，毫无怜悯。" },
        new[] { "Meta_Foe_HellLord", "Pergius", "Pergius", "ペルギウス", "佩尔吉乌斯" },
        new[] { "Meta_FoeDesc_HellLord", "Lord of the burning depths, who watches with more eyes than he should have.", "Herr der brennenden Tiefen, der mit mehr Augen wacht, als er haben sollte.", "燃える深淵の主。持つべき以上の目で見ている。", "燃烧深渊之主，以多得不该有的眼睛注视一切。" },
        new[] { "Meta_Foe_InkShadow", "The Shadow", "Der Schatten", "影", "暗影" },
        new[] { "Meta_FoeDesc_InkShadow", "Written in ink, and wearing your face.", "Mit Tinte geschrieben, und trägt dein Gesicht.", "インクで書かれ、お前の顔をしている。", "以墨写成，戴着你的脸。" },
    };

    private static readonly string[] Codes = { "en", "de", "ja", "zh-Hans" };

    [MenuItem("Tools/Lobby/Write Meta Strings")]
    public static void Write()
    {
        StringTableCollection col = LocalizationEditorSettings.GetStringTableCollection(MetaUi.Table)
            ?? LocalizationEditorSettings.CreateStringTableCollection(MetaUi.Table, "Assets/Localization");
        foreach (string[] line in Lines)
        {
            for (int i = 0; i < Codes.Length; i++)
            {
                var table = col.GetTable(Codes[i]) as StringTable;
                if (table == null) continue;
                StringTableEntry e = table.GetEntry(line[0]) ?? table.AddEntry(line[0], line[i + 1]);
                e.Value = line[i + 1];
                e.IsSmart = false;
                EditorUtility.SetDirty(table);
            }
        }
        EditorUtility.SetDirty(col.SharedData);
        AssetDatabase.SaveAssets();
        UnityEngine.Debug.Log($"[MetaLocalization] wrote {Lines.Length} lines × {Codes.Length} languages");
    }
}
