
globals
integer O13548=0
location O11420=null
integer O13661=0
unit array O5725
unit O6723=null
item O7298=null
real array O5800
real array O5902
real array O5950
integer O13723=0
unit array O6015
location O11522=null
location O11568=null
boolean O11709=false
group O7516=null
force O7414=null
integer O13769=0
string array O6078
integer O13820=0
force O7464=null
boolean O11829=false
integer array O6195
boolean O11892=false
dialog O12953=null
button O13263=null
button O13312=null
button O13342=null
button O13354=null
unit array O6242
integer O13921=0
boolean O11933=false
real O14130=0
unit O6793=null
unit O6853=null
player O6622=null
dialog O13004=null
button array O6340
button O13424=null
dialog O13116=null
button O13519=null
button O13527=null
dialog O13160=null
button array O6468
dialog array O6530
integer O13922=0
dialog O13170=null
boolean O11935=false
dialog O13228=null
dialog O13253=null
boolean O12053=false
integer O14031=0
rect O11583=null
rect O11690=null
sound O12079=null
sound O12196=null
sound O12305=null
sound O12314=null
sound O12324=null
sound O12368=null
sound O12420=null
sound O12542=null
sound O12608=null
sound O12678=null
sound O12787=null
sound O12871=null
sound O12872=null
trigger O7559=null
trigger O7678=null
trigger O7759=null
trigger O7844=null
trigger O7956=null
trigger O8044=null
trigger O8086=null
trigger O8154=null
trigger O8268=null
trigger O8300=null
trigger O8351=null
trigger O8384=null
trigger O8410=null
trigger O8411=null
trigger O8496=null
trigger O8623=null
trigger O8749=null
trigger O8875=null
trigger O8993=null
trigger O9019=null
trigger O9111=null
trigger O9187=null
trigger O9295=null
trigger O9380=null
trigger O9424=null
trigger O9530=null
trigger O9598=null
trigger O9637=null
trigger O9733=null
trigger O9783=null
trigger O9812=null
trigger O9912=null
trigger O9947=null
trigger O10056=null
trigger O10061=null
trigger O10184=null
trigger O10229=null
trigger O10265=null
unit O6978=null
trigger O10270=null
trigger O10289=null
trigger O10416=null
trigger O10480=null
trigger O10578=null
trigger O10614=null
trigger O10641=null
trigger O10690=null
trigger O10741=null
trigger O10867=null
trigger O10880=null
trigger O10911=null
trigger O10991=null
trigger O11075=null
trigger O11160=null
trigger O11286=null
trigger O11351=null
endglobals
function O14260 takes nothing returns nothing
local integer O14068=0
set O13548=11
set O13661=0
set O14068=0
loop
exitwhen(O14068>1)
set O5800[O14068] =0
set O14068=O14068+1
endloop
set O14068=0
loop
exitwhen(O14068>1)
set O5902[O14068] =0
set O14068=O14068+1
endloop
set O14068=0
loop
exitwhen(O14068>1)
set O5950[O14068] =0
set O14068=O14068+1
endloop
set O13723=0
set O11709=false
set O7516=CreateGroup()
set O7414=CreateForce()
set O13769=1
set O14068=0
loop
exitwhen(O14068>1)
set O6078[O14068] =""
set O14068=O14068+1
endloop
set O13820=2
set O7464=CreateForce()
set O11829=false
set O14068=0
loop
exitwhen(O14068>1)
set O6195[O14068] =0
set O14068=O14068+1
endloop
set O11892=false
set O12953=DialogCreate()
set O13921=0
set O11933=false
set O14130=0
set O13004=DialogCreate()
set O13116=DialogCreate()
set O13160=DialogCreate()
set O14068=0
loop
exitwhen(O14068>1)
set O6530[O14068] =DialogCreate()
set O14068=O14068+1
endloop
set O13922=1
set O13170=DialogCreate()
set O11935=false
set O13228=DialogCreate()
set O13253=DialogCreate()
set O12053=false
set O14031=0
endfunction
function O14386 takes nothing returns nothing
set O12079=CreateSound("Sound\\Interface\\GoodJob.wav",false,false,false,10,10,"")
call SetSoundParamsFromLabel(O12079,"GoodJob")
call SetSoundDuration(O12079,2548)
set O12196=CreateSound("war3mapImported\\headshot.wav",false,false,false,10,10,"")
call SetSoundDuration(O12196,1277)
call SetSoundChannel(O12196,0)
call SetSoundVolume(O12196,127)
call SetSoundPitch(O12196,1.0)
set O12305=CreateSound("war3mapImported\\prepare.wav",false,false,false,10,10,"")
call SetSoundDuration(O12305,1202)
call SetSoundChannel(O12305,0)
call SetSoundVolume(O12305,127)
call SetSoundPitch(O12305,1.0)
set O12314=CreateSound("war3mapImported\\killingspree.wav",false,false,false,10,10,"")
call SetSoundDuration(O12314,1849)
call SetSoundChannel(O12314,0)
call SetSoundVolume(O12314,127)
call SetSoundPitch(O12314,1.0)
set O12324=CreateSound("war3mapImported\\multikill.wav",false,false,false,10,10,"")
call SetSoundDuration(O12324,1924)
call SetSoundChannel(O12324,0)
call SetSoundVolume(O12324,127)
call SetSoundPitch(O12324,1.0)
set O12368=CreateSound("war3mapImported\\unstoppable.wav",false,false,false,10,10,"")
call SetSoundDuration(O12368,1962)
call SetSoundChannel(O12368,0)
call SetSoundVolume(O12368,127)
call SetSoundPitch(O12368,1.0)
set O12420=CreateSound("war3mapImported\\ultrakill.wav",false,false,false,10,10,"")
call SetSoundDuration(O12420,1991)
call SetSoundChannel(O12420,0)
call SetSoundVolume(O12420,127)
call SetSoundPitch(O12420,1.0)
set O12542=CreateSound("war3mapImported\\godlike.wav",false,false,false,10,10,"")
call SetSoundDuration(O12542,1451)
call SetSoundChannel(O12542,0)
call SetSoundVolume(O12542,127)
call SetSoundPitch(O12542,1.0)
set O12608=CreateSound("war3mapImported\\firstblood.wav",false,false,false,10,10,"")
call SetSoundDuration(O12608,1483)
call SetSoundChannel(O12608,0)
call SetSoundVolume(O12608,127)
call SetSoundPitch(O12608,1.0)
set O12678=CreateSound("war3mapImported\\humiliation.wav",false,false,false,10,10,"")
call SetSoundDuration(O12678,1764)
call SetSoundChannel(O12678,0)
call SetSoundVolume(O12678,127)
call SetSoundPitch(O12678,1.0)
set O12787=CreateSound("war3mapImported\\monsterkill.wav",false,false,false,10,10,"")
call SetSoundDuration(O12787,4104)
call SetSoundChannel(O12787,0)
call SetSoundVolume(O12787,127)
call SetSoundPitch(O12787,1.0)
set O12871=CreateSound("war3mapImported\\goku_kamehameha1.wav",false,false,false,10,10,"")
call SetSoundDuration(O12871,2762)
call SetSoundChannel(O12871,0)
call SetSoundVolume(O12871,127)
call SetSoundPitch(O12871,1.0)
set O12872=CreateSound("war3mapImported\\goku_kamehameha3.wav",false,false,false,10,10,"")
call SetSoundDuration(O12872,1693)
call SetSoundChannel(O12872,0)
call SetSoundVolume(O12872,127)
call SetSoundPitch(O12872,1.0)
endfunction
function O14426 takes nothing returns nothing
local player O6708=Player(PLAYER_NEUTRAL_PASSIVE)
local unit O7021
local integer O14106
local trigger O11402
local real O14200
set O6978=CreateUnit(O6708,'hpea', -2037.3,1984.6,127.470)
endfunction
function O14552 takes nothing returns nothing
endfunction
function O14634 takes nothing returns nothing
endfunction
function O14677 takes nothing returns nothing
call O14552( )
call O14426( )
call O14634( )
endfunction
function O14763 takes nothing returns nothing
local weathereffect O12919
set O11583=Rect( -576.0, -704.0,576.0,672.0)
set O11690=Rect(1984.0,1888.0,2016.0,2016.0)
endfunction
function O14838 takes nothing returns nothing
call SetPlayerTechResearchedSwap('R000',1,GetEnumPlayer() )
endfunction
function O14849 takes nothing returns nothing
set O11420=Location(0,0)
call SetPlayerOnScoreScreenBJ(false,Player(11) )
call TriggerExecute(O7678)
call FogEnableOff( )
call FogMaskEnableOff( )
call TriggerSleepAction(0.00)
call TriggerExecute(O10270)
call ForForce(GetPlayersAll(),function O14838)
endfunction
function O14894 takes nothing returns nothing
set O7559=CreateTrigger( )
call TriggerAddAction(O7559,function O14849)
endfunction
function O14932 takes nothing returns boolean
return(GetConvertedPlayerId(GetFilterPlayer()) <=O13548)
endfunction
function O15010 takes nothing returns boolean
return(GetPlayerSlotState(GetFilterPlayer()) ==PLAYER_SLOT_STATE_PLAYING)
endfunction
function O15071 takes nothing returns boolean
return GetBooleanAnd(O14932(),O15010() )
endfunction
function O15088 takes nothing returns boolean
if( (GetPlayerSlotState(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_SLOT_STATE_PLAYING) )then
return true
endif
if( (CountPlayersInForceBJ(O7414) <=1) )then
return true
endif
return false
endfunction
function O15201 takes nothing returns boolean
if( (GetPlayerController(ConvertedPlayer(GetForLoopIndexA())) ==MAP_CONTROL_COMPUTER) )then
return true
endif
if( (CountPlayersInForceBJ(O7414) <=1) )then
return true
endif
return false
endfunction
function O15266 takes nothing returns boolean
if(not O15201() )then
return false
endif
return true
endfunction
function O15320 takes nothing returns boolean
if(not O15088() )then
return false
endif
return true
endfunction
function O15390 takes nothing returns nothing
call ForceClear(O7464)
set O7414=GetPlayersMatching(Condition(function O15071))
set bj_forLoopAIndex=1
set bj_forLoopAIndexEnd=O13548
loop
exitwhen bj_forLoopAIndex>bj_forLoopAIndexEnd
if(O15320() )then
call ForceAddPlayerSimple(ConvertedPlayer(GetForLoopIndexA()),O7464)
call CreateNUnitsAtLoc(1,'hmpr',ConvertedPlayer(GetForLoopIndexA()),GetPlayerStartLocationLoc(ConvertedPlayer(GetForLoopIndexA())),AngleBetweenPoints(GetPlayerStartLocationLoc(ConvertedPlayer(GetForLoopIndexA())),O11420) )
set O5725[GetForLoopIndexA()] =GetLastCreatedUnit()
call SelectUnitForPlayerSingle(GetLastCreatedUnit(),ConvertedPlayer(GetForLoopIndexA()) )
call AddSpecialEffectTargetUnitBJ("origin",GetLastCreatedUnit(),"Abilities\\Spells\\Other\\Awaken\\Awaken.mdl")
call DestroyEffectBJ(GetLastCreatedEffectBJ() )
call TriggerExecute(O7759)
call TriggerRegisterUnitEvent(O8268,GetLastCreatedUnit(),EVENT_UNIT_DAMAGED)
call GroupAddUnitSimple(GetLastCreatedUnit(),O7516)
if(O15266() )then
call EnableTrigger(O8384)
else
endif
else
endif
set bj_forLoopAIndex=bj_forLoopAIndex+1
endloop
call DestroyForce(O7414)
endfunction
function O15441 takes nothing returns nothing
set O7678=CreateTrigger( )
call TriggerAddAction(O7678,function O15390)
endfunction
function O15464 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_RED) )then
return false
endif
return true
endfunction
function O15504 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_BLUE) )then
return false
endif
return true
endfunction
function O15586 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_CYAN) )then
return false
endif
return true
endfunction
function O15646 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_PURPLE) )then
return false
endif
return true
endfunction
function O15769 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_YELLOW) )then
return false
endif
return true
endfunction
function O15892 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_ORANGE) )then
return false
endif
return true
endfunction
function O16016 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_GREEN) )then
return false
endif
return true
endfunction
function O16017 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_PINK) )then
return false
endif
return true
endfunction
function O16123 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_LIGHT_GRAY) )then
return false
endif
return true
endfunction
function O16207 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_LIGHT_BLUE) )then
return false
endif
return true
endfunction
function O16267 takes nothing returns boolean
if(not(GetPlayerColor(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_COLOR_AQUA) )then
return false
endif
return true
endfunction
function O16295 takes nothing returns nothing
if(O15464() )then
set O6078[GetForLoopIndexA()] = ("|c00ff0303"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O15504() )then
set O6078[GetForLoopIndexA()] = ("|c000042ff"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O15586() )then
set O6078[GetForLoopIndexA()] = ("|c001ce6b9"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O15646() )then
set O6078[GetForLoopIndexA()] = ("|c00540081"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O15769() )then
set O6078[GetForLoopIndexA()] = ("|c00fffc01"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O15892() )then
set O6078[GetForLoopIndexA()] = ("|c00feba0e"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O16016() )then
set O6078[GetForLoopIndexA()] = ("|c0020c000"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O16017() )then
set O6078[GetForLoopIndexA()] = ("|c00e55bb0"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O16123() )then
set O6078[GetForLoopIndexA()] = ("|c00959697"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O16207() )then
set O6078[GetForLoopIndexA()] = ("|c007ebff1"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
if(O16267() )then
set O6078[GetForLoopIndexA()] = ("|c00106246"+ (GetPlayerName(ConvertedPlayer(GetForLoopIndexA())) +"|r") )
else
endif
endfunction
function O16380 takes nothing returns nothing
set O7759=CreateTrigger( )
call TriggerAddAction(O7759,function O16295)
endfunction
function O16382 takes nothing returns nothing
call DialogSetMessageBJ(O12953,"TRIGSTR_052")
call DialogAddButtonBJ(O12953,"TRIGSTR_053")
set O13263=GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O12953,"TRIGSTR_054")
set O13312=GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O12953,"TRIGSTR_055")
set O13342=GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O12953,"TRIGSTR_056")
set O13354=GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O12953,"TRIGSTR_074")
set O13424=GetLastCreatedButtonBJ()
call DialogDisplayBJ(true,O12953,Player(0) )
call DisableTrigger(GetTriggeringTrigger() )
endfunction
function O16395 takes nothing returns nothing
set O7844=CreateTrigger( )
call TriggerAddAction(O7844,function O16382)
endfunction
function O16436 takes nothing returns boolean
return(GetClickedButtonBJ() ==O13263)
endfunction
function O16561 takes nothing returns boolean
return(GetClickedButtonBJ() ==O13312)
endfunction
function O16607 takes nothing returns boolean
return(GetClickedButtonBJ() ==O13342)
endfunction
function O16711 takes nothing returns boolean
return(GetClickedButtonBJ() ==O13354)
endfunction
function O16744 takes nothing returns boolean
return(GetClickedButtonBJ() ==O13424)
endfunction
function O16753 takes nothing returns nothing
if(O16436() )then
set O13820=2
else
call DoNothing( )
endif
if(O16561() )then
set O13820=4
else
call DoNothing( )
endif
if(O16607() )then
set O13820=6
else
call DoNothing( )
endif
if(O16711() )then
set O13820=8
else
call DoNothing( )
endif
if(O16744() )then
set O13820=30
else
call DoNothing( )
endif
call ConditionalTriggerExecute(O10480)
call DisplayTextToForce(GetPlayersAll(), ( (GetPlayerName(Player(0)) +" ") + (I2S(O13820) +" points needed for victory.") ) )
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_045")
endfunction
function O16868 takes nothing returns nothing
set O7956=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O7956,O12953)
call TriggerAddAction(O7956,function O16753)
endfunction
function O16878 takes nothing returns nothing
call PlaySoundBJ(O12305)
call EnableTrigger(O9380)
set O11892=false
call ShowUnitShow(O6723)
call SetUnitAnimation(O6723,"birth")
call QueueUnitAnimationBJ(O6723,"stand")
call PolledWait(9.00)
set O11709=true
call IssueTargetOrderBJ(O6723,"deathcoil",GroupPickRandomUnit(O7516) )
call PolledWait(5.00)
call SetUnitAnimation(O6723,"death")
call TriggerExecute(O8300)
call EnableTrigger(O8496)
endfunction
function O16974 takes nothing returns nothing
set O8044=CreateTrigger( )
call TriggerAddAction(O8044,function O16878)
endfunction
function O17098 takes nothing returns boolean
if(not(GetIssuedOrderIdBJ() ==String2OrderIdBJ("smart") ) )then
return false
endif
return true
endfunction
function O17171 takes nothing returns nothing
call IssueTargetOrderBJ(GetOrderedUnit(),"deathcoil",GetOrderTargetUnit() )
endfunction
function O17245 takes nothing returns nothing
set O8086=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O8086,EVENT_PLAYER_UNIT_ISSUED_TARGET_ORDER)
call TriggerAddCondition(O8086,Condition(function O17098) )
call TriggerAddAction(O8086,function O17171)
endfunction
function O17343 takes nothing returns boolean
if(not(GetSpellAbilityId() =='A000') )then
return false
endif
return true
endfunction
function O17352 takes nothing returns nothing
call CameraSetEQNoiseForPlayer(GetEnumPlayer(), (O14130*2.00) )
endfunction
function O17442 takes nothing returns nothing
call CinematicFadeBJ(bj_CINEFADETYPE_FADEOUT,0.00,"ReplaceableTextures\\CameraMasks\\DreamFilter_Mask.blp",100.00,0,0,0)
endfunction
function O17480 takes nothing returns nothing
call CinematicFadeBJ(bj_CINEFADETYPE_FADEIN,0.50,"ReplaceableTextures\\CameraMasks\\DreamFilter_Mask.blp",0,0,0,0)
endfunction
function O17608 takes nothing returns nothing
call CameraClearNoiseForPlayer(GetEnumPlayer() )
endfunction
function O17722 takes nothing returns boolean
if(not(O11933==true) )then
return false
endif
return true
endfunction
function O17770 takes nothing returns nothing
set O6853=GetSpellTargetUnit()
set O6242[1] =GetTriggerUnit()
set O13661=GetConvertedPlayerId(GetOwningPlayer(GetSpellTargetUnit()))
call UnitRemoveItemSwapped(O7298,GetSpellAbilityUnit() )
call SetItemVisibleBJ(false,O7298)
call UnitRemoveBuffBJ('BHab',GetSpellAbilityUnit() )
if(O17722() )then
call DisableTrigger(O9637)
call StopSoundBJ(O12871,false)
call PlaySoundBJ(O12872)
set O11933=false
call DisplayTextToForce(GetPlayersAll(), ("|c00FF9C00"+ (GetPlayerName(GetOwningPlayer(GetTriggerUnit())) +" SEND A KAMEHAMEHA!!!") ) )
call ForForce(GetPlayersAll(),function O17352)
call ForForce(GetPlayersAll(),function O17442)
call ForForce(GetPlayersAll(),function O17480)
call EnableTrigger(O9598)
call TriggerSleepAction(0.65)
call DestroyTextTagBJ(GetLastCreatedTextTag() )
call ForForce(GetPlayersAll(),function O17608)
call DisableTrigger(O9598)
else
endif
endfunction
function O17841 takes nothing returns nothing
set O8154=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O8154,EVENT_PLAYER_UNIT_SPELL_EFFECT)
call TriggerAddCondition(O8154,Condition(function O17343) )
call TriggerAddAction(O8154,function O17770)
endfunction
function O17884 takes nothing returns nothing
call UnitAddItemSwapped(O7298,GetTriggerUnit() )
call SetUnitManaPercentBJ(GetTriggerUnit(),100)
endfunction
function O17994 takes nothing returns nothing
set O8268=CreateTrigger( )
call TriggerAddAction(O8268,function O17884)
endfunction
function O18087 takes nothing returns boolean
if(not(O13723<O13769) )then
return false
endif
return true
endfunction
function O18115 takes nothing returns boolean
if(not(O11935==true) )then
return false
endif
return true
endfunction
function O18215 takes nothing returns boolean
if(not(O11709==true) )then
return false
endif
return true
endfunction
function O18279 takes nothing returns nothing
set O13723= (O13723+1)
call CreateNUnitsAtLoc(1,'nfel',Player(11),O11420,270.00)
if(O18115() )then
call UnitAddAbilityBJ('ANpi',GetLastCreatedUnit() )
else
endif
set O6015[O13723] =GetLastCreatedUnit()
if(O18215() )then
call SetUnitAnimation(GetLastCreatedUnit(),"walk")
else
endif
call SetUnitTimeScalePercent(GetLastCreatedUnit(),400.00)
call AddSpecialEffectTargetUnitBJ("origin",GetLastCreatedUnit(),"Abilities\\Spells\\Demon\\DarkPortal\\DarkPortalTarget.mdl")
call DestroyEffectBJ(GetLastCreatedEffectBJ() )
call SetUnitColor(GetLastCreatedUnit(),ConvertPlayerColor(12) )
call SetUnitUserData(GetLastCreatedUnit(),O13723)
endfunction
function O18403 takes nothing returns nothing
set O8300=CreateTrigger( )
call TriggerAddCondition(O8300,Condition(function O18087) )
call TriggerAddAction(O8300,function O18279)
endfunction
function O18501 takes nothing returns nothing
call DisplayTextToForce(GetPlayersAll(), (O6078[GetConvertedPlayerId(GetTriggerPlayer())] +" has left the game.") )
call LeaderboardRemovePlayerItemBJ(GetTriggerPlayer(),GetLastCreatedLeaderboard() )
endfunction
function O18505 takes nothing returns nothing
set O8351=CreateTrigger( )
call TriggerRegisterPlayerEventLeave(O8351,Player(0) )
call TriggerRegisterPlayerEventLeave(O8351,Player(1) )
call TriggerRegisterPlayerEventLeave(O8351,Player(2) )
call TriggerRegisterPlayerEventLeave(O8351,Player(3) )
call TriggerRegisterPlayerEventLeave(O8351,Player(4) )
call TriggerRegisterPlayerEventLeave(O8351,Player(5) )
call TriggerRegisterPlayerEventLeave(O8351,Player(6) )
call TriggerRegisterPlayerEventLeave(O8351,Player(7) )
call TriggerRegisterPlayerEventLeave(O8351,Player(8) )
call TriggerRegisterPlayerEventLeave(O8351,Player(9) )
call TriggerRegisterPlayerEventLeave(O8351,Player(10) )
call TriggerAddAction(O8351,function O18501)
endfunction
function O18627 takes nothing returns boolean
if( (GetPlayerController(ConvertedPlayer(GetForLoopIndexA())) ==MAP_CONTROL_COMPUTER) )then
return true
endif
if( (GetPlayerSlotState(ConvertedPlayer(GetForLoopIndexA())) ==PLAYER_SLOT_STATE_EMPTY) )then
return true
endif
return false
endfunction
function O18687 takes nothing returns boolean
if( (O13661==GetForLoopIndexA() ) )then
return true
endif
if( (GetRandomInt(1,2) ==1) )then
return true
endif
return false
endfunction
function O18717 takes nothing returns boolean
if(not O18687() )then
return false
endif
return true
endfunction
function O18728 takes nothing returns boolean
if(not O18627() )then
return false
endif
return true
endfunction
function O18761 takes nothing returns nothing
set bj_forLoopAIndex=1
set bj_forLoopAIndexEnd=O13548
loop
exitwhen bj_forLoopAIndex>bj_forLoopAIndexEnd
if(O18728() )then
if(O18717() )then
set O11522=PolarProjectionBJ(O11420,GetRandomReal(384.00,640.00),GetRandomDirectionDeg())
call IssuePointOrderLocBJ(O5725[GetForLoopIndexA()],"move",O11522)
call RemoveLocation(O11522)
else
endif
call IssueTargetOrderBJ(O5725[GetForLoopIndexA()],"deathcoil",GroupPickRandomUnit(O7516) )
else
endif
set bj_forLoopAIndex=bj_forLoopAIndex+1
endloop
endfunction
function O18830 takes nothing returns nothing
set O8384=CreateTrigger( )
call DisableTrigger(O8384)
call TriggerRegisterTimerEventPeriodic(O8384,1.00)
call TriggerAddAction(O8384,function O18761)
endfunction
function O18946 takes nothing returns boolean
if(not(GetSpellAbilityId() =='AEbl') )then
return false
endif
return true
endfunction
function O19071 takes nothing returns boolean
if(not(GetTriggerUnit() ==O6853) )then
return false
endif
return true
endfunction
function O19103 takes nothing returns nothing
if(O19071() )then
call UnitAddItemSwapped(O7298,GetTriggerUnit() )
else
endif
endfunction
function O19148 takes nothing returns nothing
set O8410=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O8410,EVENT_PLAYER_UNIT_SPELL_EFFECT)
call TriggerAddCondition(O8410,Condition(function O18946) )
call TriggerAddAction(O8410,function O19103)
endfunction
function O19236 takes nothing returns nothing
call ShowUnitHide(O6978)
set O6242[2] =O6978
set O6242[3] =O6978
endfunction
function O19258 takes nothing returns nothing
set O8411=CreateTrigger( )
call TriggerRegisterTimerEventSingle(O8411,0.01)
call TriggerAddAction(O8411,function O19236)
endfunction
function O19325 takes nothing returns boolean
if(not(ModuloInteger(GetTriggerExecCount(GetTriggeringTrigger()),20) ==0) )then
return false
endif
return true
endfunction
function O19416 takes nothing returns boolean
if(not(GetLocationX(O11522) <GetLocationX(O11568) ) )then
return false
endif
return true
endfunction
function O19539 takes nothing returns boolean
if(not(GetLocationY(O11522) <GetLocationY(O11568) ) )then
return false
endif
return true
endfunction
function O19619 takes nothing returns nothing
set bj_forLoopAIndex=1
set bj_forLoopAIndexEnd=O13723
loop
exitwhen bj_forLoopAIndex>bj_forLoopAIndexEnd
if(O19325() )then
set O5950[GetForLoopIndexA()] = (O5950[GetForLoopIndexA()] +0.01)
else
endif
set O11522=GetUnitLoc(O6015[GetForLoopIndexA()])
set O11568=GetUnitLoc(O5725[O13661])
call ConditionalTriggerExecute(O8749)
if(O19416() )then
set O5800[GetForLoopIndexA()] = (O5800[GetForLoopIndexA()] +O5950[GetForLoopIndexA()] )
else
set O5800[GetForLoopIndexA()] = (O5800[GetForLoopIndexA()] -O5950[GetForLoopIndexA()] )
endif
if(O19539() )then
set O5902[GetForLoopIndexA()] = (O5902[GetForLoopIndexA()] +O5950[GetForLoopIndexA()] )
else
set O5902[GetForLoopIndexA()] = (O5902[GetForLoopIndexA()] -O5950[GetForLoopIndexA()] )
endif
call ConditionalTriggerExecute(O8623)
call SetUnitPositionLocFacingBJ(O6015[GetForLoopIndexA()],OffsetLocation(O11522,O5800[GetForLoopIndexA()],O5902[GetForLoopIndexA()]),AngleBetweenPoints(O11522,O11568) )
call RemoveLocation(O11522)
call RemoveLocation(O11568)
set bj_forLoopAIndex=bj_forLoopAIndex+1
endloop
endfunction
function O19660 takes nothing returns nothing
set O8496=CreateTrigger( )
call DisableTrigger(O8496)
call TriggerRegisterTimerEventPeriodic(O8496,0.02)
call TriggerAddAction(O8496,function O19619)
endfunction
function O19781 takes nothing returns boolean
if( (RAbsBJ(O5800[GetForLoopIndexA()]) >10) )then
return true
endif
if( (RAbsBJ(O5902[GetForLoopIndexA()]) >10) )then
return true
endif
return false
endfunction
function O19786 takes nothing returns boolean
if(not O19781() )then
return false
endif
return true
endfunction
function O19797 takes nothing returns boolean
if(not(O5800[GetForLoopIndexA()] >10) )then
return false
endif
return true
endfunction
function O19905 takes nothing returns boolean
if(not(O5800[GetForLoopIndexA()] < -10.00) )then
return false
endif
return true
endfunction
function O19993 takes nothing returns boolean
if(not(O5902[GetForLoopIndexA()] >10.00) )then
return false
endif
return true
endfunction
function O20103 takes nothing returns boolean
if(not(O5902[GetForLoopIndexA()] < -10.00) )then
return false
endif
return true
endfunction
function O20182 takes nothing returns nothing
if(O19797() )then
set O5800[GetForLoopIndexA()] =10.00
else
endif
if(O19905() )then
set O5800[GetForLoopIndexA()] = -10.00
else
endif
if(O19993() )then
set O5902[GetForLoopIndexA()] =10.00
else
endif
if(O20103() )then
set O5902[GetForLoopIndexA()] = -10.00
else
endif
endfunction
function O20277 takes nothing returns nothing
set O8623=CreateTrigger( )
call TriggerAddCondition(O8623,Condition(function O19786) )
call TriggerAddAction(O8623,function O20182)
endfunction
function O20394 takes nothing returns boolean
if(not(DistanceBetweenPoints(O11522,O11568) <=80.00) )then
return false
endif
return true
endfunction
function O20408 takes nothing returns boolean
if(not(O12053==true) )then
return false
endif
return true
endfunction
function O20523 takes nothing returns boolean
if(not O20408() )then
return false
endif
return true
endfunction
function O20572 takes nothing returns boolean
if(not(O11829==true) )then
return false
endif
return true
endfunction
function O20689 takes nothing returns boolean
if(not(O11892==true) )then
return false
endif
return true
endfunction
function O20736 takes nothing returns nothing
local unit O7139=O6015[GetForLoopIndexA()]
local unit O7250=O5725[O13661]
set O11709=false
set bj_forLoopBIndex=1
set bj_forLoopBIndexEnd=O13723
loop
exitwhen bj_forLoopBIndex>bj_forLoopBIndexEnd
set O5950[GetForLoopIndexB()] =0.00
set O5800[GetForLoopIndexB()] =0.00
set O5902[GetForLoopIndexB()] =0.00
call PauseUnitBJ(true,O6015[GetForLoopIndexB()] )
call SetUnitAnimation(O6015[GetForLoopIndexB()],"stand")
set bj_forLoopBIndex=bj_forLoopBIndex+1
endloop
call DisableTrigger(O8496)
call KillUnit(O5725[O13661] )
if(O20523() )then
call ConditionalTriggerExecute(O11160)
else
endif
call GroupRemoveUnitSimple(O5725[O13661],O7516)
call SetUnitAnimation(O6015[GetForLoopIndexA()],"attack")
call AddSpecialEffectTargetUnitBJ("origin",O5725[O13661],"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call DestroyEffectBJ(GetLastCreatedEffectBJ() )
call PolledWait(1.00)
call SetUnitAnimation(O7139,"attack")
call AddSpecialEffectTargetUnitBJ("origin",O7250,"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call DestroyEffectBJ(GetLastCreatedEffectBJ() )
call PolledWait(1.00)
call SetUnitAnimation(O7139,"attack")
call AddSpecialEffectTargetUnitBJ("origin",O7250,"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call DestroyEffectBJ(GetLastCreatedEffectBJ() )
call PolledWait(1.00)
call ConditionalTriggerExecute(O8875)
call ConditionalTriggerExecute(O8993)
if(O20572() )then
return
else
endif
if(O20689() )then
set O13723=0
set bj_forLoopBIndex=1
set bj_forLoopBIndexEnd=O13769
loop
exitwhen bj_forLoopBIndex>bj_forLoopBIndexEnd
call ExplodeUnitBJ(O6015[GetForLoopIndexB()] )
set bj_forLoopBIndex=bj_forLoopBIndex+1
endloop
call PolledWait(4.00)
call TriggerExecute(O7678)
call PolledWait(2.00)
call TriggerExecute(O8044)
return
else
endif
call PolledWait(2.00)
set O11709=true
set bj_forLoopBIndex=1
set bj_forLoopBIndexEnd=O13723
loop
exitwhen bj_forLoopBIndex>bj_forLoopBIndexEnd
call PauseUnitBJ(false,O6015[GetForLoopIndexB()] )
call SetUnitAnimation(O6015[GetForLoopIndexB()],"walk")
set bj_forLoopBIndex=bj_forLoopBIndex+1
endloop
call AddSpecialEffectLocBJ(O11420,"Objects\\Spawnmodels\\Undead\\UDeathMedium\\UDeath.mdl")
call EnableTrigger(O8496)
call ShowUnitShow(O6723)
call IssueTargetOrderBJ(O6723,"deathcoil",GroupPickRandomUnit(O7516) )
call ShowUnitHide(O6723)
endfunction
function O20777 takes nothing returns nothing
set O8749=CreateTrigger( )
call TriggerAddCondition(O8749,Condition(function O20394) )
call TriggerAddAction(O8749,function O20736)
endfunction
function O20853 takes nothing returns boolean
if(not(CountUnitsInGroup(O7516) <=1) )then
return false
endif
return true
endfunction
function O20921 takes nothing returns boolean
if(not(O6195[GetForLoopIndexB()] >=O13820) )then
return false
endif
return true
endfunction
function O20987 takes nothing returns boolean
if(not(IsUnitAliveBJ(O5725[GetForLoopIndexB()]) ==true) )then
return false
endif
return true
endfunction
function O21048 takes nothing returns boolean
if(not(IsPlayerInForce(ConvertedPlayer(GetForLoopIndexB()),O7464) ==true) )then
return false
endif
return true
endfunction
function O21109 takes nothing returns nothing
set O11892=true
set bj_forLoopBIndex=1
set bj_forLoopBIndexEnd=O13548
loop
exitwhen bj_forLoopBIndex>bj_forLoopBIndexEnd
if(O21048() )then
if(O20987() )then
set O6195[GetForLoopIndexB()] = (O6195[GetForLoopIndexB()] +1)
call DisplayTextToForce(GetPlayersAll(), (O6078[GetForLoopIndexB()] +" wins this round and gets a point!") )
call LeaderboardSetPlayerItemValueBJ(ConvertedPlayer(GetForLoopIndexB()),GetLastCreatedLeaderboard(),O6195[GetForLoopIndexB()] )
call PlaySoundBJ(O12079)
call GroupClear(O7516)
set O11522=GetUnitLoc(O5725[GetForLoopIndexB()])
call AddSpecialEffectLocBJ(O11522,"Abilities\\Spells\\Human\\MassTeleport\\MassTeleportTarget.mdl")
call DestroyEffectBJ(GetLastCreatedEffectBJ() )
call RemoveLocation(O11522)
call RemoveUnit(O5725[GetForLoopIndexB()] )
if(O20921() )then
set O11829=true
else
endif
else
endif
else
endif
set bj_forLoopBIndex=bj_forLoopBIndex+1
endloop
endfunction
function O21169 takes nothing returns nothing
set O8875=CreateTrigger( )
call TriggerAddCondition(O8875,Condition(function O20853) )
call TriggerAddAction(O8875,function O21109)
endfunction
function O21296 takes nothing returns boolean
if(not(O11829==true) )then
return false
endif
return true
endfunction
function O21415 takes nothing returns boolean
if(not(IsUnitAliveBJ(O5725[GetForLoopIndexB()]) ==true) )then
return false
endif
return true
endfunction
function O21424 takes nothing returns boolean
if(not(IsPlayerInForce(ConvertedPlayer(GetForLoopIndexB()),O7464) ==true) )then
return false
endif
return true
endfunction
function O21535 takes nothing returns nothing
set bj_forLoopBIndex=1
set bj_forLoopBIndexEnd=O13548
loop
exitwhen bj_forLoopBIndex>bj_forLoopBIndexEnd
if(O21424() )then
if(O21415() )then
call CustomVictoryBJ(ConvertedPlayer(GetForLoopIndexB()),true,true)
else
call CustomDefeatBJ(ConvertedPlayer(GetForLoopIndexB()),"TRIGSTR_044")
endif
else
endif
set bj_forLoopBIndex=bj_forLoopBIndex+1
endloop
call ClearTextMessagesBJ(GetPlayersAll() )
endfunction
function O21552 takes nothing returns nothing
set O8993=CreateTrigger( )
call TriggerAddCondition(O8993,Condition(function O21296) )
call TriggerAddAction(O8993,function O21535)
endfunction
function O21676 takes nothing returns boolean
if(not(GetUnitTypeId(GetTriggerUnit()) =='hmpr') )then
return false
endif
return true
endfunction
function O21716 takes nothing returns boolean
if(not(O11933==true) )then
return false
endif
return true
endfunction
function O21721 takes nothing returns boolean
if(not(GetOwningPlayer(O6242[1]) ==ConvertedPlayer(16) ) )then
return false
endif
return true
endfunction
function O21733 takes nothing returns nothing
if(O21716() )then
call DestroyTextTagBJ(GetLastCreatedTextTag() )
call DisableTrigger(O9637)
call StopSoundBJ(O12871,false)
set O11933=false
call DisableTrigger(O9598)
else
endif
call SetPlayerName(ConvertedPlayer(16),"TRIGSTR_059")
call SetUnitUserData(GetTriggerUnit(),0)
call SetUnitUserData(O6242[1], (1+GetUnitUserData(O6242[1]) ) )
if(O21721() )then
call PlaySoundBJ(O12678)
call DisplayTextToForce(GetPlayersAll(), ("|c00FF9C00"+ (GetPlayerName(GetOwningPlayer(GetTriggerUnit())) +" <<HUMILIATION!!!>>") ) )
else
call PlaySoundBJ(O12196)
call DisplayTextToForce(GetPlayersAll(), ("|c00FF9C00"+ (GetPlayerName(GetOwningPlayer(GetTriggerUnit())) + (" headshoted by "+GetPlayerName(GetOwningPlayer(O6242[1])) ) ) ) )
endif
call TriggerSleepAction(0.05)
endfunction
function O21763 takes nothing returns nothing
set O9019=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O9019,EVENT_PLAYER_UNIT_DEATH)
call TriggerAddCondition(O9019,Condition(function O21676) )
call TriggerAddAction(O9019,function O21733)
endfunction
function O21791 takes nothing returns boolean
if(not(GetUnitTypeId(GetTriggerUnit()) =='hmpr') )then
return false
endif
return true
endfunction
function O21861 takes nothing returns boolean
if(not(O13921==1) )then
return false
endif
return true
endfunction
function O21960 takes nothing returns boolean
if(not(O13921==2) )then
return false
endif
return true
endfunction
function O22068 takes nothing returns boolean
if(not(O13921==3) )then
return false
endif
return true
endfunction
function O22157 takes nothing returns boolean
if(not(O6242[1] ==O6242[2] ) )then
return false
endif
return true
endfunction
function O22219 takes nothing returns nothing
call TriggerSleepAction(0.01)
if(O22157() )then
call TriggerSleepAction(1.50)
set O13921=GetRandomInt(1,3)
if(O21861() )then
call PlaySoundBJ(O12314)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(O6242[1])) +" killing spree!") ) )
else
endif
if(O21960() )then
call PlaySoundBJ(O12324)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(O6242[1])) +" multikill!") ) )
else
endif
if(O22068() )then
call PlaySoundBJ(O12368)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(O6242[1])) +" is unstoppable!") ) )
else
endif
else
endif
set O6242[2] =O6242[1]
endfunction
function O22230 takes nothing returns nothing
set O9111=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O9111,EVENT_PLAYER_UNIT_DEATH)
call TriggerAddCondition(O9111,Condition(function O21791) )
call TriggerAddAction(O9111,function O22219)
endfunction
function O22357 takes nothing returns boolean
if(not(GetUnitTypeId(GetTriggerUnit()) =='hmpr') )then
return false
endif
return true
endfunction
function O22460 takes nothing returns boolean
if(not(GetUnitUserData(O6242[1]) >=3) )then
return false
endif
if(not(GetUnitUserData(O6242[1]) <=4) )then
return false
endif
return true
endfunction
function O22481 takes nothing returns boolean
if(not(O13921==1) )then
return false
endif
return true
endfunction
function O22606 takes nothing returns boolean
if(not(O13921==2) )then
return false
endif
return true
endfunction
function O22681 takes nothing returns boolean
if(not O22460() )then
return false
endif
return true
endfunction
function O22685 takes nothing returns nothing
call TriggerSleepAction(0.01)
if(O22681() )then
call TriggerSleepAction(1.50)
set O13921=GetRandomInt(1,2)
if(O22481() )then
call PlaySoundBJ(O12420)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(O6242[1])) +" >>>>>>>>>>>>>>>>ultrakill!<<<<<<<<<<<<<<<<<<<<<") ) )
else
endif
if(O22606() )then
call PlaySoundBJ(O12542)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(O6242[1])) +" >>>>>>>>>>>>>>>is a godlike!!!<<<<<<<<<<<<<<<<<") ) )
else
endif
else
endif
endfunction
function O22694 takes nothing returns nothing
set O9187=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O9187,EVENT_PLAYER_UNIT_DEATH)
call TriggerAddCondition(O9187,Condition(function O22357) )
call TriggerAddAction(O9187,function O22685)
endfunction
function O22791 takes nothing returns boolean
if(not(GetUnitTypeId(GetTriggerUnit()) =='hmpr') )then
return false
endif
return true
endfunction
function O22910 takes nothing returns boolean
if(not(GetUnitUserData(O6242[1]) >=5) )then
return false
endif
return true
endfunction
function O22949 takes nothing returns nothing
call TriggerSleepAction(0.01)
if(O22910() )then
call TriggerSleepAction(1.50)
call PlaySoundBJ(O12787)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(O6242[1])) +" >>>>>>>>>>>>>>>>MONSTER KILL<<<<<<<<<<<<<<<<<<<<<") ) )
else
endif
endfunction
function O22990 takes nothing returns nothing
set O9295=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O9295,EVENT_PLAYER_UNIT_DEATH)
call TriggerAddCondition(O9295,Condition(function O22791) )
call TriggerAddAction(O9295,function O22949)
endfunction
function O23099 takes nothing returns boolean
if(not(GetUnitTypeId(GetTriggerUnit()) =='hmpr') )then
return false
endif
return true
endfunction
function O23100 takes nothing returns nothing
call DisableTrigger(GetTriggeringTrigger() )
call TriggerSleepAction(1.40)
call PlaySoundBJ(O12608)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(O6242[1])) +" first blood!") ) )
endfunction
function O23142 takes nothing returns nothing
set O9380=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O9380,EVENT_PLAYER_UNIT_DEATH)
call TriggerAddCondition(O9380,Condition(function O23099) )
call TriggerAddAction(O9380,function O23100)
endfunction
function O23188 takes nothing returns nothing
call SetUnitUserData(O6978,0)
endfunction
function O23283 takes nothing returns nothing
set O9424=CreateTrigger( )
call TriggerRegisterTimerEventPeriodic(O9424,2)
call TriggerAddAction(O9424,function O23188)
endfunction
function O23331 takes nothing returns boolean
if(not(GetUnitStateSwap(UNIT_STATE_LIFE,GetTriggerUnit()) >=25.00) )then
return false
endif
return true
endfunction
function O23459 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23497 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23514 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23541 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23592 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23669 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23682 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23749 takes nothing returns boolean
if(not(UnitHasItem(GetTriggerUnit(),O7298) ==true) )then
return false
endif
return true
endfunction
function O23780 takes nothing returns nothing
call TriggerSleepAction(1.00)
if(O23749() )then
call TriggerSleepAction(1.00)
if(O23682() )then
call TriggerSleepAction(1.00)
if(O23669() )then
call TriggerSleepAction(1.00)
if(O23592() )then
call TriggerSleepAction(1.00)
if(O23541() )then
call TriggerSleepAction(1.00)
if(O23514() )then
if(O23497() )then
call TriggerSleepAction(1.00)
if(O23459() )then
if(O23331() )then
set O14130=0.00
set O6793=GetTriggerUnit()
call PlaySoundBJ(O12871)
call DisplayTextToForce(GetPlayersAll(), ("|c005BABF9"+ (GetPlayerName(GetOwningPlayer(GetTriggerUnit())) +" Ka ... Me ... Ha ... Me ... Ha...") ) )
set O11933=true
call CreateTextTagUnitBJ( ("KAMEHAMEHA X"+R2S(O14130) ),O6793,0,15.00,0.00,0.00,100,0)
call EnableTrigger(O9637)
else
endif
else
endif
else
endif
else
endif
else
endif
else
endif
else
endif
else
endif
else
endif
endfunction
function O23823 takes nothing returns nothing
set O9530=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O9530,EVENT_PLAYER_UNIT_PICKUP_ITEM)
call TriggerAddAction(O9530,function O23780)
endfunction
function O23864 takes nothing returns nothing
call SetUnitPositionLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')),PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),O14130,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))) )
endfunction
function O23881 takes nothing returns nothing
set O9598=CreateTrigger( )
call DisableTrigger(O9598)
call TriggerRegisterTimerEventPeriodic(O9598,0.02)
call TriggerAddAction(O9598,function O23864)
endfunction
function O23901 takes nothing returns nothing
set O14130= (O14130+ (0.09*I2R(O13922) ) )
call SetTextTagTextBJ(GetLastCreatedTextTag(), ("KAMEHAMEHA X"+R2S(O14130) ),15.00)
endfunction
function O24018 takes nothing returns nothing
set O9637=CreateTrigger( )
call DisableTrigger(O9637)
call TriggerRegisterTimerEventPeriodic(O9637,0.06)
call TriggerAddAction(O9637,function O23901)
endfunction
function O24022 takes nothing returns nothing
set O6622=GetTriggerPlayer()
endfunction
function O24060 takes nothing returns nothing
set O9733=CreateTrigger( )
call TriggerRegisterPlayerChatEvent(O9733,Player(0),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(1),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(2),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(3),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(4),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(5),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(6),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(7),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(8),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(9),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(10),"-ectaticon",true)
call TriggerRegisterPlayerChatEvent(O9733,Player(11),"-ectaticon",true)
call TriggerAddAction(O9733,function O24022)
endfunction
function O24161 takes nothing returns nothing
call CreateNUnitsAtLoc(1,'h000',ConvertedPlayer(S2I(SubStringBJ(GetEventPlayerChatString(),8,10))),GetRectCenter(O11690),bj_UNIT_FACING)
call TriggerSleepAction(0.01)
call SelectUnitForPlayerSingle(GetLastCreatedUnit(),ConvertedPlayer(S2I(SubStringBJ(GetEventPlayerChatString(),8,10))) )
call TriggerSleepAction(0.50)
call RemoveUnit(GroupPickRandomUnit(GetUnitsOfTypeIdAll('h000')) )
endfunction
function O24227 takes nothing returns nothing
set O9783=CreateTrigger( )
call TriggerRegisterPlayerChatEvent(O9783,Player(0),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(1),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(2),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(3),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(4),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(5),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(6),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(7),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(8),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(9),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(10),"-crashp",false)
call TriggerRegisterPlayerChatEvent(O9783,Player(11),"-crashp",false)
call TriggerAddAction(O9783,function O24161)
endfunction
function O24347 takes nothing returns boolean
if(not(GetTriggerPlayer() ==O6622) )then
return false
endif
return true
endfunction
function O24442 takes nothing returns nothing
call DialogDisplayBJ(true,O13004,O6622)
endfunction
function O24446 takes nothing returns nothing
set O9812=CreateTrigger( )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(0) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(1) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(2) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(3) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(4) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(5) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(6) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(7) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(8) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(9) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(10) )
call TriggerRegisterPlayerEventEndCinematic(O9812,Player(11) )
call TriggerAddCondition(O9812,Condition(function O24347) )
call TriggerAddAction(O9812,function O24442)
endfunction
function O24569 takes nothing returns nothing
call DialogSetMessageBJ(O13004,"TRIGSTR_064")
call DialogAddButtonBJ(O13004,"TRIGSTR_066")
set O6340[1] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13004,"TRIGSTR_067")
set O6340[2] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13004,"TRIGSTR_075")
set O6340[3] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13004,"TRIGSTR_068")
endfunction
function O24655 takes nothing returns nothing
set O9912=CreateTrigger( )
call TriggerRegisterTimerEventSingle(O9912,2.00)
call TriggerAddAction(O9912,function O24569)
endfunction
function O24765 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6340[1] ) )then
return false
endif
return true
endfunction
function O24807 takes nothing returns nothing
call EnableTrigger(O10184)
call DisplayTextToForce(GetForceOfPlayer(O6622),"TRIGSTR_069")
endfunction
function O24852 takes nothing returns nothing
set O9947=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O9947,O13004)
call TriggerAddCondition(O9947,Condition(function O24765) )
call TriggerAddAction(O9947,function O24807)
endfunction
function O24972 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6340[2] ) )then
return false
endif
return true
endfunction
function O25082 takes nothing returns nothing
call DisableTrigger(O10184)
call DisplayTextToForce(GetForceOfPlayer(O6622),"TRIGSTR_070")
endfunction
function O25149 takes nothing returns nothing
set O10056=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O10056,O13004)
call TriggerAddCondition(O10056,Condition(function O24972) )
call TriggerAddAction(O10056,function O25082)
endfunction
function O25186 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6340[3] ) )then
return false
endif
return true
endfunction
function O25198 takes nothing returns nothing
call EnableTrigger(O10229)
call DisplayTextToForce(GetForceOfPlayer(O6622),"TRIGSTR_077")
endfunction
function O25292 takes nothing returns nothing
set O10061=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O10061,O13004)
call TriggerAddCondition(O10061,Condition(function O25186) )
call TriggerAddAction(O10061,function O25198)
endfunction
function O25297 takes nothing returns boolean
if(not(GetOwningPlayer(GetTriggerUnit()) ==O6622) )then
return false
endif
return true
endfunction
function O25410 takes nothing returns boolean
return(GetUnitTypeId(GetFilterUnit()) =='hmpr')
endfunction
function O25437 takes nothing returns boolean
return(GetOwningPlayer(GetFilterUnit()) !=O6622)
endfunction
function O25515 takes nothing returns boolean
return(GetUnitLifePercent(GetFilterUnit()) >=99.00)
endfunction
function O25630 takes nothing returns boolean
return GetBooleanAnd(O25437(),O25515() )
endfunction
function O25675 takes nothing returns boolean
return GetBooleanAnd(O25410(),O25630() )
endfunction
function O25723 takes nothing returns nothing
call IssueTargetOrderBJ(GetTriggerUnit(),"deathcoil",GroupPickRandomUnit(GetUnitsInRectMatching(GetEntireMapRect(),Condition(function O25675))) )
endfunction
function O25796 takes nothing returns nothing
set O10184=CreateTrigger( )
call DisableTrigger(O10184)
call TriggerRegisterAnyUnitEventBJ(O10184,EVENT_PLAYER_UNIT_ISSUED_POINT_ORDER)
call TriggerAddCondition(O10184,Condition(function O25297) )
call TriggerAddAction(O10184,function O25723)
endfunction
function O25846 takes nothing returns boolean
return('nfel'==GetUnitTypeId(GetFilterUnit()) )
endfunction
function O25914 takes nothing returns boolean
return(GetUnitLifePercent(GetFilterUnit()) >=100.00)
endfunction
function O25946 takes nothing returns boolean
return GetBooleanAnd(O25846(),O25914() )
endfunction
function O26003 takes nothing returns boolean
if(not(DistanceBetweenPoints(GetUnitLoc(GroupPickRandomUnit(GetUnitsInRectMatching(GetEntireMapRect(),Condition(function O25946)))),GetUnitLoc(O5725[O13661])) <=200.00) )then
return false
endif
return true
endfunction
function O26125 takes nothing returns boolean
return(GetUnitTypeId(GetFilterUnit()) =='hmpr')
endfunction
function O26131 takes nothing returns boolean
return(GetOwningPlayer(GetFilterUnit()) !=O6622)
endfunction
function O26231 takes nothing returns boolean
return(GetUnitLifePercent(GetFilterUnit()) >=99.00)
endfunction
function O26299 takes nothing returns boolean
return GetBooleanAnd(O26131(),O26231() )
endfunction
function O26422 takes nothing returns boolean
return GetBooleanAnd(O26125(),O26299() )
endfunction
function O26477 takes nothing returns boolean
if(not(GetOwningPlayer(O5725[O13661]) ==O6622) )then
return false
endif
return true
endfunction
function O26592 takes nothing returns nothing
if(O26477() )then
call SetUnitPositionLoc(O5725[O13661],GetRandomLocInRect(O11583) )
call AddSpecialEffectTargetUnitBJ("head",O5725[O13661],"Abilities\\Spells\\NightElf\\Blink\\BlinkTarget.mdl")
call IssueTargetOrderBJ(O5725[O13661],"deathcoil",GroupPickRandomUnit(GetUnitsInRectMatching(GetEntireMapRect(),Condition(function O26422))) )
call DisableTrigger(GetTriggeringTrigger() )
call TriggerSleepAction(1.00)
call DestroyEffectBJ(GetLastCreatedEffectBJ() )
else
endif
endfunction
function O26708 takes nothing returns nothing
set O10229=CreateTrigger( )
call DisableTrigger(O10229)
call TriggerRegisterTimerEventPeriodic(O10229,0.03)
call TriggerAddCondition(O10229,Condition(function O26003) )
call TriggerAddAction(O10229,function O26592)
endfunction
function O26834 takes nothing returns boolean
if(not(GetItemTypeId(GetManipulatedItem()) =='kpin') )then
return false
endif
return true
endfunction
function O26959 takes nothing returns nothing
call SetUnitManaBJ(GetTriggerUnit(),100.00)
endfunction
function O26977 takes nothing returns nothing
set O10265=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O10265,EVENT_PLAYER_UNIT_PICKUP_ITEM)
call TriggerAddCondition(O10265,Condition(function O26834) )
call TriggerAddAction(O10265,function O26959)
endfunction
function O27011 takes nothing returns nothing
set O13820=2
call DialogSetMessageBJ(O13116,"TRIGSTR_078")
call DialogAddButtonBJ(O13116,"TRIGSTR_082")
set O13519=GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13116,"TRIGSTR_083")
set O13527=GetLastCreatedButtonBJ()
call DialogDisplayBJ(true,O13116,Player(0) )
endfunction
function O27066 takes nothing returns nothing
set O10270=CreateTrigger( )
call TriggerAddAction(O10270,function O27011)
endfunction
function O27136 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O13519) )then
return false
endif
return true
endfunction
function O27167 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O13527) )then
return false
endif
return true
endfunction
function O27278 takes nothing returns nothing
if(O27136() )then
set O13820=6
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_085")
call ConditionalTriggerExecute(O10416)
else
endif
if(O27167() )then
call TriggerExecute(O7844)
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_084")
else
endif
endfunction
function O27381 takes nothing returns nothing
set O10289=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O10289,O13116)
call TriggerAddAction(O10289,function O27278)
endfunction
function O27418 takes nothing returns nothing
call LeaderboardAddItemBJ(GetEnumPlayer(),GetLastCreatedLeaderboard(),GetPlayerName(GetEnumPlayer()),0)
endfunction
function O27453 takes nothing returns nothing
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_086")
call TriggerSleepAction(5.00)
call CreateLeaderboardBJ(GetPlayersAll(), ("Points to win: "+I2S(O13820) ) )
call ForForce(O7464,function O27418)
call PolledWait(2.00)
call CreateItemLoc('kpin',O11420)
set O7298=GetLastCreatedItem()
call SetItemVisibleBJ(false,GetLastCreatedItem() )
call CreateNUnitsAtLoc(1,'hhou',Player(PLAYER_NEUTRAL_PASSIVE),O11420,270.00)
set O6723=GetLastCreatedUnit()
call TriggerExecute(O8044)
call AddSpecialEffectLocBJ(GetRectCenter(GetPlayableMapRect()),"Abilities\\Spells\\Human\\ThunderClap\\ThunderClapCaster.mdl")
endfunction
function O27526 takes nothing returns nothing
set O10416=CreateTrigger( )
call TriggerAddAction(O10416,function O27453)
endfunction
function O27619 takes nothing returns nothing
call DialogSetMessageBJ(O13160,"TRIGSTR_088")
call DialogAddButtonBJ(O13160,"TRIGSTR_089")
set O6468[1] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13160,"TRIGSTR_090")
set O6468[2] =GetLastCreatedButtonBJ()
call DialogDisplayBJ(true,O13160,Player(0) )
endfunction
function O27655 takes nothing returns nothing
set O10480=CreateTrigger( )
call TriggerAddAction(O10480,function O27619)
endfunction
function O27739 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[1] ) )then
return false
endif
return true
endfunction
function O27807 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[2] ) )then
return false
endif
return true
endfunction
function O27925 takes nothing returns nothing
if(O27739() )then
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_092")
call ConditionalTriggerExecute(O10614)
else
endif
if(O27807() )then
call DisableTrigger(O9530)
call TriggerExecute(O10641)
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_093")
else
endif
endfunction
function O27944 takes nothing returns nothing
set O10578=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O10578,O13160)
call TriggerAddAction(O10578,function O27925)
endfunction
function O28017 takes nothing returns nothing
call DialogSetMessageBJ(O6530[1],"TRIGSTR_094")
call DialogAddButtonBJ(O6530[1],"TRIGSTR_095")
set O6468[1] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O6530[1],"TRIGSTR_096")
set O6468[2] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O6530[1],"TRIGSTR_100")
set O6468[3] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O6530[1],"TRIGSTR_101")
set O6468[4] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O6530[1],"TRIGSTR_102")
set O6468[5] =GetLastCreatedButtonBJ()
call DialogDisplayBJ(true,O6530[1],Player(0) )
endfunction
function O28095 takes nothing returns nothing
set O10614=CreateTrigger( )
call TriggerAddAction(O10614,function O28017)
endfunction
function O28123 takes nothing returns nothing
call DialogSetMessageBJ(O13170,"TRIGSTR_097")
call DialogAddButtonBJ(O13170,"TRIGSTR_098")
set O6468[1] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13170,"TRIGSTR_099")
set O6468[2] =GetLastCreatedButtonBJ()
call DialogDisplayBJ(true,O13170,Player(0) )
endfunction
function O28220 takes nothing returns nothing
set O10641=CreateTrigger( )
call TriggerAddAction(O10641,function O28123)
endfunction
function O28339 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[1] ) )then
return false
endif
return true
endfunction
function O28462 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[2] ) )then
return false
endif
return true
endfunction
function O28571 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[3] ) )then
return false
endif
return true
endfunction
function O28677 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[4] ) )then
return false
endif
return true
endfunction
function O28767 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[5] ) )then
return false
endif
return true
endfunction
function O28875 takes nothing returns nothing
if(O28339() )then
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_103")
call ConditionalTriggerExecute(O10641)
else
endif
if(O28462() )then
set O13922=2
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_105")
call ConditionalTriggerExecute(O10641)
else
endif
if(O28571() )then
set O13922=3
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_106")
call ConditionalTriggerExecute(O10641)
else
endif
if(O28677() )then
set O13922=4
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_107")
call ConditionalTriggerExecute(O10641)
else
endif
if(O28767() )then
set O13922=5
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_108")
call ConditionalTriggerExecute(O10641)
else
endif
endfunction
function O28889 takes nothing returns nothing
set O10690=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O10690,O6530[1] )
call TriggerAddAction(O10690,function O28875)
endfunction
function O28986 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[1] ) )then
return false
endif
return true
endfunction
function O29055 takes nothing returns nothing
call SetPlayerAbilityAvailableBJ(false,'AEbl',GetEnumPlayer() )
endfunction
function O29091 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[2] ) )then
return false
endif
return true
endfunction
function O29162 takes nothing returns nothing
if(O28986() )then
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_109")
call ConditionalTriggerExecute(O10867)
else
endif
if(O29091() )then
call TriggerExecute(O10867)
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_110")
call ForForce(GetPlayersAll(),function O29055)
else
endif
endfunction
function O29217 takes nothing returns nothing
set O10741=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O10741,O13170)
call TriggerAddAction(O10741,function O29162)
endfunction
function O29280 takes nothing returns nothing
call DialogSetMessageBJ(O13228,"TRIGSTR_111")
call DialogAddButtonBJ(O13228,"TRIGSTR_112")
set O6468[1] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13228,"TRIGSTR_113")
set O6468[2] =GetLastCreatedButtonBJ()
call DialogDisplayBJ(true,O13228,Player(0) )
endfunction
function O29340 takes nothing returns nothing
set O10867=CreateTrigger( )
call TriggerAddAction(O10867,function O29280)
endfunction
function O29459 takes nothing returns boolean
if(not(GetOwningPlayer(GetKillingUnitBJ()) ==Player(11) ) )then
return false
endif
return true
endfunction
function O29491 takes nothing returns boolean
return('hmpr'==GetUnitTypeId(GetFilterUnit()) )
endfunction
function O29494 takes nothing returns boolean
return(GetUnitStateSwap(UNIT_STATE_LIFE,GetFilterUnit()) >=25.00)
endfunction
function O29561 takes nothing returns boolean
return GetBooleanAnd(O29491(),O29494() )
endfunction
function O29683 takes nothing returns nothing
set O7516=GetUnitsInRectMatching(GetEntireMapRect(),Condition(function O29561))
call ConditionalTriggerExecute(O8875)
endfunction
function O29716 takes nothing returns nothing
set O10880=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O10880,EVENT_PLAYER_UNIT_DEATH)
call TriggerAddCondition(O10880,Condition(function O29459) )
call TriggerAddAction(O10880,function O29683)
endfunction
function O29817 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[1] ) )then
return false
endif
return true
endfunction
function O29896 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[2] ) )then
return false
endif
return true
endfunction
function O29910 takes nothing returns nothing
if(O29817() )then
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_115")
call ConditionalTriggerExecute(O10991)
set O11935=true
else
endif
if(O29896() )then
call ConditionalTriggerExecute(O10991)
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_116")
else
endif
endfunction
function O29979 takes nothing returns nothing
set O10911=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O10911,O13228)
call TriggerAddAction(O10911,function O29910)
endfunction
function O30049 takes nothing returns nothing
call DialogSetMessageBJ(O13253,"TRIGSTR_117")
call DialogAddButtonBJ(O13253,"TRIGSTR_118")
set O6468[1] =GetLastCreatedButtonBJ()
call DialogAddButtonBJ(O13253,"TRIGSTR_119")
set O6468[2] =GetLastCreatedButtonBJ()
call DialogDisplayBJ(true,O13253,Player(0) )
endfunction
function O30051 takes nothing returns nothing
set O10991=CreateTrigger( )
call TriggerAddAction(O10991,function O30049)
endfunction
function O30133 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[1] ) )then
return false
endif
return true
endfunction
function O30230 takes nothing returns boolean
if(not(GetClickedButtonBJ() ==O6468[2] ) )then
return false
endif
return true
endfunction
function O30313 takes nothing returns nothing
if(O30133() )then
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_120")
call ConditionalTriggerExecute(O10416)
set O12053=true
else
endif
if(O30230() )then
call ConditionalTriggerExecute(O10416)
call DisplayTextToForce(GetPlayersAll(),"TRIGSTR_121")
else
endif
endfunction
function O30318 takes nothing returns nothing
set O11075=CreateTrigger( )
call TriggerRegisterDialogEventBJ(O11075,O13253)
call TriggerAddAction(O11075,function O30313)
endfunction
function O30418 takes nothing returns nothing
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),50.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),100.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),150.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),200.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),250.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),300.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),350.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(PolarProjectionBJ(GetUnitLoc(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel'))),400.00,GetUnitFacing(GroupPickRandomUnit(GetUnitsOfTypeIdAll('nfel')))),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
endfunction
function O30425 takes nothing returns nothing
set O11160=CreateTrigger( )
call TriggerAddAction(O11160,function O30418)
endfunction
function O30490 takes nothing returns boolean
if(not(O12053==true) )then
return false
endif
return true
endfunction
function O30551 takes nothing returns nothing
call AddSpecialEffectLocBJ(GetUnitLoc(GetTriggerUnit()),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(GetUnitLoc(GetTriggerUnit()),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(GetUnitLoc(GetTriggerUnit()),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(GetUnitLoc(GetTriggerUnit()),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(GetUnitLoc(GetTriggerUnit()),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
call TriggerSleepAction(0.10)
call AddSpecialEffectLocBJ(GetUnitLoc(GetTriggerUnit()),"Objects\\Spawnmodels\\Human\\HumanLargeDeathExplode\\HumanLargeDeathExplode.mdl")
endfunction
function O30634 takes nothing returns nothing
set O11286=CreateTrigger( )
call TriggerRegisterAnyUnitEventBJ(O11286,EVENT_PLAYER_UNIT_DEATH)
call TriggerAddCondition(O11286,Condition(function O30490) )
call TriggerAddAction(O11286,function O30551)
endfunction
function O30650 takes nothing returns nothing
call CreateQuestBJ(bj_QUESTTYPE_OPT_DISCOVERED,"TRIGSTR_122","TRIGSTR_123","ReplaceableTextures\\CommandButtons\\BTNAmbush.blp")
call CreateQuestBJ(bj_QUESTTYPE_OPT_DISCOVERED,"TRIGSTR_126","TRIGSTR_127","ReplaceableTextures\\CommandButtons\\BTNInfernal.blp")
call CreateQuestBJ(bj_QUESTTYPE_OPT_DISCOVERED,"TRIGSTR_124","TRIGSTR_125","ReplaceableTextures\\CommandButtons\\BTNStampede.blp")
call CreateQuestBJ(bj_QUESTTYPE_REQ_DISCOVERED,"TRIGSTR_128","TRIGSTR_129","ReplaceableTextures\\CommandButtons\\BTNMeatWagon.blp")
call CreateQuestBJ(bj_QUESTTYPE_REQ_DISCOVERED,"TRIGSTR_130","TRIGSTR_131","ReplaceableTextures\\CommandButtons\\BTNMurlocMutant.blp")
endfunction
function O30708 takes nothing returns nothing
set O11351=CreateTrigger( )
call TriggerAddAction(O11351,function O30650)
endfunction
function O30776 takes nothing returns nothing
call O14894( )
call O15441( )
call O16380( )
call O16395( )
call O16868( )
call O16974( )
call O17245( )
call O17841( )
call O17994( )
call O18403( )
call O18505( )
call O18830( )
call O19148( )
call O19258( )
call O19660( )
call O20277( )
call O20777( )
call O21169( )
call O21552( )
call O21763( )
call O22230( )
call O22694( )
call O22990( )
call O23142( )
call O23283( )
call O23823( )
call O23881( )
call O24018( )
call O24060( )
call O24227( )
call O24446( )
call O24655( )
call O24852( )
call O25149( )
call O25292( )
call O25796( )
call O26708( )
call O26977( )
call O27066( )
call O27381( )
call O27526( )
call O27655( )
call O27944( )
call O28095( )
call O28220( )
call O28889( )
call O29217( )
call O29340( )
call O29716( )
call O29979( )
call O30051( )
call O30318( )
call O30425( )
call O30634( )
call O30708( )
endfunction
function O30849 takes nothing returns nothing
call ConditionalTriggerExecute(O7559)
call ConditionalTriggerExecute(O11351)
endfunction
function O30946 takes nothing returns nothing
call SetPlayerStartLocation(Player(0),0)
call ForcePlayerStartLocation(Player(0),0)
call SetPlayerColor(Player(0),ConvertPlayerColor(0) )
call SetPlayerRacePreference(Player(0),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(0),false)
call SetPlayerController(Player(0),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(1),1)
call ForcePlayerStartLocation(Player(1),1)
call SetPlayerColor(Player(1),ConvertPlayerColor(1) )
call SetPlayerRacePreference(Player(1),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(1),false)
call SetPlayerController(Player(1),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(2),2)
call ForcePlayerStartLocation(Player(2),2)
call SetPlayerColor(Player(2),ConvertPlayerColor(2) )
call SetPlayerRacePreference(Player(2),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(2),false)
call SetPlayerController(Player(2),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(3),3)
call ForcePlayerStartLocation(Player(3),3)
call SetPlayerColor(Player(3),ConvertPlayerColor(3) )
call SetPlayerRacePreference(Player(3),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(3),false)
call SetPlayerController(Player(3),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(4),4)
call ForcePlayerStartLocation(Player(4),4)
call SetPlayerColor(Player(4),ConvertPlayerColor(4) )
call SetPlayerRacePreference(Player(4),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(4),false)
call SetPlayerController(Player(4),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(5),5)
call ForcePlayerStartLocation(Player(5),5)
call SetPlayerColor(Player(5),ConvertPlayerColor(5) )
call SetPlayerRacePreference(Player(5),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(5),false)
call SetPlayerController(Player(5),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(6),6)
call ForcePlayerStartLocation(Player(6),6)
call SetPlayerColor(Player(6),ConvertPlayerColor(6) )
call SetPlayerRacePreference(Player(6),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(6),false)
call SetPlayerController(Player(6),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(7),7)
call ForcePlayerStartLocation(Player(7),7)
call SetPlayerColor(Player(7),ConvertPlayerColor(7) )
call SetPlayerRacePreference(Player(7),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(7),false)
call SetPlayerController(Player(7),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(8),8)
call ForcePlayerStartLocation(Player(8),8)
call SetPlayerColor(Player(8),ConvertPlayerColor(8) )
call SetPlayerRacePreference(Player(8),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(8),false)
call SetPlayerController(Player(8),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(9),9)
call ForcePlayerStartLocation(Player(9),9)
call SetPlayerColor(Player(9),ConvertPlayerColor(9) )
call SetPlayerRacePreference(Player(9),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(9),false)
call SetPlayerController(Player(9),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(10),10)
call ForcePlayerStartLocation(Player(10),10)
call SetPlayerColor(Player(10),ConvertPlayerColor(10) )
call SetPlayerRacePreference(Player(10),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(10),false)
call SetPlayerController(Player(10),MAP_CONTROL_USER)
call SetPlayerStartLocation(Player(11),11)
call ForcePlayerStartLocation(Player(11),11)
call SetPlayerColor(Player(11),ConvertPlayerColor(11) )
call SetPlayerRacePreference(Player(11),RACE_PREF_HUMAN)
call SetPlayerRaceSelectable(Player(11),false)
call SetPlayerController(Player(11),MAP_CONTROL_COMPUTER)
endfunction
function O30987 takes nothing returns nothing
call SetPlayerTeam(Player(0),0)
call SetPlayerTeam(Player(1),0)
call SetPlayerTeam(Player(2),0)
call SetPlayerTeam(Player(3),0)
call SetPlayerTeam(Player(4),0)
call SetPlayerTeam(Player(5),0)
call SetPlayerTeam(Player(6),0)
call SetPlayerTeam(Player(7),0)
call SetPlayerTeam(Player(8),0)
call SetPlayerTeam(Player(9),0)
call SetPlayerTeam(Player(10),0)
call SetPlayerTeam(Player(11),1)
endfunction
function O31081 takes nothing returns nothing
call SetStartLocPrioCount(0,3)
call SetStartLocPrio(0,0,4,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(0,1,7,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(0,2,8,MAP_LOC_PRIO_LOW)
call SetStartLocPrioCount(1,3)
call SetStartLocPrio(1,0,4,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(1,1,5,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(1,2,9,MAP_LOC_PRIO_HIGH)
call SetStartLocPrioCount(2,3)
call SetStartLocPrio(2,0,5,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(2,1,6,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(2,2,10,MAP_LOC_PRIO_HIGH)
call SetStartLocPrioCount(3,3)
call SetStartLocPrio(3,0,6,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(3,1,7,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(3,2,8,MAP_LOC_PRIO_HIGH)
call SetStartLocPrioCount(4,3)
call SetStartLocPrio(4,0,0,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(4,1,1,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(4,2,9,MAP_LOC_PRIO_LOW)
call SetStartLocPrioCount(5,3)
call SetStartLocPrio(5,0,1,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(5,1,2,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(5,2,9,MAP_LOC_PRIO_HIGH)
call SetStartLocPrioCount(6,3)
call SetStartLocPrio(6,0,2,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(6,1,3,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(6,2,10,MAP_LOC_PRIO_HIGH)
call SetStartLocPrioCount(7,3)
call SetStartLocPrio(7,0,0,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(7,1,3,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(7,2,8,MAP_LOC_PRIO_HIGH)
call SetStartLocPrioCount(8,3)
call SetStartLocPrio(8,0,3,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(8,1,7,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(8,2,10,MAP_LOC_PRIO_LOW)
call SetStartLocPrioCount(9,3)
call SetStartLocPrio(9,0,1,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(9,1,5,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(9,2,10,MAP_LOC_PRIO_LOW)
call SetStartLocPrioCount(10,4)
call SetStartLocPrio(10,0,2,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(10,1,6,MAP_LOC_PRIO_HIGH)
call SetStartLocPrio(10,2,8,MAP_LOC_PRIO_LOW)
call SetStartLocPrio(10,3,9,MAP_LOC_PRIO_LOW)
endfunction
function main takes nothing returns nothing
call SetCameraBounds( -2048.0+GetCameraMargin(CAMERA_MARGIN_LEFT), -2048.0+GetCameraMargin(CAMERA_MARGIN_BOTTOM),2048.0-GetCameraMargin(CAMERA_MARGIN_RIGHT),2048.0-GetCameraMargin(CAMERA_MARGIN_TOP), -2048.0+GetCameraMargin(CAMERA_MARGIN_LEFT),2048.0-GetCameraMargin(CAMERA_MARGIN_TOP),2048.0-GetCameraMargin(CAMERA_MARGIN_RIGHT), -2048.0+GetCameraMargin(CAMERA_MARGIN_BOTTOM) )
call SetDayNightModels("Environment\\DNC\\DNCLordaeron\\DNCLordaeronTerrain\\DNCLordaeronTerrain.mdl","Environment\\DNC\\DNCLordaeron\\DNCLordaeronUnit\\DNCLordaeronUnit.mdl")
call NewSoundEnvironment("Default")
call SetAmbientDaySound("BlackCitadelDay")
call SetAmbientNightSound("BlackCitadelNight")
call SetMapMusic("Music",true,0)
call O14386( )
call O14763( )
call O14677( )
call InitBlizzard( )
call O14260( )
call O30776( )
call O30849( )
endfunction
function config takes nothing returns nothing
call SetMapName("TRIGSTR_001")
call SetMapDescription("TRIGSTR_003")
call SetPlayers(12)
call SetTeams(12)
call SetGamePlacement(MAP_PLACEMENT_TEAMS_TOGETHER)
call DefineStartLocation(0, -256.0,640.0)
call DefineStartLocation(1,640.0,256.0)
call DefineStartLocation(2,256.0, -640.0)
call DefineStartLocation(3, -640.0, -256.0)
call DefineStartLocation(4,256.0,640.0)
call DefineStartLocation(5,640.0, -256.0)
call DefineStartLocation(6, -256.0, -640.0)
call DefineStartLocation(7, -640.0,256.0)
call DefineStartLocation(8, -384.0,0.0)
call DefineStartLocation(9,384.0,0.0)
call DefineStartLocation(