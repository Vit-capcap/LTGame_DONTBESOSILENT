using UnityEngine;

public partial class Map003Items
{
    private static Transform CreateDefaultItem(string id,string label,Transform parent,Color tint,float scale)
    {
        var root=new GameObject(label).transform;
        root.SetParent(parent,false);
        root.localScale=Vector3.one*(Mathf.Max(.05f,scale)/.45f);
        switch(id)
        {
            case "key":
                Part(PrimitiveType.Cylinder,new Vector3(-.17f,0,0),new Vector3(.28f,.034f,.28f));
                Part(PrimitiveType.Cube,new Vector3(.07f,0,0),new Vector3(.38f,.058f,.065f));
                Part(PrimitiveType.Cube,new Vector3(.20f,0,.05f),new Vector3(.058f,.058f,.114f));
                break;
            case "coin":
                Part(PrimitiveType.Cylinder,Vector3.zero,new Vector3(.35f,.045f,.35f));
                break;
            case "stone":
                var stone=Part(PrimitiveType.Sphere,Vector3.zero,new Vector3(.31f,.25f,.36f));
                stone.localEulerAngles=new Vector3(15,28,12);
                break;
            case "flashlight":
                Part(PrimitiveType.Cylinder,Vector3.zero,new Vector3(.16f,.22f,.16f)).localEulerAngles=Vector3.right*90f;
                Part(PrimitiveType.Cylinder,Vector3.forward*.20f,new Vector3(.25f,.065f,.25f)).localEulerAngles=Vector3.right*90f;
                break;
            case "stick":
                Part(PrimitiveType.Cylinder,Vector3.zero,new Vector3(.10f,.5f,.10f)).localEulerAngles=Vector3.right*90f;
                break;
            case "phone":
                Part(PrimitiveType.Cube,Vector3.zero,new Vector3(.25f,.048f,.44f));
                break;
            case "slippers":
                Part(PrimitiveType.Cube,new Vector3(-.09f,0,0),new Vector3(.15f,.045f,.32f));
                Part(PrimitiveType.Cube,new Vector3(.09f,0,0),new Vector3(.15f,.045f,.32f));
                break;
            case "map":
                Part(PrimitiveType.Cube,Vector3.zero,new Vector3(.43f,.036f,.34f));
                break;
            case "mission1":
                Part(PrimitiveType.Cylinder,Vector3.zero,new Vector3(.13f,.23f,.13f)).localEulerAngles=Vector3.forward*90f;
                Part(PrimitiveType.Cylinder,Vector3.right*.23f,new Vector3(.18f,.04f,.18f)).localEulerAngles=Vector3.forward*90f;
                Part(PrimitiveType.Cylinder,Vector3.left*.23f,new Vector3(.18f,.04f,.18f)).localEulerAngles=Vector3.forward*90f;
                break;
            case "mission2":
                Part(PrimitiveType.Cylinder,Vector3.zero,new Vector3(.38f,.06f,.38f));
                Part(PrimitiveType.Cylinder,Vector3.up*.14f,new Vector3(.15f,.09f,.15f));
                break;
            case "mission3":
                Part(PrimitiveType.Cylinder,Vector3.up*.09f,new Vector3(.34f,.09f,.34f)).localEulerAngles=Vector3.forward*90f;
                Part(PrimitiveType.Cylinder,Vector3.down*.12f,new Vector3(.11f,.1f,.11f));
                break;
            case "mission4":
                Part(PrimitiveType.Cylinder,Vector3.zero,new Vector3(.28f,.25f,.28f));
                Part(PrimitiveType.Cylinder,Vector3.up*.24f,new Vector3(.35f,.04f,.35f));
                break;
            default:
                Part(PrimitiveType.Capsule,Vector3.zero,new Vector3(.22f,.28f,.22f)).localEulerAngles=Vector3.forward*90f;
                Part(PrimitiveType.Cylinder,Vector3.right*.16f,new Vector3(.25f,.04f,.25f)).localEulerAngles=Vector3.forward*90f;
                break;
        }
        SetTint(root.gameObject,tint);
        return root;

        Transform Part(PrimitiveType shape,Vector3 place,Vector3 size)
        {
            var part=Primitive(shape,root,"Mô hình tạm",id is "key" or "coin"?"Key":"Support");
            part.transform.localPosition=place;
            part.transform.localScale=size;
            return part.transform;
        }
    }
}
