using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Map003ItemKey : MonoBehaviour
{
    [HideInInspector] public GameObject prefab;
    [HideInInspector] public Sprite icon;
    [HideInInspector]
    public Transform[] markers = Array.Empty<Transform>();

}
