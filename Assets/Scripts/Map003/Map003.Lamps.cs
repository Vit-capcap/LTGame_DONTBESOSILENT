using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public partial class Map003
{
    [SerializeField, HideInInspector] private int lampEveryCells = 5;
    [SerializeField, HideInInspector] private float corridorLampBrightness = 5f;
    [SerializeField, HideInInspector] private float corridorLampRange = 12f;
    [SerializeField, HideInInspector] private float emergencyLampBrightness = 2.4f;
    [SerializeField, HideInInspector] private float corridorAmbient = .10f;
    [SerializeField, HideInInspector] private float darkRoomAmbient = .04f;

    [SerializeField, HideInInspector] private float lampHeight = 6.18f;
    [SerializeField, HideInInspector] private float lampAngle = 100f;
    [SerializeField, HideInInspector] private Color corridorLampColor = new Color(1f,.84f,.64f);
    [SerializeField, HideInInspector] private Color emergencyLampColor = new Color(1f,.25f,.12f);
    [SerializeField, HideInInspector] private bool lampsAtJunctions = true;
    [SerializeField, HideInInspector] private Transform[] lampMarkers;
    [SerializeField, HideInInspector] private bool cycleLights = true;
    [SerializeField, HideInInspector] private float lightOnSeconds = 300f;
    [SerializeField, HideInInspector] private float lightOffSeconds = 60f;
    [SerializeField, HideInInspector] private Light[] emergencyLights;
    private bool circuitOn=true;
    private float localRoundStarted;

    private bool HasLampMarkers => LightingSettings.lampMarkers!=null && LightingSettings.lampMarkers.Any(marker=>marker!=null);

    private bool ShouldPlaceLamp(bool[,,] grid,int level,Vector2Int cell)
    {
        if(HasLampMarkers) return false;
        if ((cell.x + cell.y) % Mathf.Max(1, LightingSettings.lampEveryCells) == 0) return true;
        return LightingSettings.lampsAtJunctions && Directions.Count(direction=>
            HasFloor(grid,level,cell+direction) && RoomAt(level,cell+direction)<0)>=3;
    }

    private void BuildManualLamps(List<Light> circuit,List<Renderer> fixtures)
    {
        if(!HasLampMarkers) return;
        foreach(var mark in LightingSettings.lampMarkers)
        {
            if(mark==null) continue;
            var local=generatedRoot.InverseTransformPoint(mark.position);
            BuildLamp(local-Vector3.up*LightingSettings.lampHeight,generatedRoot,false,circuit,fixtures);
        }
    }

    private void ApplyLampSettings()
    {
        ApplyTo(circuitLights,false);
        ApplyTo(emergencyLights,true);

        void ApplyTo(Light[] lamps,bool emergency)
        {
            if(lamps==null) return;
            foreach(var lamp in lamps)
            {
                if(lamp==null) continue;
                lamp.intensity=emergency?LightingSettings.emergencyLampBrightness:LightingSettings.corridorLampBrightness;
                lamp.range=emergency?9f:LightingSettings.corridorLampRange;
                lamp.color=emergency?LightingSettings.emergencyLampColor:LightingSettings.corridorLampColor;
                lamp.spotAngle=LightingSettings.lampAngle;
                lamp.innerSpotAngle = lamp.spotAngle * .65f;
                lamp.shadows = LightShadows.None;
            }
        }
    }

    internal void ApplyRoundLighting(float elapsed)
    {
        float on=Mathf.Max(1f,LightingSettings.lightOnSeconds), off=Mathf.Max(0f,LightingSettings.lightOffSeconds);
        bool power=!PumpRunning && (!LightingSettings.cycleLights || Mathf.Repeat(Mathf.Max(0f,elapsed),on+off)<on);
        if(power==circuitOn || circuitLights==null) return;
        circuitOn=power;
        ApplyVisionForCircuit();
        SetCircuitFixtures(power);
        nextBeamRefresh=0f;
        RefreshPaletteSurfaces();
    }

    private void SetCircuitFixtures(bool power)
    {
        if (circuitLights != null)
            foreach (var light in circuitLights)
                if (light != null) light.enabled = power;

        var fixtureMaterial = Mat(power ? "Lamp" : "LampOff");
        if (circuitFixtures != null)
            foreach (var fixture in circuitFixtures)
                if (fixture != null) fixture.sharedMaterial = fixtureMaterial;
    }

    private void BuildLamp(Vector3 position, Transform parent, bool emergency,
        List<Light> circuit, List<Renderer> fixtures)
    {
        Transform fixture = Marker(emergency ? "Đèn tròn khẩn cấp" : "Đèn tròn trần", parent,
            position + Vector3.up * LightingSettings.lampHeight);
        BuildLampDisc(fixture, "Chụp đèn", Vector3.zero, .88f, .20f, Mat("Steel"));
        Renderer lens = BuildLampDisc(fixture, "Mặt đèn phát sáng", Vector3.down * .14f,
            .72f, .08f, Mat(emergency ? "Emergency" : "Lamp"));
        Transform socket = Marker("Spot Light chiếu xuống", fixture, Vector3.down * .2f);
        socket.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var light = socket.gameObject.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = emergency ? LightingSettings.emergencyLampColor : LightingSettings.corridorLampColor;
        light.intensity = emergency ? LightingSettings.emergencyLampBrightness : LightingSettings.corridorLampBrightness;
        light.range = emergency ? 9f : LightingSettings.corridorLampRange;
        light.spotAngle = LightingSettings.lampAngle;
        light.innerSpotAngle = light.spotAngle * .65f;
        light.shadows = LightShadows.None;
        if (emergency)
            return;
        circuit.Add(light);
        fixtures.Add(lens);
    }

    private static Renderer BuildLampDisc(Transform fixture, string name, Vector3 offset, float diameter,
        float height, Material material)
    {
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = name;
        disc.transform.SetParent(fixture, false);
        disc.transform.localPosition = offset;
        disc.transform.localScale = new Vector3(diameter, height * .5f, diameter);
        disc.GetComponent<Collider>().enabled = false;
        var renderer = disc.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

}
