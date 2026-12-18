using System;
using UnityEngine;
using UnityEngine.UI;

namespace PressurePump.Rooms
{
    internal static class RoundHudUi
    {
        internal static Button Button(Font font, Color text, Transform parent,string word,float ax,float ay,float x,float y,float w,float h,Action action)
        {
            var node=Rect(parent,word,ax,ay,x,y,w,h);
            var image=node.gameObject.AddComponent<Image>(); image.color=new Color(.13f,.26f,.27f);
            var button=node.gameObject.AddComponent<Button>(); button.targetGraphic=image;
            button.navigation=new global::UnityEngine.UI.Navigation { mode = global::UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(()=>{ if(Cursor.lockState!=CursorLockMode.Locked) action(); });
            Label(font,node,"Chữ",.5f,.5f,0,0,w-9,h,word,16,text,true,TextAnchor.MiddleCenter);
            return button;
        }
        internal static Text Label(Font font, Transform parent,string name,float ax,float ay,float x,float y,float w,float h,string value,int size,
            Color tint,bool bold=false,TextAnchor alignment=TextAnchor.MiddleLeft)
        {
            var label=Rect(parent,name,ax,ay,x,y,w,h).gameObject.AddComponent<Text>();
            label.text=value; label.font=font;label.fontSize=size;label.supportRichText=false;
            label.color=tint;label.alignment=alignment;label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            label.raycastTarget=false;
            return label;
        }
        internal static RectTransform Card(Color panel, Transform parent,string name,float ax,float ay,float x,float y,float w,float h)
        {
            var node=Rect(parent,name,ax,ay,x,y,w,h);node.gameObject.AddComponent<Image>().color=panel;return node;
        }
        internal static RectTransform Rect(Transform parent,string name,float ax,float ay,float x,float y,float w,float h)
        {
            var node=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent,false);node.anchorMin=node.anchorMax=node.pivot=new Vector2(ax,ay);
            node.sizeDelta=new Vector2(w,h);node.anchoredPosition=new Vector2(x,y);return node;
        }
    }
}
