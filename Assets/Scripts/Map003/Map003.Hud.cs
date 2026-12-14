using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using PressurePump.Navigation;

public partial class Map003
{
    private float nextSoloHudDraw;
    private string soloHudStatus;
    internal Map003Hud HudOverlay => GetComponent<Map003Hud>();
    internal bool HudIsOpen => HudOverlay?.IsOpen==true;

    private Map003Hud EnsureHud()
    {
        var hud=HudOverlay;
        if(hud!=null) return hud;
#if UNITY_EDITOR
        if(!Application.isPlaying) return UnityEditor.Undo.AddComponent<Map003Hud>(gameObject);
#endif
        return gameObject.AddComponent<Map003Hud>();
    }

    internal Map003Hud BuildRoundHud()
    {
        if(!showHud) return null;
        var hud=EnsureHud();
        hud.Build(transform);
        return hud;
    }

    private void UpdateSoloHud()
    {
        if(!showHud || Time.unscaledTime<nextSoloHudDraw) return;
        nextSoloHudDraw=Time.unscaledTime+.14f;
        var hud=BuildRoundHud();
        var viewPlayer=previewPlayer!=null?previewPlayer:players.FirstOrDefault();
        var mission=items?.SoloMission(viewPlayer);
        bool found=items!=null&&items.HasSoloMissionItem(viewPlayer);
        hud.SelectItem=id=>
        {
            if(viewPlayer!=null&&CanAct(viewPlayer)&&!SoloRoundEnded)
                items.SelectSoloItem(viewPlayer,id);
        };
        hud.Restart=RestartMap003Solo;
        hud.Leave=()=>SceneNavigation.TryGo(GameScene.MainHub,out soloHudStatus);
        var bag=items.SoloBag(viewPlayer).ToList();
        if (KeysCollected > 0 && !PumpRunning)
            bag.InsertRange(0, activeKeys.Where(key => key.model != null && !key.model.gameObject.activeSelf)
                .OrderBy(key => key.number).Select(key => new Map003Hud.Item
                {
                    kind = "key",
                    name = items.KeyNameFor(key.number),
                    icon = items.KeyIconFor(key.number),
                    count = 1
                }));
        items.TryGetSupportHint(viewPlayer,out string guidance);
        string status=Escaped?"Đã thoát":SoloDefeated?"Cả đội đã chết":SoloTimeExpired?"Hết giờ · Thua":
            ExitOpen?$"Cửa đã mở · Đã thoát {exitedPlayers.Count}/{players.Count}":
            PumpRunning?$"Nước rút · {FormatTime(Mathf.CeilToInt(SharedPumpDuration - pumpElapsed))}":"Cửa đóng";
        hud.Draw(new Map003Hud.Data
        {
            monsterPortrait=GetComponent<Map003Monster>()?.portrait,
            monsterName=GetComponent<Map003Monster>()?.DisplayName,
            progress=$"CHÌA {KeysCollected}/3 · {status}",
            location=viewPlayer!=null ? DescribePlayerLocation(viewPlayer.position) : null,
            elapsedSeconds=SoloElapsed,
            clock=FormatTime(SoloElapsed)+"   ·   SOLO",
            objective=PumpRunning?(ExitOpen?"Cửa thoát đã mở":"Trạm đã nhận đủ ba chìa"):null,
            note=soloHudStatus??guidance,
            heldCaption=viewPlayer!=null&&items.SoloHeldKind(viewPlayer) is string kind
                ?"Đang cầm · "+(items.Find(kind)?.label??kind):"Tay trống",
            ended=SoloRoundEnded,
            resultText=(Escaped?"ĐÃ THOÁT":SoloDefeated?"ĐÃ CHẾT":"HẾT GIỜ")+"\n\n"+
                (mission!=null?(found?"Nhiệm vụ phụ hoàn thành":"Nhiệm vụ phụ chưa hoàn thành"):""),
            controls=Controls.GameplaySummary(false),
            mission=mission?.label,
            missionKind=items.SoloMissionKind(viewPlayer),
            missionIcon=mission?.icon,
            missionFound=found,
            bag=bag,
            players=players.Where(player=>player!=null).Select((player,index)=>new Map003Hud.Player
            {
                slot=index,
                name=player==viewPlayer?"Bạn":$"Người chơi {index+1}",
                dead=!CanAct(player),
                status=exitedPlayers.Contains(player)?"Đã thoát":!CanAct(player)?"Đã chết":
                    player.GetComponent<Map003PlayerCondition>()?.IsInjured==true?"Bị thương":"Còn sống"
            })
        });
    }

    private void RestartMap003Solo()
    {
        if(sharedRound) return;
#if UNITY_EDITOR
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(gameObject.scene.path,
            new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(gameObject.scene.path,LoadSceneMode.Single);
#endif
    }
}
