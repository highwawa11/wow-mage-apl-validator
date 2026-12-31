// 冰法 12.2 APL 文本：默认内容与桌面 12.2冰v1.txt 逐行一致
using System;
using System.Collections.Generic;

static class AplDoc
{
    public const string DefaultText = @"# 凜冽寒风 - Frost - 2026-12-13 20:13 - /Fyrakk
# SimC Addon 12.1.7-01
# WoW 12.2.0.71371, TOC 120200
# Requires SimulationCraft 1000-01 or newer

mage=""凜冽寒风""
level=90
race=tauren
region=
server=fyrakk
role=spell
professions=tailoring=100/inscription=100
spec=frost
# loot_spec=frost

talents=CAEACuQjhmRunXnGhedWyOmfMZGGLzMzsMMjYmZGzMzMzmZmZMjZgAAAzMzssMz0GAAsBAAA2AstMmZmZY2GGzwCAAAzsBMDMgZwwA

# Saved Loadout: 霜火AOE
# talents=CAEACuQjhmRunXnGhedWyOmfMZGGLzMzsMMDMzMjZmZmZzMzMGzMzyMmZWmFAwMzMLLzMWAAgNAAAAAbLjZmZGmtZMzMsAAAwMbzMYGYAD8BMA
# Saved Loadout: 疾咒顺劈
# talents=CAEACuQjhmRunXnGhedWyOmfMZGGLzMzsMMDMzMjxMmZxMzMzMmBAAAmZmZZZmxGAAsBAAA2AstMmZmZYWmHwYGWAAAYmFgZgBMDGGA
# Saved Loadout: 疾咒AOE
# talents=CAEACuQjhmRunXnGhedWyOmfMZGGLzMzsMMDMzMjZmZmZzMzwMmBAAAmZmZZZmxGAAsBAAAWAstMmZmZY2GGzMWAAAYmNgZgBMDGGA
# Saved Loadout: 疾咒单体
# talents=CAEACuQjhmRunXnGhedWyOmfMZGGLzMzsMMDMzMjxMmZzMzMzMmBAAAmZmZZZmxGAAsBAAA2AstMmZmZYWmHwYGWAAAYmFgZgBMDGGA
# Saved Loadout: 霜火冰
# talents=CAEACuQjhmRunXnGhedWyOmfMZGGLzMzsMMDMzMjxMmZzMzMzYmZWmxMzysAAmZmZZZmxCAAsBAAA2AstMmZmZw2MGzYbBAAgZ2mZwMwAGYYA

omnium_talents=136815:1/136817:1/136823:1/136822:1/141198:1/141201:1/141294:1

# Default consumables
potion=potion_of_recklessness_2
flask=flask_of_the_shattered_sun_2
food=silvermoon_parade
augmentation=void_touched
temporary_enchant=main_hand:thalassian_phoenix_oil_2

# This default action priority list is automatically created based on your character.
# It is a attempt to provide you with a action list that is both simple and practicable,
# while resulting in a meaningful and good simulation. It may not result in the absolutely highest possible dps.
# Feel free to edit, adapt and improve it to your own needs.
# SimulationCraft is always looking for updates and improvements to the default action lists.

# Executed before combat begins. Accepts non-harmful actions only.
actions.precombat=arcane_intellect
actions.precombat+=/snapshot_stats
actions.precombat+=/summon_water_elemental
# Blizzard is only used as a precast when it is also hardcasted in the regular rotation at the given number of enemies.
actions.precombat+=/blizzard,if=talent.frostfire_bolt&active_enemies>=(8-3*talent.freezing_winds-2*talent.freezing_rain)|!talent.frostfire_bolt&active_enemies>=(7-2*talent.freezing_winds-2*talent.freezing_rain)
actions.precombat+=/glacial_spike
actions.precombat+=/frostbolt

# Executed every time the actor is available.
actions=call_action_list,name=cds
actions+=/run_action_list,name=frostfire,if=talent.frostfire_bolt
actions+=/run_action_list,name=spellslinger

# Frostfire uses potions, items and racials after Frozen Orb, Comet Storm or Glacial Spike, or together with Ray of Frost.
actions.cds=variable,name=ff_trinket_timing,value=talent.frostfire_bolt&(fight_remains<15|prev_gcd.1.frozen_orb|prev_gcd.1.comet_storm|prev_gcd.1.glacial_spike|cooldown.ray_of_frost.charges>=1&debuff.freezing.react<12&buff.fingers_of_frost.react<2&buff.icicles.react<5&(!buff.frostfire_empowerment.react|active_enemies<=2)&(!buff.brain_freeze.react|buff.thermal_void.up))
# Spellslinger uses potions, items and racials after Frozen Orb or together with Ray of Frost.
actions.cds+=/variable,name=ss_trinket_timing,value=!talent.frostfire_bolt&(fight_remains<15|prev_gcd.1.frozen_orb|time>1.5&cooldown.ray_of_frost.charges>=1&debuff.freezing.react<6&!buff.fingers_of_frost.react&buff.icicles.react<=3&(!buff.brain_freeze.react|buff.thermal_void.up))
# Externals.
actions.cds+=/invoke_external_buff,name=power_infusion,if=buff.power_infusion.down&(variable.ff_trinket_timing|variable.ss_trinket_timing)
# Racials.
actions.cds+=/blood_fury,if=variable.ff_trinket_timing|variable.ss_trinket_timing
actions.cds+=/berserking,if=variable.ff_trinket_timing|variable.ss_trinket_timing
actions.cds+=/fireblood,if=variable.ff_trinket_timing|variable.ss_trinket_timing
actions.cds+=/ancestral_call,if=variable.ff_trinket_timing|variable.ss_trinket_timing
# Flat-damage on-use trinkets are used immediately, after Potion of Recklessness on combat start.
actions.cds+=/use_item,name=font_of_venomous_rage,if=cooldown.potion.remains|!potion.potion_of_recklessness
actions.cds+=/use_item,name=vexhuls_everflowing_gland,if=cooldown.potion.remains|!potion.potion_of_recklessness
# Haste trinkets are used after using potion (of recklessness). Crit trinkets are used before using potion. Mastery trinkets are used after using potion if Crit is your highest secondary stat, and before otherwise.
actions.cds+=/use_item,name=nevermelting_ice_crystal,if=variable.ff_trinket_timing|variable.ss_trinket_timing
actions.cds+=/use_item,name=freightrunners_flask,if=variable.ff_trinket_timing|variable.ss_trinket_timing
actions.cds+=/use_item,name=vaelgors_final_stare,if=(variable.ff_trinket_timing|variable.ss_trinket_timing)&(stat.haste_rating>stat.crit_rating|stat.versatility_rating>stat.crit_rating)
actions.cds+=/potion,if=variable.ff_trinket_timing|variable.ss_trinket_timing|(trinket.font_of_venomous_rage.cooldown.ready|trinket.vexhuls_everflowing_gland.cooldown.ready)&potion.potion_of_recklessness|fight_remains<35|time<3
actions.cds+=/use_item,name=vaelgors_final_stare,if=variable.ff_trinket_timing|variable.ss_trinket_timing
actions.cds+=/use_item,name=vile_vial_of_volatile_venom,if=variable.ff_trinket_timing|variable.ss_trinket_timing
actions.cds+=/use_items
actions.cds+=/use_item,name=hex_lords_dooming_idol,if=variable.ff_trinket_timing|variable.ss_trinket_timing
# Frostfire Opener: precast Frostfire Bolt/Blizzard --> Ray of Frost --> Flurry --> Frozen Orb.
actions.cds+=/ray_of_frost,if=talent.frostfire_bolt,interrupt_if=active_enemies>=2&tick_time>gcd.remains&(!talent.crystalline_refraction|talent.crystalline_refraction&buff.fingers_of_frost.react=2),interrupt_global=1,interrupt_immediate=1,line_cd=9999
actions.cds+=/flurry,if=talent.frostfire_bolt&talent.wintertide,line_cd=9999
actions.cds+=/frozen_orb,if=talent.frostfire_bolt,line_cd=9999
actions.cds+=/flurry,if=!talent.frostfire_bolt&talent.wintertide,line_cd=9999
actions.cds+=/frozen_orb,if=!talent.frostfire_bolt,line_cd=9999
actions.cds+=/ice_lance,if=!talent.frostfire_bolt,line_cd=9999
actions.cds+=/ray_of_frost,if=!talent.frostfire_bolt,line_cd=9999
actions.cds+=/ray_of_frost,if=fight_remains<12|charges=2,interrupt_if=talent.frostfire_bolt&active_enemies>=3&tick_time>gcd.remains&(!talent.crystalline_refraction|talent.crystalline_refraction&buff.fingers_of_frost.react=2),interrupt_global=1,interrupt_immediate=1
actions.cds+=/comet_storm,if=fight_remains<8

actions.frostfire=glacial_spike,if=buff.glacial_spike.react
actions.frostfire+=/frozen_orb,if=buff.thermal_void.down|active_enemies>=5
actions.frostfire+=/ray_of_frost,if=!talent.hand_of_frost_4,target_if=min:debuff.freezing.stack,interrupt_if=active_enemies>=3&tick_time>gcd.remains&(!talent.crystalline_refraction|talent.crystalline_refraction&buff.fingers_of_frost.react=2),interrupt_global=1,interrupt_immediate=1
actions.frostfire+=/comet_storm
actions.frostfire+=/flurry,if=buff.brain_freeze.react&buff.thermal_void.down
actions.frostfire+=/ice_lance,if=buff.fingers_of_frost.react=2
actions.frostfire+=/blizzard,if=active_enemies>=3&buff.freezing_rain.up
actions.frostfire+=/ice_lance,if=buff.fingers_of_frost.react&buff.thermal_void.up
actions.frostfire+=/ice_lance,if=debuff.freezing.stack>=11
actions.frostfire+=/flurry,if=cooldown_react
actions.frostfire+=/ray_of_frost,if=active_enemies<=2|!buff.frostfire_empowerment.react
actions.frostfire+=/frostbolt
actions.frostfire+=/call_action_list,name=movement

actions.movement=any_blink,if=movement.distance>5
actions.movement+=/blizzard,if=buff.freezing_rain.up
actions.movement+=/ice_nova,if=talent.cone_of_frost
actions.movement+=/cone_of_cold,if=talent.cone_of_frost
actions.movement+=/ice_lance

actions.spellslinger=frozen_orb,if=buff.thermal_void.down
actions.spellslinger+=/flurry,if=buff.brain_freeze.react&buff.thermal_void.down
actions.spellslinger+=/ice_lance,if=buff.fingers_of_frost.react=2
actions.spellslinger+=/glacial_spike
# These Glacial Spike conditions prevent super-human behaviour. Chaincasting 4p proccs as GS --> X --> GS --> X is reasonable, as long as the cast time/gcd of X is longer than 1 second.
actions.spellslinger+=/blizzard,if=active_enemies>=5&buff.freezing_rain.up
actions.spellslinger+=/ice_lance,if=(debuff.freezing.stack>11|buff.fingers_of_frost.react)&buff.thermal_void.up
actions.spellslinger+=/ice_lance,if=(debuff.freezing.stack>5|buff.fingers_of_frost.react)&buff.thermal_void.down
# This Ray of Frost optimization improves ressource overflow slightly. It is neutral in AoE.
actions.spellslinger+=/flurry,if=cooldown_react
actions.spellslinger+=/blizzard,if=active_enemies>=4
actions.spellslinger+=/ray_of_frost,if=(buff.icicles.react<=2|active_enemies>=3)&cooldown.frozen_orb.remains>6,target_if=min:debuff.freezing.stack
actions.spellslinger+=/frostbolt
actions.spellslinger+=/call_action_list,name=movement

# Fury's Smoldering Hood (380)
head=,id=281865,enchant_id=7991,gem_id=240908,bonus_id=12902/13335/13918/40/13898/13933/13897,content_tuning=807
# 晶链磁石 (380)
neck=,id=133364,gem_id=240967,bonus_id=12902/13440/40/13668,content_tuning=483
# Fury's Vengeful Breath (380)
shoulder=,id=281863,enchant_id=7973,bonus_id=12902/13335/13920/40/13934,content_tuning=807
# 铥序原生披风 (389)
back=,id=288780,bonus_id=13955/14052/13958/13960/13974,content_tuning=483
# Fury's Scalewoven Robes (380)
chest=,id=281868,enchant_id=7987,bonus_id=12902/13335/13916/40/13933,content_tuning=807
# 活化锁镣 (380)
wrist=,id=193792,bonus_id=12902/13440/40/13898/13974,content_tuning=483
# 殉难者的手套 (376)
hands=,id=239653,bonus_id=12214/13667/12497/14087/14097/8960/12384/8795/14089,content_tuning=3615,crafted_stats=49/40,crafting_quality=5
# Fury's Impeccable Sash (380)
waist=,id=281862,gem_id=240898,bonus_id=12902/13335/40/13898/13897,content_tuning=807
# Fury's Plated Trousers (380)
legs=,id=281864,enchant_id=7935,bonus_id=12902/13335/13919/40/13933,content_tuning=807
# Footwraps of the Ceaseless Eclipse (389)
feet=,id=282440,enchant_id=8019,bonus_id=40/13974/13335/13955,content_tuning=483
# 至臻巧思指环 (389)
finger1=,id=285241,enchant_id=7967,gem_id=240890,bonus_id=13955/14052/13954/13962/13668,content_tuning=483
# 永恒哨兵的戒指 (380)
finger2=,id=193804,enchant_id=7967,gem_id=240908,bonus_id=12902/13440/40/13668,content_tuning=483
# 先驱的星蚀玛瑙 (389)
trinket1=,id=282514,bonus_id=40/13335/13955,content_tuning=883
# 共鸣回响裂片 (380)
trinket2=,id=282513,bonus_id=40/13335/12902,content_tuning=883
# Ulvenar, the Stellar Locus (389)
main_hand=,id=282530,enchant_id=8689,bonus_id=40/13335/13955,content_tuning=483

";

    public static Cfg Parse(string text, string source, out string err)
    {
        return AplParser.Parse(text, source, out err);
    }
}
