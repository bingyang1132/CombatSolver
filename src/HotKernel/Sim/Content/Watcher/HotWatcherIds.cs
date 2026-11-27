namespace CombatSolver.HotKernel;

/// <summary>
/// Watcher fork：观者全部内容的编号 → 模型 ID 对照表，以及每一样归哪个内容组。
/// 这张表和 <c>HotEnums.cs</c> 里的观者编号一一对应，<b>一次分配完，以后不改</b>。
/// 某样内容还没实现时，目录里放一个占位条目（领域是观者、没有钩子）；建根时它不在
/// <see cref="HotWatcher.ImplementedEntries"/> 里，所以照样被拒绝。
/// 由 .local/watcher-tools/watcher_ids.py 产出；手改时注意和枚举保持同序。
/// </summary>
internal static class HotWatcherIds
{
    public const HotCustomCardId FirstCard = HotCustomCardId.WatcherStrike;
    public const HotPowerId FirstPower = HotPowerId.WatcherCalm;
    public const HotRelicId FirstRelic = HotRelicId.WatcherPureWater;
    public const HotCustomPotionId FirstPotion = HotCustomPotionId.WatcherAmbrosia;

    /// <summary>（模型 ID，所属内容组）。下标 = 编号 − 第一个观者编号。</summary>
    public static readonly (string Entry, string Group)[] Cards =
    [
        ("WATCHER_STRIKE_P", "Core"), // WatcherStrike：打击 / Strike
        ("WATCHER_DEFEND_P", "Core"), // WatcherDefend：防御 / Defend
        ("WATCHER_ERUPTION_P", "Core"), // WatcherEruption：暴怒 / Eruption
        ("WATCHER_VIGILANCE", "Core"), // WatcherVigilance：警惕 / Vigilance
        ("WATCHER_MIRACLE", "Core"), // WatcherMiracle：奇迹 / Miracle
        ("WATCHER_BOWLING_BASH", "Attacks"), // WatcherBowlingBash：碰撞连击 / Bowling Bash
        ("WATCHER_CONSECRATE", "Attacks"), // WatcherConsecrate：供奉 / Consecrate
        ("WATCHER_CRESCENDO", "Stance"), // WatcherCrescendo：渐强 / Crescendo
        ("WATCHER_CRUSH_JOINTS", "Attacks"), // WatcherCrushJoints：粉碎关节 / Crush Joints
        ("WATCHER_CUT_THROUGH_FATE", "Scry"), // WatcherCutThroughFate：斩破命运 / Cut Through Fate
        ("WATCHER_EMPTY_BODY", "Stance"), // WatcherEmptyBody：化体为空 / Empty Body
        ("WATCHER_EMPTY_FIST", "Stance"), // WatcherEmptyFist：化拳为空 / Empty Fist
        ("WATCHER_EVALUATE", "Generate"), // WatcherEvaluate：评估 / Evaluate
        ("WATCHER_FLURRY_OF_BLOWS", "Stance"), // WatcherFlurryOfBlows：疾风连击 / Flurry of Blows
        ("WATCHER_FLYING_SLEEVES", "Retain"), // WatcherFlyingSleeves：流云飞袖 / Flying Sleeves
        ("WATCHER_FOLLOW_UP", "Attacks"), // WatcherFollowUp：追击 / Follow-Up
        ("WATCHER_HALT", "Stance"), // WatcherHalt：停顿 / Halt
        ("WATCHER_JUST_LUCKY", "Scry"), // WatcherJustLucky：幸运一击 / Just Lucky
        ("WATCHER_PRESSURE_POINTS", "Attacks"), // WatcherPressurePoints：点穴 / Pressure Points
        ("WATCHER_PROSTRATE", "Mantra"), // WatcherProstrate：五体投地 / Prostrate
        ("WATCHER_PROTECT", "Retain"), // WatcherProtect：护身 / Protect
        ("WATCHER_SASH_WHIP", "Attacks"), // WatcherSashWhip：腰带抽打 / Sash Whip
        ("WATCHER_THIRD_EYE", "Scry"), // WatcherThirdEye：天眼 / Third Eye
        ("WATCHER_TRANQUILITY", "Stance"), // WatcherTranquility：安宁 / Tranquility
        ("WATCHER_COLD_OBSERVATION", "Multiplayer"), // WatcherColdObservation：冷眼旁观 / Cold Observation
        ("WATCHER_MOCKERY", "Multiplayer"), // WatcherMockery：嘲讽 / Mockery
        ("WATCHER_PERSUASION", "Multiplayer"), // WatcherPersuasion：规劝 / Persuasion
        ("WATCHER_BATTLE_HYMN", "Generate"), // WatcherBattleHymn：战歌 / Battle Hymn
        ("WATCHER_CARVE_REALITY", "Generate"), // WatcherCarveReality：改造现实 / Carve Reality
        ("WATCHER_COLLECT", "Generate"), // WatcherCollect：收集 / Collect
        ("WATCHER_CONCLUDE", "TurnControl"), // WatcherConclude：结末 / Conclude
        ("WATCHER_DECEIVE_REALITY", "Generate"), // WatcherDeceiveReality：欺瞒现实 / Deceive Reality
        ("WATCHER_EMPTY_MIND", "Stance"), // WatcherEmptyMind：化智为空 / Empty Mind
        ("WATCHER_FASTING2", "Attacks"), // WatcherFasting：斋戒 / Fasting
        ("WATCHER_FEAR_NO_EVIL", "Stance"), // WatcherFearNoEvil：不惧妖邪 / Fear No Evil
        ("WATCHER_FOREIGN_INFLUENCE", "Generate"), // WatcherForeignInfluence：他山之石 / Foreign Influence
        ("WATCHER_FORESIGHT", "Scry"), // WatcherForesight：先见之明 / Foresight
        ("WATCHER_INDIGNATION", "Stance"), // WatcherIndignation：义愤填膺 / Indignation
        ("WATCHER_INNER_PEACE", "Stance"), // WatcherInnerPeace：内心宁静 / Inner Peace
        ("WATCHER_LIKE_WATER", "Stance"), // WatcherLikeWater：如水 / Like Water
        ("WATCHER_MEDITATE", "TurnControl"), // WatcherMeditate：冥想 / Meditate
        ("WATCHER_MENTAL_FORTRESS", "Stance"), // WatcherMentalFortress：心灵堡垒 / Mental Fortress
        ("WATCHER_NIRVANA", "Scry"), // WatcherNirvana：涅槃 / Nirvana
        ("WATCHER_PERSEVERANCE", "Retain"), // WatcherPerseverance：坚韧 / Perseverance
        ("WATCHER_PRAY", "Mantra"), // WatcherPray：祈祷 / Pray
        ("WATCHER_REACH_HEAVEN", "Generate"), // WatcherReachHeaven：立地升天 / Reach Heaven
        ("WATCHER_RUSHDOWN", "Stance"), // WatcherRushdown：猛虎下山 / Rushdown
        ("WATCHER_SANCTITY", "Attacks"), // WatcherSanctity：圣洁 / Sanctity
        ("WATCHER_SANDS_OF_TIME", "Retain"), // WatcherSandsOfTime：时之沙 / Sands of Time
        ("WATCHER_SIGNATURE_MOVE", "Attacks"), // WatcherSignatureMove：招牌技 / Signature Move
        ("WATCHER_SIMMERING_FURY", "Stance"), // WatcherSimmeringFury：怒火中烧 / Simmering Fury
        ("WATCHER_STUDY", "Generate"), // WatcherStudy：研习 / Study
        ("WATCHER_SWIVEL", "Attacks"), // WatcherSwivel：旋身 / Swivel
        ("WATCHER_TALK_TO_THE_HAND", "Attacks"), // WatcherTalkToTheHand：以手拒之 / Talk to the Hand
        ("WATCHER_TANTRUM", "Stance"), // WatcherTantrum：发泄 / Tantrum
        ("WATCHER_WALLOP", "Attacks"), // WatcherWallop：当头棒喝 / Wallop
        ("WATCHER_WAVE_OF_THE_HAND", "Attacks"), // WatcherWaveOfTheHand：摆手 / Wave of the Hand
        ("WATCHER_WEAVE", "Scry"), // WatcherWeave：迂回 / Weave
        ("WATCHER_WHEEL_KICK", "Attacks"), // WatcherWheelKick：回环踢 / Wheel Kick
        ("WATCHER_WINDMILL_STRIKE", "Retain"), // WatcherWindmillStrike：旋转打击 / Windmill Strike
        ("WATCHER_WORSHIP", "Mantra"), // WatcherWorship：敬拜 / Worship
        ("WATCHER_WREATH_OF_FLAME", "Attacks"), // WatcherWreathOfFlame：火焰纹 / Wreath of Flame
        ("WATCHER_SANCTIFICATION", "Multiplayer"), // WatcherSanctification：成圣 / Sanctification
        ("WATCHER_ALPHA", "Generate"), // WatcherAlpha：阿尔法 / Alpha
        ("WATCHER_BLASPHEMY", "Stance"), // WatcherBlasphemy：渎神 / Blasphemy
        ("WATCHER_BRILLIANCE", "Mantra"), // WatcherBrilliance：光辉 / Brilliance
        ("WATCHER_CONJURE_BLADE", "Generate"), // WatcherConjureBlade：聚能成刃 / Conjure Blade
        ("WATCHER_DEUS_EX_MACHINA", "Generate"), // WatcherDeusExMachina：机械降神 / Deus Ex Machina
        ("WATCHER_DEVA_FORM", "Mantra"), // WatcherDevaForm：天人形态 / Deva Form
        ("WATCHER_DEVOTION", "Mantra"), // WatcherDevotion：虔信 / Devotion
        ("WATCHER_ESTABLISHMENT", "Retain"), // WatcherEstablishment：确立基础 / Establishment
        ("WATCHER_JUDGMENT", "Attacks"), // WatcherJudgment：审判 / Judgment
        ("WATCHER_LESSON_LEARNED", "Attacks"), // WatcherLessonLearned：勤学精进 / Lesson Learned
        ("WATCHER_MASTER_REALITY", "Generate"), // WatcherMasterReality：操控现实 / Master Reality
        ("WATCHER_OMNISCIENCE", "TurnControl"), // WatcherOmniscience：通晓万物 / Omniscience
        ("WATCHER_RAGNAROK", "Attacks"), // WatcherRagnarok：诸神之黄昏 / Ragnarok
        ("WATCHER_SCRAWL_P", "Attacks"), // WatcherScrawl：潦草急就 / Scrawl
        ("WATCHER_SPIRIT_SHIELD", "Attacks"), // WatcherSpiritShield：精神护盾 / Spirit Shield
        ("WATCHER_VAULT", "TurnControl"), // WatcherVault：腾跃 / Vault
        ("WATCHER_WISH_P", "Generate"), // WatcherWish：许愿 / Wish
        ("WATCHER_CATACLYSM", "Stance"), // WatcherCataclysm：浩劫 / Cataclysm
        ("WATCHER_SERENITY", "Stance"), // WatcherSerenity：宁静 / Serenity
        ("WATCHER_PREACH", "Mantra"), // WatcherPreach：布道 / Preach
        ("WATCHER_DRAW_TALISMAN", "Talisman"), // WatcherDrawTalisman：画符 / Draw Talisman
        ("WATCHER_INSIGHT", "Core"), // WatcherInsight：洞见 / Insight
        ("WATCHER_SAFETY", "Core"), // WatcherSafety：平安 / Safety
        ("WATCHER_SMITE", "Core"), // WatcherSmite：惩恶 / Smite
        ("WATCHER_THROUGH_VIOLENCE", "Core"), // WatcherThroughViolence：以暴易暴 / Through Violence
        ("WATCHER_BETA", "Generate"), // WatcherBeta：贝塔 / Beta
        ("WATCHER_OMEGA", "Generate"), // WatcherOmega：欧米伽 / Omega
        ("WATCHER_EXPUNGER", "Generate"), // WatcherExpunger：灭除之刃 / Expunger
        ("WATCHER_DRAW_TALISMAN_RANDOM_DECK", "Talisman"), // WatcherDrawTalismanRandomDeck：牌组·随机附魔 / Random Deck Enchant
        ("WATCHER_DRAW_TALISMAN_DIRECTED_HAND", "Talisman"), // WatcherDrawTalismanDirectedHand：手牌·指向附魔 / Directed Hand Enchant
        ("WATCHER_WISH_ALMIGHTY", "Generate"), // WatcherWishAlmighty：全能全知 / Become Almighty
        ("WATCHER_WISH_LIVE_FOREVER", "Generate"), // WatcherWishLiveForever：长生不老 / Live Forever
        ("WATCHER_WISH_FAME_AND_FORTUNE", "Generate"), // WatcherWishFameAndFortune：名利双收 / Fame and Fortune
        ("WATCHER_STANCE_POTION_CALM_CHOICE", "Stance"), // WatcherStancePotionCalmChoice：进入冷静 / Enter Calm
        ("WATCHER_STANCE_POTION_WRATH_CHOICE", "Stance"), // WatcherStancePotionWrathChoice：进入愤怒 / Enter Wrath
    ];

    /// <summary>（模型 ID，所属内容组）。下标 = 编号 − 第一个观者编号。</summary>
    public static readonly (string Entry, string Group)[] Powers =
    [
        ("CALM", "Core"), // WatcherCalm：平静 / Calm
        ("WRATH", "Core"), // WatcherWrath：愤怒 / Wrath
        ("DIVINITY", "Core"), // WatcherDivinity：神格 / Divinity
        ("MANTRA", "Core"), // WatcherMantra：真言 / Mantra
        ("WATCHER_STATE_POWER", "Core"), // WatcherStatePower：观者状态 / Watcher State
        ("BATTLE_HYMN_POWER", "Generate"), // WatcherBattleHymnPower：战斗圣歌 / Battle Hymn
        ("COLLECT_POWER", "Generate"), // WatcherCollectPower：收集 / Collect
        ("DEVA_POWER", "Mantra"), // WatcherDevaPower：天人化 / Deva Form
        ("DEVOTION_POWER", "Mantra"), // WatcherDevotionPower：虔诚 / Devotion
        ("ENERGY_DOWN_POWER", "Attacks"), // WatcherEnergyDownPower：能量降低 / Energy Down
        ("ESTABLISHMENT_POWER", "Retain"), // WatcherEstablishmentPower：规制 / Establishment
        ("FORESIGHT_POWER", "Scry"), // WatcherForesightPower：先见 / Foresight
        ("LIKE_WATER_POWER", "Stance"), // WatcherLikeWaterPower：似水 / Like Water
        ("MASTER_REALITY_POWER", "Generate"), // WatcherMasterRealityPower：掌控现实 / Master Reality
        ("MENTAL_FORTRESS_POWER", "Stance"), // WatcherMentalFortressPower：心灵堡垒 / Mental Fortress
        ("NIRVANA_POWER", "Scry"), // WatcherNirvanaPower：涅槃 / Nirvana
        ("OMEGA_POWER", "Generate"), // WatcherOmegaPower：欧米伽 / Omega
        ("RESTFUL_POWER", "Stance"), // WatcherRestfulPower：休闲 / Restful
        ("RUSHDOWN_POWER", "Stance"), // WatcherRushdownPower：猛冲 / Rushdown
        ("SIMMERING_FURY_POWER", "Stance"), // WatcherSimmeringFuryPower：蓄怒 / Simmering Fury
        ("STUDY_POWER", "Generate"), // WatcherStudyPower：研习 / Study
        ("WAVE_OF_THE_HAND_POWER", "Attacks"), // WatcherWaveOfTheHandPower：拍手 / Wave of the Hand
        ("WISH_PLATED_ARMOR_POWER", "Generate"), // WatcherWishPlatedArmorPower：甲胄 / Plated Armor
        ("BLOCK_RETURN_POWER", "Attacks"), // WatcherBlockReturnPower：格挡反馈 / Block Return
        ("COLD_OBSERVATION_POWER", "Multiplayer"), // WatcherColdObservationPower：冷眼旁观 / Cold Observation
        ("DIVINE_DOOM_POWER", "Mantra"), // WatcherDivineDoomPower：天罚 / Divine Judgment
        ("GOSPEL_POWER", "Mantra"), // WatcherGospelPower：福音 / Gospel
        ("END_TURN_DEATH_POWER", "Stance"), // WatcherEndTurnDeathPower：回合终结 / End Turn Death
        ("WATCHER_EXTRA_TURN_POWER", "TurnControl"), // WatcherExtraTurnPower：额外回合 / Extra Turn
        ("OMNISCIENCE_DOUBLE_POWER", "TurnControl"), // WatcherOmniscienceDoublePower：(无本地化) / (no loc)
        ("YANG_DEXTERITY_POWER", "Relics"), // WatcherYangDexterityPower：阳 / Yang
        ("MARK_POWER", "Attacks"), // WatcherMarkPower：印记 / Mark
    ];

    /// <summary>（模型 ID，所属内容组）。下标 = 编号 − 第一个观者编号。</summary>
    public static readonly (string Entry, string Group)[] Relics =
    [
        ("PURE_WATER", "Core"), // WatcherPureWater：至纯之水 / Pure Water
        ("HOLY_WATER", "Relics"), // WatcherHolyWater：圣水 / Holy Water
        ("DAMARU", "Mantra"), // WatcherDamaru：手摇鼓 / Damaru
        ("YANG", "Relics"), // WatcherYang：两仪 / Duality
        ("GOLDEN_EYE", "Scry"), // WatcherGoldenEye：黄金眼 / Golden Eye
        ("MELANGE", "Scry"), // WatcherMelange：美琅脂 / Melange
        ("TEARDROP_LOCKET", "Stance"), // WatcherTeardropLocket：泪滴吊坠盒 / Teardrop Locket
        ("VIOLET_LOTUS", "Stance"), // WatcherVioletLotus：紫色莲花 / Violet Lotus
        ("CLOAK_CLASP_P", "Relics"), // WatcherCloakClasp：斗篷扣 / Cloak Clasp
        ("CERAMIC_FISH_P", "Relics"), // WatcherCeramicFish：陶瓷小鱼 / Ceramic Fish
    ];

    /// <summary>（模型 ID，所属内容组）。下标 = 编号 − 第一个观者编号。</summary>
    public static readonly (string Entry, string Group)[] Potions =
    [
        ("AMBROSIA", "Stance"), // WatcherAmbrosia：仙馔密酒 / Ambrosia
        ("BOTTLED_MIRACLE", "Relics"), // WatcherBottledMiracle：瓶装奇迹 / Bottled Miracle
        ("STANCE_POTION", "Stance"), // WatcherStancePotion：形态药剂 / Stance Potion
    ];

    public static bool IsWatcherCard(HotCustomCardId id) => id >= FirstCard && id < HotCustomCardId.Count;
    public static bool IsWatcherPower(HotPowerId id) => id >= FirstPower && id < HotPowerId.Count;
    public static bool IsWatcherRelic(HotRelicId id) => id >= FirstRelic && id < HotRelicId.Count;
    public static bool IsWatcherPotion(HotCustomPotionId id) => id >= FirstPotion && id < HotCustomPotionId.Count;

    public static string CardEntry(HotCustomCardId id) => Cards[id - FirstCard].Entry;
    public static string PowerEntry(HotPowerId id) => Powers[id - FirstPower].Entry;
    public static string RelicEntry(HotRelicId id) => Relics[id - FirstRelic].Entry;
    public static string PotionEntry(HotCustomPotionId id) => Potions[id - FirstPotion].Entry;
}
