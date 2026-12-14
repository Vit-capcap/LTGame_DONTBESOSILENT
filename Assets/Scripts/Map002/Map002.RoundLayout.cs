using System.Collections.Generic;
using UnityEngine;

public partial class Map002
{
    private bool usesSharedGameplay;
    private bool roundLightsOn = true;
    private bool roundGateOpen;
    private Vector3 roundGateClosed;
    private Light roundTorch;
    private bool roundLightViewChanged;

    internal Transform RoundLayout => usesSharedGameplay ? layoutRoot : null;
    internal Transform PreviewLayout => layoutRoot;
    internal float RoundCellSize => builtWidth/Layout[0].Length;
    internal int RoundColumns => Layout[0].Length;
    internal int RoundRows => Layout.Length;
    internal IReadOnlyList<Transform> RoundSupportMarkers => supportItems;
    internal Vector3 RoundGatePosition => door.parent.position;
    internal Vector3 RoundDefaultStation(int index)
    {
        // 01 and 02 use separate flooded corridors; 03 remains on the raised dry floor.
        int col=index==0?17:index==1?19:22;
        int row=index==0?15:index==1?25:21;
        float size=RoundCellSize;
        return layoutRoot.TransformPoint(new Vector3((col+.5f-RoundColumns*.5f)*size,0,
            (RoundRows*.5f-row-.5f)*size));
    }

    internal float RoundWaterHeight => water != null ? water.waterHeight : .1f;
    internal bool RoundGatePassable => roundGateOpen && door != null && !door.gameObject.activeSelf;
    internal float RoundGroundHeight(Vector3 local)
    {
        float size=RoundCellSize;
        int col=Mathf.FloorToInt((local.x+builtWidth*.5f)/size);
        int row=Mathf.FloorToInt((BuiltDepth*.5f-local.z)/size);
        return row>=0&&row<RoundRows&&col>=0&&col<RoundColumns&&GroundKind(col,row)=='.' ? .36f : 0;
    }

    internal bool RoundTileAllowsMovement(int col,int row)
    {
        char tile = Layout[row][col];
        return tile != '#' && tile != 'D' && tile != 'X';
    }

    internal float RoundLightExposure(Vector3 target)
    {
        float exposure=0;
        foreach(var lamp in lamps)
        {
            if(lamp==null || !lamp.isActiveAndEnabled) continue;
            Vector3 delta=target-lamp.transform.position;
            if(delta.sqrMagnitude>=lamp.range*lamp.range ||
                Vector3.Dot(delta.normalized,lamp.transform.forward)<Mathf.Cos(lamp.spotAngle*.5f*Mathf.Deg2Rad)) continue;
            exposure=Mathf.Max(exposure,1-delta.magnitude/lamp.range);
        }
        return exposure;
    }

    internal void SetRoundLightPower(bool on)
    {
        if(roundLightsOn==on) return;
        roundLightsOn=on;
        RefreshLighting(roundGateOpen,roundGateOpen);
        if(water!=null) water.SetLightsOn(on);
    }

    internal void SetRoundView(Camera camera,Light torch)
    {
        if(camera!=null) lightingCamera=camera;
        roundLightViewChanged |= roundTorch!=torch || (torch!=null && torch.enabled);
        roundTorch=torch;
    }

    internal void EmitRoundRipple(Vector3 position,float strength)
    {
        if(water!=null) water.EmitRipple(position,strength);
    }

    internal void ShowRoundGate(bool open)
    {
        if(door==null || !open) return;
        if(!roundGateOpen)
        {
            roundGateOpen = true;
            RefreshLighting(true,true);
        }
        if(!door.gameObject.activeSelf) return;
        Vector3 raised = roundGateClosed+Vector3.up*(ceilingHeight+.2f);
        door.localPosition = Vector3.MoveTowards(door.localPosition,raised,3.5f*Time.deltaTime);
        if((door.localPosition-raised).sqrMagnitude<.0025f) door.gameObject.SetActive(false);
    }
}
