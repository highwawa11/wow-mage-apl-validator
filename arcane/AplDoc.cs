// S3：APL 文本的导入 / 校验 —— 12.2 PTR 日怒（Sunfury）奥法，内置默认文本与桌面「12.2奥v1.txt」逐行一致
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

static class AplDoc
{
    public const string DefaultText =
@"report_details=1
# 凜冽寒风 - Arcane - 2026-12-09 21:52 - /Fyrakk
# SimC Addon 12.1.7-01
# WoW 12.2.0.71330, TOC 120200
# Requires SimulationCraft 1000-01 or newer

mage=""凜冽寒风""
level=90
race=tauren
region=
server=fyrakk
role=spell
professions=tailoring=100/inscription=100
spec=arcane
# loot_spec=arcane

talents=C4DACuQjhmRunXnGhedWyOmfMNzwYZmxsgZGMzMDAAADAYmZMLLLzMzMzyyMDWAAYDmZG2sMzMzyMGzMzgFmZmZmBAYAAAmZ2wMDYGAMMzM

# Saved Loadout: 日怒AOE
# talents=C4DACuQjhmRunXnGhedWyOmfMNzwYZmxsgZGMzMDAAADAYmZMLLLzMzMzyyMD2AAYzwMzwmlZMzyMGjZmhFmZmZmBAYAAAmZ2wMDYGAMMzM
# Saved Loadout: 疾咒奥
# talents=C4DACuQjhmRunXnGhedWyOmfMNzwYZmxsgZGamZGAAAGAwMz0sssMzMzMLLzMxCAAbDmZmxmlZMjZMmZmBLMzMzMDAwAAAMzshZGwMAYYmZA
# Saved Loadout: 日怒奥
# talents=C4DACuQjhmRunXnGhedWyOmfMNzwYZmxsgZGMzMDAAADAYmZMLLLzMzMzyyMD2AAYDmZG2sMzMzyMGzMzgFmZmZmBAYAAAmZ2wMDYGAMMzM
# Saved Loadout: 疾咒AOE
# talents=C4DACuQjhmRunXnGhedWyOmfMNzwYZmxsgZGMzMDAAADAYmZMLLLzMzMzyyMDWAAYbMmZG2sMjZMjxYmZYhZmZmZAAGAAgZmNMzAmBADzMD

omnium_talents=136820:1/136817:1/136823:1/136822:1/141198:1/141201:1/141294:1

# Default consumables
potion=lights_potential_2
flask=flask_of_thalassian_resistance_2
food=silvermoon_parade
augmentation=void_touched_augment_rune
temporary_enchant=main_hand:thalassian_phoenix_oil_2

# This default action priority list is automatically created based on your character.
# It is a attempt to provide you with a action list that is both simple and practicable,
# while resulting in a meaningful and good simulation. It may not result in the absolutely highest possible dps.
# Feel free to edit, adapt and improve it to your own needs.
# SimulationCraft is always looking for updates and improvements to the default action lists.

# Executed before combat begins. Accepts non-harmful actions only.
actions.precombat=arcane_intellect
actions.precombat+=/variable,name=aoe_count,op=set,value=2+(3*talent.spellfire_spheres)
actions.precombat+=/variable,name=20ssteroid_trinket_equipped,op=set,value=equipped.signet_of_the_priory|equipped.incorporeal_essencegorger|equipped.sealed_chaos_urn|equipped.hex_lords_dooming_idol
actions.precombat+=/variable,name=15ssteroid_trinket_equipped,op=set,value=equipped.lily_of_the_eternal_weave|equipped.sunblood_amethyst|equipped.astral_gladiators_badge_of_ferocity|equipped.arazs_ritual_forge|equipped.freightrunners_flask|equipped.emberwing_feather|equipped.vaelgors_final_stare|equipped.galactic_gladiators_badge_of_ferocity|equipped.vile_vial_of_volatile_venom|equipped.venomous_gladiators_badge_of_ferocity
actions.precombat+=/variable,name=12ssteroid_trinket_equipped,op=set,value=equipped.nevermelting_ice_crystal|equipped.ever_collapsing_void_fissure
actions.precombat+=/variable,name=steroid_trinket_equipped,op=set,value=equipped.lily_of_the_eternal_weave|equipped.sunblood_amethyst|equipped.astral_gladiators_badge_of_ferocity|equipped.arazs_ritual_forge|equipped.freightrunners_flask|equipped.emberwing_feather|equipped.vaelgors_final_stare|equipped.galactic_gladiators_badge_of_ferocity|equipped.nevermelting_ice_crystal|equipped.ever_collapsing_void_fissure|equipped.signet_of_the_priory|equipped.incorporeal_essencegorger|equipped.sealed_chaos_urn|equipped.venomous_gladiators_badge_of_ferocity|equipped.vile_vial_of_volatile_venom|equipped.stormbound_emblem_of_dazar|equipped.hex_lords_dooming_idol
actions.precombat+=/variable,name=nonsteroid_trinket_equipped,op=set,value=equipped.mereldars_toll|equipped.perfidious_projector|equipped.chaotic_nethergate|equipped.wraps_of_cosmic_madness|equipped.astalors_anguish_agitator|equipped.sethraliss_defiled_relic|equipped.vexhuls_everflowing_gland|equipped.font_of_venomous_rage|equipped.ophidian_bone_whistle|equipped.spiritrending_poison
actions.precombat+=/variable,name=hex_double_on_use,op=set,value=(equipped.lily_of_the_eternal_weave|equipped.sunblood_amethyst|equipped.astral_gladiators_badge_of_ferocity|equipped.arazs_ritual_forge|equipped.freightrunners_flask|equipped.emberwing_feather|equipped.vaelgors_final_stare|equipped.galactic_gladiators_badge_of_ferocity|equipped.nevermelting_ice_crystal|equipped.ever_collapsing_void_fissure|equipped.signet_of_the_priory|equipped.incorporeal_essencegorger|equipped.sealed_chaos_urn|equipped.venomous_gladiators_badge_of_ferocity|equipped.vile_vial_of_volatile_venom|equipped.stormbound_emblem_of_dazar)&equipped.hex_lords_dooming_idol
actions.precombat+=/snapshot_stats
actions.precombat+=/mirror_image
actions.precombat+=/potion,if=talent.spellfire_spheres
actions.precombat+=/arcane_surge,if=talent.spellfire_spheres
actions.precombat+=/arcane_blast

# Executed every time the actor is available.
actions=counterspell
actions+=/invoke_external_buff,name=power_infusion,if=(buff.arcane_surge.up&debuff.touch_of_the_magi.up)|(fight_remains<16)
actions+=/potion,if=cooldown.arcane_surge.ready|fight_remains<35
actions+=/berserking,if=(buff.arcane_surge.up&debuff.touch_of_the_magi.up)|(fight_remains<13)
actions+=/blood_fury,if=(buff.arcane_surge.up&debuff.touch_of_the_magi.up)|(fight_remains<9)
actions+=/fireblood,if=(buff.arcane_surge.up&debuff.touch_of_the_magi.up)|(fight_remains<16)
actions+=/ancestral_call,if=(buff.arcane_surge.up&debuff.touch_of_the_magi.up)|(fight_remains<16)
actions+=/use_item,name=font_of_venomous_rage,if=((buff.arcane_surge.down&buff.arcane_soul.down&debuff.touch_of_the_magi.down)|(!potion.liquid_luster&time<5))&(time>25|!variable.steroid_trinket_equipped|equipped.hex_lords_dooming_idol)|fight_remains<30
actions+=/use_item,name=sliver_of_resonating_echoes,if=buff.arcane_surge.up
actions+=/use_item,name=hex_lords_dooming_idol,if=(buff.hex_lords_doom.stack>(24-(15*equipped.vile_vial_of_volatile_venom))&(cooldown.arcane_surge.ready|buff.arcane_surge.up)&variable.hex_double_on_use)|((cooldown.arcane_surge.ready|buff.arcane_surge.up)&!variable.hex_double_on_use)
actions+=/use_item,name=stormbound_emblem_of_dazar,if=(cooldown.arcane_surge.remains<2)|cooldown.arcane_surge.ready|(fight_remains<22)
actions+=/use_items,if=((buff.arcane_surge.up&((variable.12ssteroid_trinket_equipped&debuff.touch_of_the_magi.up)|variable.15ssteroid_trinket_equipped))|(cooldown.arcane_surge.ready&variable.20ssteroid_trinket_equipped))|(fight_remains<13&variable.12ssteroid_trinket_equipped)|(fight_remains<16&variable.15ssteroid_trinket_equipped)|(fight_remains<21&variable.20ssteroid_trinket_equipped)|(variable.nonsteroid_trinket_equipped&((buff.arcane_surge.down&cooldown.arcane_surge.remains>20)|!variable.steroid_trinket_equipped))|fight_remains<((20*variable.steroid_trinket_equipped)+(20*variable.nonsteroid_trinket_equipped)+(10*equipped.hex_lords_dooming_idol))
actions+=/use_item,name=hex_lords_dooming_idol,if=(fight_remains<(40+(3*variable.nonsteroid_trinket_equipped)+(20*variable.hex_double_on_use)-(15*equipped.vile_vial_of_volatile_venom)))
actions+=/arcane_barrage,if=fight_remains<gcd.max*2&buff.arcane_charge.stack=4
actions+=/call_action_list,name=cooldowns
actions+=/call_action_list,name=spellslinger,if=talent.splintering_sorcery
actions+=/call_action_list,name=sunfury,if=!talent.splintering_sorcery
actions+=/arcane_barrage,if=talent.spellfire_spheres&!buff.arcane_surge.up&buff.arcane_salvo.react>=22

actions.cooldowns=arcane_orb,if=talent.splintering_sorcery,line_cd=999
actions.cooldowns+=/touch_of_the_magi,use_off_gcd=1,if=(prev_gcd.1.prismatic_bolt|prev_gcd.1.arcane_barrage|(buff.arcane_surge.up&buff.arcane_surge.remains<12))&(buff.arcane_surge.up|cooldown.arcane_surge.remains>30)
actions.cooldowns+=/arcane_surge,if=buff.lustrous_gleam.stack>=2|buff.lustrous_gleam.down
actions.cooldowns+=/cancel_action,if=action.evocation.channeling&mana.pct>=95
actions.cooldowns+=/evocation,if=mana.pct<10&buff.arcane_surge.down&debuff.touch_of_the_magi.down&cooldown.arcane_surge.remains>10
actions.cooldowns+=/presence_of_mind,use_off_gcd=1,if=buff.arcane_charge.stack<1&!buff.prismatic_bolt.up&!cooldown.arcane_orb.ready&!cooldown.arcane_pulse.ready&!cooldown.touch_of_the_magi.ready&(buff.clearcasting.react=0|!talent.high_voltage)&prev_gcd.1.arcane_barrage

# 前一个技能是飞弹或宝珠打棱彩，主要是延长弹幕后判断棱彩触发的窗口期；涌动内无条件棱彩
actions.spellslinger=prismatic_bolt,if=((prev_gcd.1.arcane_missiles|prev_gcd.1.arcane_orb)&buff.arcane_surge.down)|buff.arcane_surge.up
# 单体时奥术充能>1 且 齐射>=24层或涌动后齐射≥15弹幕
actions.spellslinger+=/arcane_barrage,if=buff.arcane_charge.stack>1&active_enemies<variable.aoe_count&buff.arcane_salvo.react>=24
# AOE时齐射≥20就打弹幕，双目标需要≥22
actions.spellslinger+=/arcane_barrage,if=(active_enemies=2&buff.arcane_salvo.react>=22)|(active_enemies>variable.aoe_count&buff.arcane_salvo.react>=20)
# AOE多打宝珠；飞弹引导时齐射≥15就用宝珠
actions.spellslinger+=/arcane_orb,if=active_enemies>=variable.aoe_count|(prev_gcd.1.arcane_missiles&buff.arcane_salvo.react>=15)
# AOE有过载飞弹 且 上一个技能是棱彩/宝珠时飞弹前先弹幕
actions.spellslinger+=/arcane_barrage,if=active_enemies>=variable.aoe_count&buff.overpowered_missiles.up&(prev_gcd.1.prismatic_bolt|prev_gcd.1.arcane_orb)
# 齐射＜20时打飞弹，有优先级更高的条件满足时打断飞弹，第一个飞弹引导时前面的条件都不满足就用二连的打法
actions.spellslinger+=/arcane_missiles,if=buff.clearcasting.react&buff.arcane_salvo.react<20,chain=1,interrupt_if=tick_time>gcd.remains,interrupt_global=1,interrupt_immediate=1
# 弹幕后身上什么都没有又触发棱彩时打
actions.spellslinger+=/prismatic_bolt
# 奥术充能<4 或 冷却充能>1.5在奥冲前打宝珠
actions.spellslinger+=/arcane_orb,if=buff.arcane_charge.stack<4
actions.spellslinger+=/arcane_blast

# AOE时没有过载飞弹和奥术之魂且齐射<25层的情况下尽量卡CD脉冲
actions.sunfury=arcane_pulse,if=active_enemies>=variable.aoe_count&buff.overpowered_missiles.down&buff.arcane_salvo.react<25&buff.arcane_soul.down
# 奥术之魂内弹幕
actions.sunfury+=/arcane_barrage,if=buff.arcane_soul.up
# 前一个技能是涌动或飞弹打棱彩，主要是延长弹幕后判断棱彩触发的窗口期；30齐射是约束奥术之魂后先棱彩
actions.sunfury+=/prismatic_bolt,if=prev_gcd.1.arcane_missiles|buff.arcane_salvo.react=30|prev_gcd.1.arcane_surge
# 大法师之触前齐射＞8弹幕
actions.sunfury+=/arcane_barrage,if=buff.arcane_salvo.react>8&cooldown.touch_of_the_magi.ready
# 棱彩/奥冲/脉冲读条时身上有过载飞弹接弹幕清齐射
actions.sunfury+=/arcane_barrage,if=(buff.arcane_surge.remains>2|buff.arcane_surge.down)&buff.overpowered_missiles.up&(prev_gcd.1.prismatic_bolt|prev_gcd.1.arcane_pulse|prev_gcd.1.arcane_blast)
# 单体时涌动最后2秒不打弹幕，其他时候只打>=29层齐射的弹幕
actions.sunfury+=/arcane_barrage,if=(buff.arcane_surge.remains>2|buff.arcane_surge.down)&active_enemies<variable.aoe_count&buff.arcane_salvo.react>=29
# AOE时齐射≥22层弹幕
actions.sunfury+=/arcane_barrage,if=active_enemies>=variable.aoe_count&buff.arcane_salvo.react>=22
# 单体时齐射≥20奥冲
actions.sunfury+=/arcane_blast,if=active_enemies<variable.aoe_count&buff.arcane_salvo.react>=20
# 有优先级更高的条件满足时打断没有过载的飞弹，第一个飞弹引导时前面的条件都不满足就用二连的打法
actions.sunfury+=/arcane_missiles,if=buff.clearcasting.react,chain=1,interrupt_if=tick_time>gcd.remains&buff.overpowered_missiles.down,interrupt_global=1,interrupt_immediate=1
# 弹幕后身上什么都没有又触发棱彩时打
actions.sunfury+=/prismatic_bolt
# 弹幕后身上什么都没有，充能<3时才用宝珠
actions.sunfury+=/arcane_orb,if=buff.arcane_charge.stack<3|active_enemies>=8
actions.sunfury+=/arcane_blast

# 怒火余烬兜帽 (380)
head=,id=281865,enchant_id=7991,gem_id=240906,bonus_id=12902/13335/13918/40/13898/13933/13897,content_tuning=807
# 碎裂的大地之石项链 (380)
neck=,id=133366,gem_id=240983,bonus_id=12902/13440/40/13668,content_tuning=483
# 怒火复仇龙息护肩 (380)
shoulder=,id=281863,enchant_id=7973,bonus_id=12902/13335/13920/40/13934,content_tuning=807
# 铥序原生披风 (389)
back=,id=288780,bonus_id=13955/14052/13958/13960/13974,content_tuning=483
# 怒火鳞织法袍 (380)
chest=,id=281868,enchant_id=7987,bonus_id=12902/13335/13916/40/13933,content_tuning=807
# 殉难者的裹腕 (331)
wrist=,id=239648,bonus_id=12214/13667/12497/13751/14001/8960/12384/8792/13836/13696,content_tuning=3615,crafted_stats=49/36,crafting_quality=5
# 殉难者的手套 (376)
hands=,id=239653,bonus_id=12214/13667/12497/14087/14097/8960/12384/8792/14089,content_tuning=3615,crafted_stats=49/40,crafting_quality=5
# 顺从束带 (380)
waist=,id=251102,gem_id=240900,bonus_id=12902/13440/40/13898/13974/13897,content_tuning=483
# 怒火镶片长裤 (380)
legs=,id=281864,enchant_id=7935,bonus_id=12902/13335/13919/40/13933,content_tuning=807
# 怒火焰铸长靴 (380)
feet=,id=281867,enchant_id=8019,bonus_id=12902/13335/40,content_tuning=807
# 至臻巧思指环 (389)
finger1=,id=285241,enchant_id=7967,gem_id=240914,bonus_id=13955/14052/13954/13962/13668,content_tuning=483
# 永恒哨兵的戒指 (380)
finger2=,id=193804,enchant_id=7967,gem_id=240914,bonus_id=12902/13440/40/13668,content_tuning=483
# 先驱的星蚀玛瑙 (389)
trinket1=,id=282514,bonus_id=40/13335/13955,content_tuning=883
# 共鸣回响裂片 (380)
trinket2=,id=282513,bonus_id=40/13335/12902,content_tuning=883
# 乌尔韦纳，群星之枢 (389)
main_hand=,id=282530,enchant_id=8689,bonus_id=40/13335/13955,content_tuning=483";

    // 可识别的动作名（新 APL 用到的全部 + 常见辅助动作）
    static readonly HashSet<string> Actions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "arcane_missiles", "arcane_barrage", "prismatic_bolt", "arcane_orb", "arcane_pulse",
        "arcane_blast", "arcane_explosion", "touch_of_the_magi", "arcane_surge", "evocation",
        "arcane_intellect", "mirror_image", "counterspell", "presence_of_mind", "potion",
        "flask", "food", "snapshot_stats", "variable", "call_action_list", "cancel_action",
        "use_item", "use_items", "invoke_external_buff", "berserking", "blood_fury",
        "fireblood", "ancestral_call", "time_warp", "arcane_familiar", "blink", "shimmer"
    };

    static readonly Regex CondOk = new Regex(@"^[A-Za-z0-9_.<>=!&|()+\-*/,: %]*[A-Za-z0-9_.<>=!&|()+\-*/,: %]$");

    public static Cfg Parse(string text, string src, out string err)
    {
        err = null;
        var cfg = new Cfg();
        cfg.Src = src;
        cfg.AplText = text;
        if (text == null || text.Trim().Length == 0) { err = "APL 文本为空。"; return null; }
        var lines = text.Replace("\r", "").Split('\n');
        int lineMissiles = 0, linePris = 0, linePris2 = 0, lineOrb = 0, lineBlast = 0, lineBlastHi = 0,
            lineBarSoul = 0, lineBarOm = 0, lineBarSt = 0, lineBarAoe = 0, lineBarEnd = 0, linePulse = 0, lineBarTotm = 0;
        int barrageMin = 0, blastMin = 0, aoeBarMin = 0, prismSalvo = 0, pulseMax = 25;
        // 疾咒（Spellslinger，actions.spellslinger）分支的行号与阈值
        int sPris = 0, sBarOm = 0, sBarSurge = 0, sBarSt = 0, sBarAoe = 0, sOrbAoe = 0, sBlastHi = 0,
            sMissiles = 0, sPris2 = 0, sOrb = 0, sBlast = 0;
        int spSurgeBarMin = 0, spBarMin = 0, spAoeBarMin = 0, spAoeBarMin2 = 0, spBlastMin = 0, spMissileMax = 0;
        bool chainOne = false;
        int nAct = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            string s = lines[i].Trim();
            if (s.Length == 0 || s.StartsWith("#")) continue;
            int ln = i + 1;
            int eq = s.IndexOf('=');
            if (eq <= 0) continue;                              // S3：装备段/属性段（head=/neck=/talents= …）不是动作行，跳过
            string key = s.Substring(0, eq).Trim();
            if (!key.StartsWith("actions", StringComparison.OrdinalIgnoreCase)) continue;
            string val = s.Substring(eq + 1).Trim();
            if (val.Length == 0) { err = "第 " + ln + " 行：等号后面没有任何动作。"; return null; }
            var parts = val.Split(',');
            string act = parts[0].Trim();
            if (act.StartsWith("/")) act = act.Substring(1).Trim();
            if (!Actions.Contains(act))
            {
                err = "第 " + ln + " 行：无法识别的动作「" + act + "」。";
                return null;
            }
            nAct++;
            for (int k = 1; k < parts.Length; k++)
            {
                string p = parts[k].Trim();
                if (p.Length == 0) continue;
                if (p.StartsWith("if="))
                {
                    string cnd = p.Substring(3).Trim();
                    if (cnd.Length == 0) { err = "第 " + ln + " 行：if= 后面没有条件。"; return null; }
                    if (!CondOk.IsMatch(cnd)) { err = "第 " + ln + " 行：条件里有无法识别的字符。\n " + cnd; return null; }
                    int dep = 0;
                    for (int q = 0; q < cnd.Length; q++)
                    {
                        if (cnd[q] == '(') dep++;
                        else if (cnd[q] == ')') { dep--; if (dep < 0) break; }
                    }
                    if (dep != 0) { err = "第 " + ln + " 行：条件的括号不配对。\n " + cnd; return null; }
                }
                else if (p.StartsWith("chain="))
                {
                    string v = p.Substring(6).Trim();
                    if (!Regex.IsMatch(v, @"^\d+$")) { err = "第 " + ln + " 行：chain= 后面必须是数字。"; return null; }
                    if (v == "1") chainOne = true;
                }
            }

            string cond = condOf(parts);
            bool isSun = key.StartsWith("actions.sunfury", StringComparison.OrdinalIgnoreCase);
            bool isSpl = key.StartsWith("actions.spellslinger", StringComparison.OrdinalIgnoreCase);
            if (!isSun && !isSpl && key.Equals("actions", StringComparison.OrdinalIgnoreCase))
            {
                // 顶层：L72 收尾弹幕 `if=fight_remains<gcd.max*2&buff.arcane_charge.stack=4`
                if (act.Equals("arcane_barrage", StringComparison.OrdinalIgnoreCase) && cond.IndexOf("fight_remains", StringComparison.OrdinalIgnoreCase) >= 0)
                    lineBarEnd = ln;
                continue;
            }
            if (!isSun && !isSpl) continue;

            if (isSpl)
            {
                // ===== 疾咒（Spellslinger）分支 =====
                if (act.Equals("prismatic_bolt", StringComparison.OrdinalIgnoreCase))
                {
                    if (cond.IndexOf("prev_gcd", StringComparison.OrdinalIgnoreCase) >= 0) { if (sPris == 0) sPris = ln; }
                    else if (sPris2 == 0) sPris2 = ln;
                }
                else if (act.Equals("arcane_barrage", StringComparison.OrdinalIgnoreCase))
                {
                    var m = Regex.Match(cond, @"buff\.arcane_salvo\.(?:react|stack)>=(\d+)", RegexOptions.IgnoreCase);
                    if (cond.IndexOf("overpowered_missiles", StringComparison.OrdinalIgnoreCase) >= 0) { if (sBarOm == 0) sBarOm = ln; }
                    else if (cond.IndexOf("buff.arcane_charge.stack>", StringComparison.OrdinalIgnoreCase) >= 0)
                    { if (sBarSt == 0) { sBarSt = ln; if (m.Success) spBarMin = int.Parse(m.Groups[1].Value); } }
                    else if (cond.IndexOf("prev_gcd.1.arcane_surge", StringComparison.OrdinalIgnoreCase) >= 0)
                    { if (sBarSurge == 0) { sBarSurge = ln; if (m.Success) spSurgeBarMin = int.Parse(m.Groups[1].Value); } }
                    else if (cond.IndexOf("active_enemies", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (sBarAoe == 0)
                        {
                            sBarAoe = ln;
                            // 双目标单独一档（active_enemies=2 & react>=22），>aoe_count 才是 >=20
                            var ms = Regex.Matches(cond, @"buff\.arcane_salvo\.(?:react|stack)>=(\d+)", RegexOptions.IgnoreCase);
                            var m2 = Regex.Match(cond, @"active_enemies=2\s*&\s*buff\.arcane_salvo\.(?:react|stack)>=(\d+)", RegexOptions.IgnoreCase);
                            if (m2.Success) spAoeBarMin2 = int.Parse(m2.Groups[1].Value);
                            if (ms.Count > 0) spAoeBarMin = int.Parse(ms[ms.Count - 1].Groups[1].Value);
                        }
                    }
                    else if (m.Success) { if (sBarSt == 0) { sBarSt = ln; spBarMin = int.Parse(m.Groups[1].Value); } }
                }
                else if (act.Equals("arcane_orb", StringComparison.OrdinalIgnoreCase))
                {
                    if (cond.IndexOf("active_enemies>=", StringComparison.OrdinalIgnoreCase) >= 0) { if (sOrbAoe == 0) sOrbAoe = ln; }
                    else if (sOrb == 0) sOrb = ln;
                }
                else if (act.Equals("arcane_blast", StringComparison.OrdinalIgnoreCase))
                {
                    var m = Regex.Match(cond, @"buff\.arcane_salvo\.(?:react|stack)>=(\d+)", RegexOptions.IgnoreCase);
                    if (m.Success) { if (sBlastHi == 0) { sBlastHi = ln; spBlastMin = int.Parse(m.Groups[1].Value); } }
                    else if (sBlast == 0) sBlast = ln;
                }
                else if (act.Equals("arcane_missiles", StringComparison.OrdinalIgnoreCase))
                {
                    if (sMissiles == 0) sMissiles = ln;
                    var m = Regex.Match(cond, @"buff\.arcane_salvo\.(?:react|stack)<(\d+)", RegexOptions.IgnoreCase);
                    if (m.Success) spMissileMax = int.Parse(m.Groups[1].Value);
                }
                continue;
            }

            if (act.Equals("arcane_missiles", StringComparison.OrdinalIgnoreCase))
            {
                if (lineMissiles == 0) lineMissiles = ln;
            }
            else if (act.Equals("prismatic_bolt", StringComparison.OrdinalIgnoreCase))
            {
                var m = Regex.Match(cond, @"buff\.arcane_salvo\.react=(\d+)", RegexOptions.IgnoreCase);
                if (cond.IndexOf("prev_gcd", StringComparison.OrdinalIgnoreCase) >= 0 || m.Success)
                {
                    if (linePris == 0) { linePris = ln; if (m.Success) prismSalvo = int.Parse(m.Groups[1].Value); }
                }
                else if (linePris2 == 0) linePris2 = ln;
            }
            else if (act.Equals("arcane_barrage", StringComparison.OrdinalIgnoreCase))
            {
                var m = Regex.Match(cond, @"buff\.arcane_salvo\.react>=(\d+)", RegexOptions.IgnoreCase);
                if (cond.IndexOf("buff.arcane_soul.up", StringComparison.OrdinalIgnoreCase) >= 0) { if (lineBarSoul == 0) lineBarSoul = ln; }
                else if (cond.IndexOf("touch_of_the_magi.ready", StringComparison.OrdinalIgnoreCase) >= 0) { if (lineBarTotm == 0) lineBarTotm = ln; }
                else if (cond.IndexOf("overpowered_missiles", StringComparison.OrdinalIgnoreCase) >= 0) { if (lineBarOm == 0) lineBarOm = ln; }
                else if (cond.IndexOf("active_enemies>=", StringComparison.OrdinalIgnoreCase) >= 0)
                { if (lineBarAoe == 0) { lineBarAoe = ln; if (m.Success) aoeBarMin = int.Parse(m.Groups[1].Value); } }
                else if (m.Success)
                { if (lineBarSt == 0) { lineBarSt = ln; barrageMin = int.Parse(m.Groups[1].Value); } }
            }
            else if (act.Equals("arcane_blast", StringComparison.OrdinalIgnoreCase))
            {
                var m = Regex.Match(cond, @"buff\.arcane_salvo\.react>=(\d+)", RegexOptions.IgnoreCase);
                if (m.Success) { if (lineBlastHi == 0) { lineBlastHi = ln; blastMin = int.Parse(m.Groups[1].Value); } }
                else if (lineBlast == 0) lineBlast = ln;
            }
            else if (act.Equals("arcane_orb", StringComparison.OrdinalIgnoreCase))
            {
                if (cond.IndexOf("buff.arcane_charge.stack<3", StringComparison.OrdinalIgnoreCase) >= 0 || lineOrb == 0) lineOrb = ln;
            }
            else if (act.Equals("arcane_pulse", StringComparison.OrdinalIgnoreCase))
            {
                if (linePulse == 0) linePulse = ln;
                var mp = Regex.Match(cond, @"buff\.arcane_salvo\.react<(\d+)", RegexOptions.IgnoreCase);
                if (mp.Success) pulseMax = int.Parse(mp.Groups[1].Value);
            }
        }

        if (nAct == 0) { err = "APL 里没有任何可执行动作行。"; return null; }
        if (lineMissiles == 0) { err = "没有找到 arcane_missiles（奥术飞弹）行，无法判定循环。"; return null; }
        if (lineBarSt == 0) { err = "没有找到带 buff.arcane_salvo.react>=N 的 arcane_barrage（奥术弹幕）行。"; return null; }
        if (barrageMin <= 0 || barrageMin > 30) { err = "弹幕阈值必须是 1~30（读到 " + barrageMin + "）。"; return null; }
        if (prismSalvo <= 0) prismSalvo = 30;
        if (blastMin <= 0) blastMin = 20;
        if (aoeBarMin <= 0) aoeBarMin = 22;

        cfg.SalvoCap = prismSalvo;
        cfg.MissileMax = prismSalvo;
        cfg.BarrageMin = barrageMin;
        cfg.BlastMin = blastMin;
        cfg.AoeBarrageMin = aoeBarMin;
        cfg.PulseMax = pulseMax;
        cfg.PrismSalvo = prismSalvo;
        cfg.Aoe = lineBarAoe > 0;
        cfg.Chain = chainOne;
        cfg.LineMissiles = lineMissiles;
        cfg.LinePrismatic = linePris > 0 ? linePris : lineMissiles;
        cfg.LinePrism2 = linePris2 > 0 ? linePris2 : cfg.LinePrismatic;
        cfg.LineBarrageSoul = lineBarSoul > 0 ? lineBarSoul : lineBarSt;
        cfg.LineBarrageTotm = lineBarTotm > 0 ? lineBarTotm : lineBarSt;
        cfg.LineBarrageOm = lineBarOm > 0 ? lineBarOm : lineBarSt;
        cfg.LineBarrage = lineBarSt;
        cfg.LineBarragePrev = lineBarSt;
        cfg.LineBarrageAoe = lineBarAoe > 0 ? lineBarAoe : lineBarSt;
        cfg.LineBlastHi = lineBlastHi > 0 ? lineBlastHi : lineBlast;
        cfg.LineOrb = lineOrb > 0 ? lineOrb : lineBarSt;
        cfg.LineBlast = lineBlast > 0 ? lineBlast : lineBarSt;
        cfg.LinePulse = linePulse;
        cfg.LineBarrageEnd = lineBarEnd > 0 ? lineBarEnd : lineBarSt;
        // 疾咒（Spellslinger）分支（APL 里没有这一套时退回到日怒行号，避免 0）
        if (spBarMin <= 0) spBarMin = 24;
        if (spAoeBarMin <= 0) spAoeBarMin = 20;
        if (spAoeBarMin2 <= 0) spAoeBarMin2 = spAoeBarMin;
        if (spSurgeBarMin <= 0) spSurgeBarMin = 15;
        if (spBlastMin <= 0) spBlastMin = 16;
        if (spMissileMax <= 0) spMissileMax = 20;
        cfg.SPris = sPris > 0 ? sPris : cfg.LinePrismatic;
        cfg.SBarOm = sBarOm > 0 ? sBarOm : cfg.LineBarrageOm;
        cfg.SBarSurge = cfg.LineBarrage;
        cfg.SBarSt = sBarSt > 0 ? sBarSt : cfg.LineBarrage;
        cfg.SBarAoe = sBarAoe > 0 ? sBarAoe : cfg.LineBarrageAoe;
        cfg.SOrbAoe = sOrbAoe > 0 ? sOrbAoe : cfg.SBarSt;
        cfg.SBlastHi = sBlastHi > 0 ? sBlastHi : (sBlast > 0 ? sBlast : cfg.LineBlast);
        cfg.SMissiles = sMissiles > 0 ? sMissiles : cfg.LineMissiles;
        cfg.SPris2 = sPris2 > 0 ? sPris2 : cfg.SPris;
        cfg.SOrb = sOrb > 0 ? sOrb : cfg.LineOrb;
        cfg.SBlast = sBlast > 0 ? sBlast : cfg.LineBlast;
        cfg.SpBarMin = spBarMin;
        cfg.SpAoeBarMin = spAoeBarMin;
        cfg.SpAoeBarMin2 = spAoeBarMin2;
        cfg.SpSurgeBarMin = spSurgeBarMin;
        cfg.SpBlastMin = spBlastMin;
        cfg.SpMissileMax = spMissileMax;
        cfg.AoeCount = 5;   // variable.aoe_count = 2+(3*talent.spellfire_spheres)，按点亮 spellfire_spheres 取 5
        return cfg;
    }

    static string condOf(string[] parts)
    {
        for (int i = 1; i < parts.Length; i++)
        {
            string p = parts[i].Trim();
            if (p.StartsWith("if=")) return p.Substring(3);
        }
        return "";
    }
}
