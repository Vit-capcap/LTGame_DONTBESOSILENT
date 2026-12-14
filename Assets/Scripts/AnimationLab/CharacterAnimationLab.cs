using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.EventSystems;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PressurePump.Tools
{
    public sealed class CharacterAnimationLab : MonoBehaviour
    {
        [Header("Nhân vật thử nghiệm")]
        public GameObject[] characterPrefabs;
        public AnimationClip[] extraClips;
        [Tooltip("Tự tìm mẫu ở thư mục này khi chạy thử trong Unity Editor.")]
        public string characterFolder="Assets/Characters/Players";

        [Header("Chạy và nhảy thử")]
        [Min(.1f)] public float walkSpeed=2.6f;
        [Min(.1f)] public float runSpeed=5.4f;
        [Min(.1f)] public float jumpHeight=1.15f;
        [Min(1)] public float gravity=19;
        [Range(.1f,3)] public float playbackSpeed=1;

        private Camera labCamera;
        private Transform pivot;
        private GameObject model;
        private Animator animator;
        private PlayableGraph graph;
        private AnimationPlayableOutput output;
        private AnimationClipPlayable playable;
        private AnimationClip activeClip;
        private bool activeLoop, movingJump, airborneClipStarted;
        private string state="Đứng yên", warning="";
        private float orbit=-28,pitch=16, elevation,vertical,jumpTime,landTime,modelHeight=1.75f;
        private int characterIndex;
        private readonly List<GameObject> characters=new List<GameObject>();
        private readonly List<AnimationClip> clips=new List<AnimationClip>();
        private readonly Dictionary<string,AnimationClip> actions=new Dictionary<string,AnimationClip>(StringComparer.Ordinal);
        private readonly List<Material> materials=new List<Material>();
        private Text selectedText,coverageText,playbackText,clipCountText;
        private RectTransform clipList;
        private Font font;
        private static readonly Color Panel=new Color(.047f,.075f,.10f,.965f);
        private static readonly Color Accent=new Color(.49f,.92f,.77f);
        private static readonly Color Ink=new Color(.89f,.94f,.97f);

        private void Start()
        {
            BuildRoom();
            BuildUi();
            FindCharacters();
            if(characters.Count>0) SelectCharacter(0);
            else
            {
                selectedText.text="Chưa có nhân vật";
                coverageText.text="Kéo prefab vào Character Prefabs trong Inspector rồi Play lại.";
            }
        }

        private void FindCharacters()
        {
            foreach(var prefab in characterPrefabs??Array.Empty<GameObject>())
                if(prefab!=null&&!characters.Contains(prefab)) characters.Add(prefab);
#if UNITY_EDITOR
            if(characters.Count>0||!AssetDatabase.IsValidFolder(characterFolder)) return;
            var paths=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string id in AssetDatabase.FindAssets("t:GameObject",new[]{characterFolder}))
                paths.Add(AssetDatabase.GUIDToAssetPath(id));

            var covered=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string path in paths)
            {
                if(!path.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)) continue;
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(prefab==null) continue;
                characters.Add(prefab);
                foreach(string dependency in AssetDatabase.GetDependencies(path,true))
                    covered.Add(dependency);
            }
            foreach(string path in paths)
            {
                if(!path.EndsWith(".fbx",StringComparison.OrdinalIgnoreCase)||covered.Contains(path)) continue;
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(prefab!=null) characters.Add(prefab);
            }
#endif
        }

        private void SelectCharacter(int index)
        {
            if(characters.Count==0) return;
            if(graph.IsValid()) graph.Destroy();
            activeClip=null; playable=default;
            if(model!=null) { model.SetActive(false); Destroy(model); }
            characterIndex=(index+characters.Count)%characters.Count;
            var prefab=characters[characterIndex];
            pivot.gameObject.SetActive(false);
            pivot.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,150,0));
            model=Instantiate(prefab,pivot,false);
            model.SetActive(true);
            foreach(var script in model.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled=false;
            foreach(var camera in model.GetComponentsInChildren<Camera>(true)) camera.enabled=false;
            foreach(var listener in model.GetComponentsInChildren<AudioListener>(true)) listener.enabled=false;
            foreach(var light in model.GetComponentsInChildren<Light>(true)) light.enabled=false;
            foreach(var shape in model.GetComponentsInChildren<Collider>(true)) shape.enabled=false;
            foreach(var rb in model.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic=true; rb.detectCollisions=false; }

            animator=model.GetComponentInChildren<Animator>(true);
            clips.Clear(); actions.Clear();
            if(animator!=null)
            {
                foreach(var clip in animator.runtimeAnimatorController?.animationClips??Array.Empty<AnimationClip>()) AddClip(clip);
                animator.applyRootMotion=false;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            }
            var rig=CollectModelClips(prefab);
            foreach(var clip in extraClips??Array.Empty<AnimationClip>()) AddClip(clip);
            if(animator==null&&clips.Count>0) animator=model.AddComponent<Animator>();
            if(animator!=null)
            {
                if((animator.avatar==null||!animator.avatar.isValid)&&rig!=null) animator.avatar=rig;
                animator.enabled=true;
                animator.applyRootMotion=false;
                animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            }

            pivot.gameObject.SetActive(true);
            FrameModel();
            elevation=vertical=jumpTime=landTime=0;
            movingJump=false; state="Đứng yên";
            selectedText.text=$"{prefab.name}\nMẫu {characterIndex+1}/{characters.Count}";
            coverageText.text=Coverage();
            RebuildClipList();
            if(animator!=null&&clips.Count>0)
            {
                graph=PlayableGraph.Create("Kiểm tra animation");
                graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                output=AnimationPlayableOutput.Create(graph,"Nhân vật",animator);
                graph.Play();
            }
            PlayAction("idle");
            UpdateCamera(true);
        }

        private Avatar CollectModelClips(GameObject prefab)
        {
            Avatar rig=null;
#if UNITY_EDITOR
            string path=AssetDatabase.GetAssetPath(prefab);
            if(string.IsNullOrEmpty(path)) return null;
            foreach(string file in AssetDatabase.GetDependencies(path,true))
            {
                string ext=Path.GetExtension(file);
                if(!string.Equals(ext,".fbx",StringComparison.OrdinalIgnoreCase)&&
                   !string.Equals(ext,".anim",StringComparison.OrdinalIgnoreCase)) continue;
                foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(file))
                {
                    if(asset is AnimationClip clip) AddClip(clip);
                    else if(asset is Avatar avatar&&avatar.isHuman&&avatar.isValid&&rig==null) rig=avatar;
                }
            }
#endif
            return rig;
        }

        private void AddClip(AnimationClip clip)
        {
            if(clip==null||clip.legacy||clip.name.StartsWith("__preview__",StringComparison.Ordinal)||clips.Contains(clip)) return;
            clips.Add(clip);
            string key=ActionId(clip.name);
            if(!actions.ContainsKey(key)||string.Equals(clip.name,key,StringComparison.OrdinalIgnoreCase))
                actions[key]=clip;
        }

        private static string ActionId(string name)
        {
            int split=Math.Max(name.LastIndexOf('|'),name.LastIndexOf(':'));
            string value=name.Substring(split+1).Trim().ToLowerInvariant().Replace(' ','_').Replace('-','_');
            switch(value)
            {
                case "walking": case "walk_forward": return "walk";
                case "running": case "run_forward": case "sprint": case "jog": return "run";
                case "jump": case "jumpair": case "jump_loop": case "jump_in_place": return "jump_air";
                case "jumpstart": case "jump_takeoff": return "jump_start";
                case "jumpland": case "land": return "jump_land";
                case "crawl_forward": return "crawl";
                default: return value;
            }
        }

        private string Coverage()
        {
            string Found(string key)=>actions.ContainsKey(key)?"Có":"Thiếu";
            string jump=actions.ContainsKey("jump_air")?"Có":actions.ContainsKey("jump_start")?"Chỉ có cất cánh":"Thiếu";
            return $"Đứng: {Found("idle")}    Đi: {Found("walk")}    Chạy: {Found("run")}\n"+
                $"Nhảy: {jump}    Tiếp đất: {Found("jump_land")}\n"+
                (animator==null?"Prefab chưa có Animator.":animator.avatar!=null&&animator.avatar.isHuman?
                    "Avatar Humanoid":"Kiểm tra xương nếu clip không khớp mẫu.");
        }

        private void FrameModel()
        {
            var renderers=model.GetComponentsInChildren<Renderer>();
            Bounds combined=default;
            bool found=false;
            foreach(var renderer in renderers)
            {
                if(!renderer.enabled) continue;
                if(renderer.shadowCastingMode==ShadowCastingMode.ShadowsOnly) renderer.shadowCastingMode=ShadowCastingMode.On;
                if(found) combined.Encapsulate(renderer.bounds);
                else { combined=renderer.bounds; found=true; }
            }
            if(!found) { modelHeight=1.75f; return; }
            modelHeight=Mathf.Max(.2f,Mathf.Max(combined.size.y,combined.size.x*.55f));
            var center=combined.center;
            model.transform.position+=pivot.position-new Vector3(center.x,combined.min.y,center.z);
        }

        private bool PlayClip(AnimationClip clip,bool loop,bool restart=false)
        {
            if(clip==null||!graph.IsValid())
            { warning="Chưa có clip hoặc Animator phù hợp."; return false; }
            if(clip.isHumanMotion&&(animator.avatar==null||!animator.avatar.isHuman||!animator.avatar.isValid))
            { warning="Clip này cần Avatar Humanoid hợp lệ."; return false; }
            if(clip==activeClip&&loop==activeLoop&&!restart) return true;
            if(playable.IsValid()&&playable.GetGraph().Equals(graph)) graph.DestroyPlayable(playable);
            activeClip=clip; activeLoop=loop;
            playable=AnimationClipPlayable.Create(graph,clip);
            playable.SetApplyFootIK(false);
            playable.SetDuration(clip.length);
            output.SetSourcePlayable(playable);
            warning="";
            return true;
        }

        private bool PlayAction(string key,bool loop=true,bool restart=false)
        {
            if(actions.TryGetValue(key,out var clip)) return PlayClip(clip,loop,restart);
            warning=$"Thiếu clip {key} ở mẫu đang chọn.";
            return false;
        }

        private void PreviewAction(string key,string label)
        {
            if(model==null) return;
            ResetJump();
            state=label;
            PlayAction(key,true,true);
        }

        private void ResetJump()
        {
            movingJump=false; elevation=vertical=jumpTime=landTime=0;
            if(pivot!=null) pivot.position=new Vector3(pivot.position.x,0,pivot.position.z);
        }
        private void BeginJump()
        {
            if(model==null||movingJump) return;
            state="Nhảy";
            movingJump=true; elevation=jumpTime=landTime=0;
            vertical=Mathf.Sqrt(2*gravity*jumpHeight);
            airborneClipStarted=!actions.ContainsKey("jump_start")||!PlayAction("jump_start",false,true);
            if(airborneClipStarted) PlayAction("jump_air",false,true);
        }

        private void Update()
        {
            if(pivot==null) return;
            float delta=Mathf.Min(.05f,Time.deltaTime);
            if(model!=null)
            {
                if(Application.isFocused&&Aim(out var look))
                {
                    orbit+=look.x*.18f;
                    pitch=Mathf.Clamp(pitch-look.y*.12f,4,42);
                }
                bool focused=Application.isFocused;
                if(focused&&Pressed(6)) BeginJump();
                Vector2 keys=focused?new Vector2((Held(3)?1:0)-(Held(2)?1:0),(Held(0)?1:0)-(Held(1)?1:0)):Vector2.zero;
                Vector3 horizontal=Quaternion.Euler(0,orbit,0)*new Vector3(keys.x,0,keys.y);
                bool walking=horizontal.sqrMagnitude>.01f;
                bool running=walking&&(Held(4)||Held(5));
                var position=pivot.position;
                if(walking)
                {
                    horizontal.Normalize();
                    pivot.rotation=Quaternion.Slerp(pivot.rotation,Quaternion.LookRotation(horizontal),delta*12);
                    position+=horizontal*(running?runSpeed:walkSpeed)*delta;
                    position.x=Mathf.Clamp(position.x,-5,5); position.z=Mathf.Clamp(position.z,-5,5);
                    if(!movingJump&&landTime<=0) SetMotion(running?"run":"walk",running?"Chạy":"Đi bộ");
                }
                else if((state=="Chạy"||state=="Đi bộ")&&!movingJump&&landTime<=0) SetMotion("idle","Đứng yên");

                if(movingJump)
                {
                    jumpTime+=delta;
                    elevation+=vertical*delta;
                    vertical-=gravity*delta;
                    if(!airborneClipStarted&&jumpTime>=Mathf.Min(.22f,activeClip.length))
                    {
                        airborneClipStarted=true;
                        PlayAction("jump_air",false);
                    }
                    if(elevation<=0&&vertical<0)
                    {
                        elevation=0; movingJump=false; state="Tiếp đất";
                        landTime=PlayAction("jump_land",false,true)?Mathf.Min(activeClip.length,.6f):.15f;
                    }
                }
                else if(landTime>0)
                {
                    landTime-=delta;
                    if(landTime<=0) SetMotion(walking?(running?"run":"walk"):"idle",
                        walking?(running?"Chạy":"Đi bộ"):"Đứng yên");
                }
                position.y=elevation; pivot.position=position;
                UpdatePlayback();
            }
            UpdateCamera(false);
        }

        private void SetMotion(string key,string label)
        {
            if(state==label) return;
            state=label;
            PlayAction(key);
        }

        private void UpdatePlayback()
        {
            string clipInfo="Chưa phát clip";
            if(activeClip!=null&&graph.IsValid()&&playable.IsValid())
            {
                float seconds=(float)playable.GetTime();
                if(seconds>=activeClip.length&&activeLoop&&activeClip.length>0)
                {
                    seconds=Mathf.Repeat(seconds,activeClip.length);
                    playable.SetTime(seconds);
                    playable.SetDone(false);
                }
                playable.SetSpeed(playbackSpeed);
                clipInfo=$"{activeClip.name}  ·  {Mathf.Min(seconds,activeClip.length):0.00}/{activeClip.length:0.00}s";
            }
            playbackText.text=$"{state}\n{clipInfo}\n{warning}";
        }

        private void BuildRoom()
        {
            var cameraObject=Child(transform,"Camera quan sát");
            labCamera=cameraObject.AddComponent<Camera>();
            labCamera.clearFlags=CameraClearFlags.SolidColor;
            labCamera.backgroundColor=new Color(.067f,.092f,.125f);
            labCamera.fieldOfView=42;
            labCamera.nearClipPlane=.03f;
            labCamera.farClipPlane=65;
            pivot=Child(transform,"Nhân vật đang thử").transform;

            Material floor=MakeMaterial(new Color(.19f,.27f,.32f));
            Material line=MakeMaterial(new Color(.39f,.58f,.59f));
            Block("Sàn thử",new Vector3(0,-.12f,0),new Vector3(15,.24f,15),floor);
            for(int i=-6;i<=6;i+=2)
            {
                Block("Vạch sàn",new Vector3(i,.004f,0),new Vector3(.022f,.008f,12),line);
                Block("Vạch sàn",new Vector3(0,.004f,i),new Vector3(12,.008f,.022f),line);
            }
            AddLight("Đèn chính",new Vector3(45,-45,0),new Color(1,.93f,.80f),1.7f);
            AddLight("Đèn phụ",new Vector3(30,140,0),new Color(.58f,.82f,1),1.15f);
        }

        private Material MakeMaterial(Color color)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard")??Shader.Find("Unlit/Color");
            var material=new Material(shader);
            material.color=color;
            materials.Add(material);
            return material;
        }
        private void Block(string label,Vector3 at,Vector3 size,Material material)
        {
            var block=GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name=label; block.transform.SetParent(transform,false);
            block.transform.localPosition=at; block.transform.localScale=size;
            block.GetComponent<Renderer>().sharedMaterial=material;
            block.GetComponent<Collider>().enabled=false;
        }
        private void AddLight(string label,Vector3 angles,Color color,float intensity)
        {
            var lamp=Child(transform,label).AddComponent<Light>();
            lamp.type=LightType.Directional; lamp.color=color; lamp.intensity=intensity;
            lamp.transform.rotation=Quaternion.Euler(angles);
        }
        private void UpdateCamera(bool snap)
        {
            var rotation=Quaternion.Euler(pitch,orbit,0);
            var center=pivot.position+Vector3.up*(modelHeight*.55f);
            var position=center-rotation*Vector3.forward*Mathf.Max(2.2f,modelHeight*2.8f);
            labCamera.transform.position=snap?position:Vector3.Lerp(labCamera.transform.position,position,Time.deltaTime*8);
            labCamera.transform.rotation=rotation;
        }

        private void BuildUi()
        {
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas=Child(transform,"Bảng thử animation",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);
            scaler.matchWidthOrHeight=.5f;
            if(EventSystem.current==null)
            {
                var events=Child(transform,"Điều khiển giao diện",typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<InputSystemUIInputModule>();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }

            var left=Box(canvas.transform,"Điều khiển",0,24,-24,318,384,Panel);
            Label(left,0,17,-12,286,34,"Thử animation",24,Accent,true);
            selectedText=Label(left,0,17,-51,284,56,"",19,Ink,true);
            MakeButton(left,0,16,-115,138,34,"‹ Mẫu trước",()=>SelectCharacter(characterIndex-1));
            MakeButton(left,0,163,-115,138,34,"Mẫu sau ›",()=>SelectCharacter(characterIndex+1));
            MakeButton(left,0,16,-160,90,38,"Đứng",()=>PreviewAction("idle","Xem đứng"));
            MakeButton(left,0,114,-160,90,38,"Chạy",()=>PreviewAction("run","Xem chạy tại chỗ"));
            MakeButton(left,0,212,-160,90,38,"Nhảy",BeginJump);
            coverageText=Label(left,0,17,-216,284,78,"",15,Accent);
            playbackText=Label(left,0,17,-303,284,69,"",15,Ink);
            var footer=Box(canvas.transform,"Phím thử",0,24,-421,318,86,Panel);
            Label(footer,0,16,-8,287,67,"WASD di chuyển · Giữ E để chạy\nQ nhảy · Giữ chuột phải để xoay nhìn",15,Ink);

            var right=Box(canvas.transform,"Danh sách",1,-24,-24,295,490,Panel);
            clipCountText=Label(right,0,16,-12,260,42,"Clip của nhân vật",19,Accent,true);
            var view=Box(right,"Vùng cuộn",0,12,-59,271,418,new Color(.025f,.045f,.06f,.94f));
            view.gameObject.AddComponent<RectMask2D>();
            clipList=Place(view,"Clip",0,5,0,261,0);
            var layout=clipList.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing=4; layout.padding=new RectOffset(0,0,4,4);
            layout.childControlHeight=true; layout.childControlWidth=true; layout.childForceExpandHeight=false;
            clipList.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var scroll=view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=view; scroll.content=clipList; scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
        }

        private void RebuildClipList()
        {
            foreach(Transform row in clipList) { row.gameObject.SetActive(false); Destroy(row.gameObject); }
            clipCountText.text=$"Clip của nhân vật · {clips.Count}";
            if(clips.Count==0)
            {
                var none=Label(clipList,0,0,0,260,56,"Chưa tìm được clip. Gán clip ở Extra Clips trong Inspector.",15,Ink);
                none.gameObject.AddComponent<LayoutElement>().preferredHeight=56;
                return;
            }
            foreach(var clip in clips)
            {
                var button=MakeButton(clipList,0,0,0,260,36,clip.name,()=>
                {
                    ResetJump();
                    state="Xem clip";
                    PlayClip(clip,clip.isLooping,true);
                });
                button.gameObject.AddComponent<LayoutElement>().preferredHeight=36;
            }
            clipList.anchoredPosition=new Vector2(5,0);
        }

        private static GameObject Child(Transform parent,string name,params Type[] components)
        {
            var node=new GameObject(name,components);
            node.transform.SetParent(parent,false);
            return node;
        }
        private static RectTransform Place(Transform parent,string name,float anchor,float x,float y,float w,float h)
        {
            var rect=Child(parent,name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(anchor,1);
            rect.anchoredPosition=new Vector2(x,y);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        private static RectTransform Box(Transform parent,string name,float anchor,float x,float y,float w,float h,Color color)
        {
            var box=Place(parent,name,anchor,x,y,w,h);
            box.gameObject.AddComponent<Image>().color=color;
            return box;
        }
        private Text Label(Transform parent,float anchor,float x,float y,float w,float h,string message,int size,Color color,bool bold=false)
        {
            var label=Place(parent,"Chữ",anchor,x,y,w,h).gameObject.AddComponent<Text>();
            label.font=font; label.fontSize=size; label.text=message; label.color=color;
            label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            label.alignment=TextAnchor.MiddleLeft; label.raycastTarget=false;
            return label;
        }
        private Button MakeButton(Transform parent,float anchor,float x,float y,float w,float h,string title,Action run)
        {
            var rect=Box(parent,title,anchor,x,y,w,h,new Color(.13f,.24f,.27f));
            var button=rect.gameObject.AddComponent<Button>();
            button.targetGraphic=rect.GetComponent<Image>();
            button.navigation=new UnityEngine.UI.Navigation{mode=UnityEngine.UI.Navigation.Mode.None};
            var label=Label(rect,0,6,0,w-12,h,title,15,Ink,true);
            label.alignment=TextAnchor.MiddleCenter;
            label.resizeTextForBestFit=true; label.resizeTextMinSize=10; label.resizeTextMaxSize=15;
            button.onClick.AddListener(()=>run());
            return button;
        }

#if ENABLE_INPUT_SYSTEM
        private static readonly Key[] Keys={Key.W,Key.S,Key.A,Key.D,Key.E,Key.LeftShift,Key.Q};
        private static bool Held(int id)=>Keyboard.current!=null&&Keyboard.current[Keys[id]].isPressed;
        private static bool Pressed(int id)=>Keyboard.current!=null&&Keyboard.current[Keys[id]].wasPressedThisFrame;
        private static bool Aim(out Vector2 delta)
        {
            delta=Mouse.current==null?Vector2.zero:Mouse.current.delta.ReadValue();
            return Mouse.current!=null&&Mouse.current.rightButton.isPressed;
        }
#else
        private static readonly KeyCode[] Keys={KeyCode.W,KeyCode.S,KeyCode.A,KeyCode.D,KeyCode.E,KeyCode.LeftShift,KeyCode.Q};
        private static bool Held(int id)=>Input.GetKey(Keys[id]);
        private static bool Pressed(int id)=>Input.GetKeyDown(Keys[id]);
        private static bool Aim(out Vector2 delta)
        {
            delta=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*14;
            return Input.GetMouseButton(1);
        }
#endif

        private void OnDestroy()
        {
            if(graph.IsValid()) graph.Destroy();
            foreach(var material in materials) Destroy(material);
        }
    }
}
