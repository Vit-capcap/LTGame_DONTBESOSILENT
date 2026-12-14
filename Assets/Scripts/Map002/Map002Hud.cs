using System;
using System.Collections.Generic;
using System.Linq;
using PressurePump.Rooms;
using UnityEngine;
using PressurePump.Items;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace PressurePump.MapTwo
{
    [DisallowMultipleComponent]
    public sealed class Map002Hud : MonoBehaviour
    {
        public enum Page { Closed, Bag, Controls, Mission, Rules, Phone = 6 }
        [Header("Chữ và màu")]
        public Font typeface;
        public Color panel = new Color(.035f,.075f,.09f,.96f);
        public Color text = new Color(.91f,.96f,.95f);
        public Color teal = new Color(.51f,.89f,.79f);
        public Color amber = new Color(.99f,.71f,.41f);
        [Header("Xem trước trong Unity")]
        public Page previewPage = Page.Closed;

        private Transform root, rows;
        private GameObject detail, phoneTools, recovery, result, phoneShortcut;
        private Text title, progress, timer, prompt, status, detailTitle, outcome;
        private Text crosshair, radar, phoneNotice, heldCaption, deathNotice, objectiveNotice;
        private RectTransform rosterCard;
        private const int PlayerSlots=4;
        private readonly Text[] playerNames=new Text[PlayerSlots];
        private readonly Text[] playerStatuses=new Text[PlayerSlots];
        private readonly Dictionary<string,bool> deathsByPlayer=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
        private readonly List<(string name,float expires)> deathMessages=new List<(string,float)>();
        private string rosterRoom, rosterRound;
        private float lastDeathNotice=float.NegativeInfinity;
        internal bool DeathNoticeJustAppeared=>Time.unscaledTime-lastDeathNotice<1.5f;
        private ScrollRect scroll;
        private InputField phoneInput;
        private Texture2D equipmentIcons, objectiveIcons;
        private Font font;
        private Map002Round round;
        private Page shown;
        private string signature;
        private bool isPreview;
        public bool PhoneInputFocused=>phoneInput!=null&&phoneInput.isFocused;

        public void Build(Map002Round owner,bool preview=false)
        {
            if(root!=null) return;
            round=owner; isPreview=preview;
            equipmentIcons=Resources.Load<Texture2D>("Map002Inventory/Equipment");
            objectiveIcons=Resources.Load<Texture2D>("Map002Inventory/Objectives");
            font=typeface!=null?typeface:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(!preview && EventSystem.current==null)
            {
                var events=new GameObject("Sự kiện HUD",typeof(EventSystem));
                events.transform.SetParent(transform,false);
#if ENABLE_INPUT_SYSTEM
                events.AddComponent<InputSystemUIInputModule>();
#else
                events.AddComponent<StandaloneInputModule>();
#endif
            }
            var canvas=new GameObject(Map002Hierarchy.HudName,typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root=canvas.transform; root.SetParent(transform,false);
            if(preview) canvas.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
            var c=canvas.GetComponent<Canvas>();
            c.renderMode=RenderMode.ScreenSpaceOverlay; c.sortingOrder=100;
            var scale=canvas.GetComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1280,720); scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var frame=Rect(root,"Khung màn hình",.5f,.5f,0,0,1280,720);

            var banner=Card(frame,"Tên màn",0,1,24,-21,516,93);
            var rail=Rect(banner,"Vạch màu",0,1,0,0,4,93); rail.gameObject.AddComponent<Image>().color=teal;
            title=Label(banner,"Tên màn",0,1,17,-11,486,33,"MAP002   Trạm lọc chìm",26,text,true);
            progress=Label(banner,"Tiến độ",0,1,17,-53,486,28,"",16,teal);
            var objectiveCard=Card(frame,"Thông báo trạm",0,1,554,-21,406,50);
            objectiveCard.GetComponent<Image>().raycastTarget=false;
            objectiveNotice=Label(objectiveCard,"Tiến độ mới",0,1,9,-3,388,44,"",22,teal,true,TextAnchor.MiddleCenter);
            objectiveNotice.resizeTextForBestFit=true;
            objectiveNotice.resizeTextMinSize=13;
            objectiveNotice.resizeTextMaxSize=22;
            objectiveCard.gameObject.SetActive(false);
            var clock=Card(frame,"Thời gian",1,1,-24,-21,267,60);
            timer=Label(clock,"Đồng hồ",0,1,17,-11,233,34,"",24,text,true);
            rosterCard=Card(frame,"Bảng người chơi",1,1,-24,-91,267,157);
            rosterCard.GetComponent<Image>().raycastTarget=false;
            Label(rosterCard,"Tiêu đề",0,1,13,-6,241,25,"NGƯỜI CHƠI",15,teal,true);
            for(int i=0;i<PlayerSlots;i++)
            {
                int y=-34-i*29;
                var row=Rect(rosterCard,"Vị trí "+(i+1),0,1,8,y,251,27);
                var background=row.gameObject.AddComponent<Image>();
                background.color=new Color(1,1,1,.055f);
                background.raycastTarget=false;
                playerNames[i]=Label(row,"Tên",0,1,7,0,155,27,"",15,text,true);
                playerNames[i].resizeTextForBestFit=true;
                playerNames[i].resizeTextMinSize=11;
                playerNames[i].resizeTextMaxSize=15;
                playerStatuses[i]=Label(row,"Trạng thái",1,1,-7,0,78,27,"",13,teal,true,TextAnchor.MiddleRight);
            }
            var deathCard=Card(frame,"Thông báo người chết",1,1,-24,-256,267,92);
            deathCard.GetComponent<Image>().raycastTarget=false;
            deathNotice=Label(deathCard,"Người vừa chết",0,1,12,-4,243,84,"",15,new Color(1,.63f,.60f),true);
            deathNotice.resizeTextForBestFit=true;
            deathNotice.resizeTextMinSize=11;
            deathNotice.resizeTextMaxSize=15;
            deathCard.gameObject.SetActive(false);
            radar=Label(frame,"Đồng đội",1,1,-24,-355,266,64,"",16,teal);
            var noticeCard=Card(frame,"Tin điện thoại",0,1,24,-123,516,66);
            phoneNotice=Label(noticeCard,"Tin mới",0,1,13,-8,490,50,"",16,text);

            var menu=Card(frame,"Thanh thao tác",.5f,0,0,19,600,62);
            string[] names={"Túi đồ","Thao tác","Nhiệm vụ","Luật chơi"};
            Page[] pages={Page.Bag,Page.Controls,Page.Mission,Page.Rules};
            for(int i=0;i<names.Length;i++)
            {
                var target=pages[i];
                Button(menu,names[i],0,1,9+149*i,-9,138,44,()=>round?.Open(target));
            }
            phoneShortcut=Button(frame,"Điện thoại",1,0,-24,19,138,44,()=>round?.Phone()).gameObject;
            phoneShortcut.SetActive(false);
            heldCaption=Label(frame,"Đang cầm",.5f,0,0,90,550,27,"",17,text,true,TextAnchor.MiddleCenter);
            prompt=Label(frame,"Tương tác",.5f,0,0,126,760,25,"",17,teal,true,TextAnchor.MiddleCenter);
            status=Label(frame,"Thông báo",.5f,0,0,167,815,38,"",16,amber,false,TextAnchor.MiddleCenter);
            crosshair=Label(frame,"Tâm nhìn",.5f,.5f,0,0,28,30,"+",22,teal,true,TextAnchor.MiddleCenter);

            var window=Card(frame,"Chi tiết",.5f,.5f,0,0,678,421); detail=window.gameObject;
            detailTitle=Label(window,"Tiêu đề",0,1,17,-12,465,39,"",25,teal,true);
            Button(window,"Tiếp tục",1,1,-15,-12,133,38,()=>round?.Open(Page.Closed));
            var viewport=Rect(window,"Khung cuộn",0,1,17,-62,644,291);
            viewport.gameObject.AddComponent<Image>().color=new Color(.06f,.13f,.15f,.66f);
            viewport.gameObject.AddComponent<RectMask2D>();
            rows=Rect(viewport,"Nội dung",0,1,8,-7,625,0);
            var layout=rows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing=4; layout.childControlWidth=true; layout.childControlHeight=true; layout.childForceExpandHeight=false;
            rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll=viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=viewport; scroll.content=(RectTransform)rows; scroll.horizontal=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            var phone=Rect(window,"Gửi tin",0,1,17,-368,645,38); phoneTools=phone.gameObject;
            var input=Rect(phone,"Tin nhắn",0,1,0,0,510,38);
            input.gameObject.AddComponent<Image>().color=new Color(.14f,.22f,.24f);
            phoneInput=input.gameObject.AddComponent<InputField>();
            phoneInput.textComponent=Label(input,"Nội dung",0,1,9,-4,486,30,"",17,text);
            phoneInput.placeholder=Label(input,"Gợi ý",0,1,9,-4,486,30,"Nhập tin cho cả đội",17,teal);
            phoneInput.characterLimit=160;
            Button(phone,"Gửi",1,1,0,0,123,38,()=>
            {
                if(round?.SendPhone(phoneInput.text)==true) phoneInput.text="";
            });

            var problem=Card(frame,"Kết nối",.5f,0,0,218,332,54); recovery=problem.gameObject;
            Button(problem,"Thử lại",0,1,7,-7,149,40,()=>round?.Retry());
            Button(problem,"Về MainHub",0,1,166,-7,159,40,()=>round?.Leave());

            var summary=Card(frame,"Kết quả",.5f,.5f,0,0,553,265); result=summary.gameObject;
            outcome=Label(summary,"Kết quả trận",.5f,1,0,-26,508,152,"",23,text,true,TextAnchor.MiddleCenter);
            Button(summary,"Chơi lại",.5f,0,-87,26,153,45,()=>round?.RestartSolo());
            Button(summary,"Về MainHub",.5f,0,87,26,153,45,()=>round?.Leave());
            recovery.SetActive(false); result.SetActive(false); detail.SetActive(false);
        }

        public void Preview(Map002Stage stage)
        {
            ClearPreview();
            Build(null,true);
            string previewMission=PressurePump.Items.SharedMapItems.TaskEnabled(stage.SpawnMissionItems)
                ? Map002Rules.MissionKinds.FirstOrDefault(id=>(stage.Get(id)?.count??0)>0)
                : null;
            var me=new RoomMember {id="preview",name="Người chơi",
                mission=previewMission==null?Array.Empty<string>():new[]{previewMission}};
            var example=new RoomState
            {
                code="PREVIEW",mapTitle=Map002Stage.Title,planReady=true,seconds=1096,phase="playing",
                players=new[]{me,new RoomMember{id="preview-teammate",name="Đồng đội",slot=1,dead=true}}
            };
            Draw(stage,example,me,previewPage,"","",false,false,-1);
        }
        public void ClearPreview()
        {
            if(Application.isPlaying) return;
            if(root!=null && isPreview)
            {
                var go=root.gameObject;
                root=null;
                signature=null;
                ResetRoster(null,null);
                DestroyImmediate(go);
            }
            ClearUnsavedHud(transform.Find("Xem trước · HUD Map002"));
            ClearUnsavedHud(transform.Find(Map002Hierarchy.HudName));
        }

        private static void ClearUnsavedHud(Transform node)
        {
            if(node!=null && (node.gameObject.hideFlags & HideFlags.DontSaveInEditor)!=0)
                DestroyImmediate(node.gameObject);
        }

        public void Draw(Map002Stage stage,RoomState state,RoomMember me,Page page,string hint,string note,bool waiting,
            bool soloEnded,int soloCoins,string teammates="",string notice=null,string objective=null,string sector=null)
        {
            if(root==null) return;
            if(!Enum.IsDefined(typeof(Page),page)) page=Page.Closed;
            var all=state?.items??Array.Empty<RoomItem>();
            var owned=all.Where(item=>item!=null&&!item.used&&Map002Rules.Same(item.carrier,me?.id)).ToArray();
            string missionId=MissionItemId(me);
            bool hasMissionItem=missionId!=null&&owned.Any(item=>Map002Rules.Same(item.kind,missionId));
            string mapTitle=state?.mapTitle;
            title.text=stage.MapId.ToUpperInvariant()+"   "+
                (string.IsNullOrWhiteSpace(mapTitle)||mapTitle==stage.MapId?stage.DisplayTitle:mapTitle);
            int mask=state?.machineMask??0;
            int count=(mask&1)+((mask>>1)&1)+((mask>>2)&1);
            progress.text=$"CHÌA {state?.keys??0}/3  ·  TRẠM {count}/3  ·  "+(state?.door==true?"CỔNG MỞ":"CỔNG ĐÓNG")+
                (string.IsNullOrEmpty(sector)?"":$"  ·  KHU {sector}");
            objectiveNotice.text=objective??"";
            objectiveNotice.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(objective));
            int seconds=state?.seconds??0;
            bool timeWarning = state?.phase == "playing" && GameRoundClock.IsWarning(seconds);
            timer.color = seconds >= GameRoundClock.WarningAt ? GameRoundClock.WarningColor : text;
            if (timeWarning && string.IsNullOrEmpty(objective))
            {
                objectiveNotice.text = GameRoundClock.Warning;
                objectiveNotice.transform.parent.gameObject.SetActive(true);
            }
            timer.text=state==null?"—":$"{seconds/60:00}:{seconds%60:00}   ·   {state.code}";
            bool looking=Cursor.lockState==CursorLockMode.Locked;
            crosshair.gameObject.SetActive(looking);
            var stacks=owned.GroupBy(item=>(item.kind,item.keyIndex)).ToArray();
            phoneShortcut.SetActive(page==Page.Closed&&!soloEnded&&
                (me?.held=="phone"||(state?.chat?.Length??0)>0));
            var heldItem=owned.FirstOrDefault(item=>item.id==me?.heldItem);
            bool toggled=heldItem!=null&&(heldItem.kind is "flashlight" or "phone" or "map" or "slippers");
            heldCaption.text=heldItem==null?"Tay trống":
                $"Đang cầm · {Name(stage,heldItem)}"+(toggled?(me.heldActive?" · Bật":" · Tắt"):"");
            radar.text=teammates;
            DrawRoster(state,me);
            phoneNotice.text=notice??"";
            phoneNotice.transform.parent.gameObject.SetActive(!soloEnded&&page!=Page.Phone&&!string.IsNullOrEmpty(notice));
            prompt.text=hint;
            status.text=note;
            recovery.SetActive(waiting);
            result.SetActive(soloEnded);
            if(soloEnded)
            {
                string missionSummary=missionId==null?"":(me?.missionPassed==true?"Nhiệm vụ phụ hoàn thành · ":"Nhiệm vụ phụ chưa hoàn thành · ");
                outcome.text=(state.won?"ĐÃ THOÁT":"TRẬN KẾT THÚC")+"\n\n"+missionSummary+$"{soloCoins} xu";
            }
            detail.SetActive(page!=Page.Closed&&!soloEnded);
            if(!detail.activeSelf) { shown=Page.Closed; return; }
            phoneTools.SetActive(page==Page.Phone&&heldItem?.kind=="phone"&&me.heldActive);
            string current=$"{page}|{me?.heldItem}|{me?.heldActive}|{state?.machineMask}|{state?.door}|"+
                string.Join(",",owned.Select(i=>i.id))+"|"+missionId+"|"+hasMissionItem+"|"+(me?.roundCoins??0)+"|"+
                (page==Page.Phone?string.Join("|",(state?.chat??Array.Empty<RoomMessage>()).Select(x=>x.from+" "+x.text)):"");
            if(shown==page && signature==current) return;
            float lastScroll=shown==page?scroll.verticalNormalizedPosition:1;
            shown=page; signature=current;
            foreach(var child in rows.Cast<Transform>().ToArray())
            {
                child.gameObject.SetActive(false);
                if(Application.isPlaying) Destroy(child.gameObject); else DestroyImmediate(child.gameObject);
            }
            detailTitle.text=page switch {Page.Bag=>"Túi đồ",Page.Controls=>"Thao tác",Page.Mission=>"Nhiệm vụ cá nhân",
                Page.Rules=>"Luật chơi",_=>"Điện thoại"};
            switch(page)
            {
                case Page.Bag:
                    Row($"Giá trị vàng trong túi: {owned.Where(i=>i.kind=="coin").Sum(i=>i.amount)} Coins",amber);
                    if(stacks.Length==0) { Row("Túi đồ đang trống.",text); break; }
                    Row("Bấm vào món để cầm. F dùng món đang cầm. Z cất vào túi.",teal);
                    const int columns=5;
                    var grid=Rect(rows,"Lưới vật phẩm",0,1,0,0,625,0);
                    grid.gameObject.AddComponent<LayoutElement>().preferredHeight=
                        Mathf.CeilToInt(stacks.Length/(float)columns)*122f;
                    var cells=grid.gameObject.AddComponent<GridLayoutGroup>();
                    cells.cellSize=new Vector2(112,112); cells.spacing=new Vector2(10,10);
                    cells.padding=new RectOffset(4,0,0,0);
                    cells.constraint=GridLayoutGroup.Constraint.FixedColumnCount; cells.constraintCount=columns;
                    foreach(var stack in stacks)
                    {
                        var item=stack.FirstOrDefault(i=>i.id==me?.heldItem)??stack.First();
                        DrawItemCell(grid,stage,item,stack.Count(),item.id==me?.heldItem);
                    }
                    break;
                case Page.Controls:
                    DrawControls();
                    break;
                case Page.Mission:
                    if(missionId==null)
                    {
                        Row("Bạn chưa được giao vật phẩm nhiệm vụ cá nhân.",text);
                        break;
                    }
                    DrawMissionCard(stage,missionId,hasMissionItem);
                    Row("Giữ vật phẩm nhiệm vụ trong túi cho đến lúc thoát.",text);
                    Row("Nếu bị loại, nhiệm vụ cá nhân thất bại dù đồng đội thắng.",text);
                    break;
                case Page.Rules:
                    Row("Nhặt chìa 01–03. Bấm R tại trạm cùng số. Cổng chính mở sau khi cả ba trạm được kích hoạt.",teal,48);
                    Row("Bạn có thể thả vàng bằng N để đồng đội nhặt. Vàng còn trong túi cuối trận mới được cộng.",text,49);
                    Row("Quái đuổi người gần nhất mà nó nhìn thấy hoặc chạy tới nơi có tiếng động lớn trong bán kính nghe. Qua cửa chính để vào khu an toàn.",text,57);
                    Row("Khi bị loại, đồ đang giữ rơi xuống. Bạn sẽ theo dõi chủ phòng hoặc người sống còn lại.",text,48);
                    Row("Thắng khi đã mở cổng và mọi người còn sống đã thoát. Thua nếu cả đội bị loại hoặc hết giờ.",text,48);
                    break;
                case Page.Phone:
                    if(heldItem?.kind=="phone"&&!me.heldActive) Row("Bấm F để bật điện thoại và gửi tin.",teal);
                    if((state?.chat?.Length??0)==0) Row("Chưa có tin nhắn.",text);
                    foreach(var message in state?.chat??Array.Empty<RoomMessage>()) Row($"{message.from}: {message.text}",text,47);
                    break;
            }
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition=page==Page.Phone?0:lastScroll;
        }

        private void DrawRoster(RoomState state,RoomMember me)
        {
            if(rosterRoom!=state?.code||rosterRound!=state?.round)
                ResetRoster(state?.code,state?.round);

            var players=state?.players??Array.Empty<RoomMember>();
            rosterCard.gameObject.SetActive(players.Length>0);
            int occupied=0;
            float now=Time.unscaledTime;
            var deadColor=new Color(1,.63f,.60f);
            foreach(var member in players)
            {
                if(member==null||string.IsNullOrEmpty(member.id)||member.slot<0||member.slot>=PlayerSlots) continue;
                string name=string.IsNullOrWhiteSpace(member.name)?$"Người chơi {member.slot+1}":member.name;
                int slot=member.slot;
                occupied|=1<<slot;
                playerNames[slot].text=name+(Map002Rules.Same(member.id,me?.id)?" (Bạn)":"");
                playerNames[slot].color=member.dead?deadColor:text;
                playerStatuses[slot].text=member.dead?"Đã chết":member.exited?"Đã thoát":member.down?"Gục":"Còn sống";
                playerStatuses[slot].color=member.dead?deadColor:member.down?amber:teal;

                if(!isPreview&&member.dead&&deathsByPlayer.TryGetValue(member.id,out bool wasDead)&&!wasDead)
                {
                    deathMessages.Add((name,now+5));
                    lastDeathNotice=now;
                }
                deathsByPlayer[member.id]=member.dead;
            }

            for(int i=0;i<PlayerSlots;i++)
            {
                if((occupied&(1<<i))!=0) continue;
                playerNames[i].text="—";
                playerNames[i].color=text;
                playerStatuses[i].text="";
            }

            deathMessages.RemoveAll(message=>message.expires<=now);
            deathNotice.text=string.Join("\n",deathMessages.Select(message=>message.name+" đã chết"));
            deathNotice.transform.parent.gameObject.SetActive(deathMessages.Count>0);
        }

        private void ResetRoster(string room,string roundId)
        {
            rosterRoom=room;
            rosterRound=roundId;
            deathsByPlayer.Clear();
            deathMessages.Clear();
            lastDeathNotice=float.NegativeInfinity;
        }

        private void DrawControls()
        {
            ControlRow("W/S - Đi tới / đi lùi chậm","A/D - Sang trái / phải");
            ControlRow("C - Bò / đứng","X - Ngồi / đứng");
            ControlRow("E - Chạy nhanh","Q - Nhảy");
            ControlRow("M - Nhặt vật phẩm","N - Bỏ vật phẩm");
            ControlRow("F - Dùng món đang cầm","R - Lắp chìa vào trạm");
            ControlRow("Z - Cất món vào túi","");
            Row("Cầm gậy để đập hoặc cầm đá để ném bằng phím F.",teal);
            ControlRow("Chuột phải - Giữ để xoay nhìn","Chuột trái - Bấm các nút HUD");
            Row("Các thao tác còn lại đều được thực hiện qua con trỏ chuột",teal);
        }

        private void ControlRow(string left,string right)
        {
            var line=Rect(rows,"Cặp phím",0,1,0,0,625,29);
            line.gameObject.AddComponent<LayoutElement>().preferredHeight=29;
            Label(line,"Trái",0,1,5,0,307,29,left,17,text);
            Label(line,"Phải",0,1,321,0,295,29,right,17,text);
        }

        private void DrawItemCell(Transform grid,Map002Stage stage,RoomItem item,int quantity,bool held)
        {
            string name=Name(stage,item);
            var cell=Rect(grid,name,0,1,0,0,112,112);
            var background=cell.gameObject.AddComponent<Image>();
            background.color=held?new Color(.19f,.40f,.40f):new Color(.08f,.17f,.19f);
            var button=cell.gameObject.AddComponent<Button>();
            button.targetGraphic=background; button.navigation=new global::UnityEngine.UI.Navigation { mode = global::UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(()=>{ if(Cursor.lockState!=CursorLockMode.Locked) round?.Select(item.id); });
            var image=Rect(cell,"Ảnh vật phẩm",.5f,1,0,-5,61,61);
            DrawItemIcon(image,stage,item.kind,item.keyIndex);
            var caption=Label(cell,"Tên vật phẩm",.5f,0,0,20,104,28,name,13,text,true,TextAnchor.MiddleCenter);
            caption.resizeTextForBestFit=true; caption.resizeTextMinSize=9; caption.resizeTextMaxSize=13;
            Label(cell,"Số lượng",.5f,0,0,3,104,18,$"×{quantity}",15,teal,true,TextAnchor.MiddleCenter);
            if(held) Label(cell,"Đang cầm",0,1,5,-3,21,17,"✓",14,teal,true);
        }

        private void DrawMissionCard(Map002Stage stage,string id,bool collected)
        {
            var card=Rect(rows,"Vật phẩm cần tìm",0,1,0,0,625,116);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight=116;
            var background=card.gameObject.AddComponent<Image>();
            background.color=new Color(.08f,.17f,.19f);
            background.raycastTarget=false;

            var icon=Rect(card,"Ảnh vật phẩm",0,.5f,15,0,84,84);
            DrawItemIcon(icon,stage,id);
            var name=Label(card,"Tên vật phẩm",0,1,114,-17,407,36,stage.ItemLabel(id),24,text,true);
            name.resizeTextForBestFit=true;
            name.resizeTextMinSize=14;
            name.resizeTextMaxSize=24;
            Label(card,"Số lượng yêu cầu",0,1,114,-59,407,32,"Cần tìm 1 món",17,text);
            Label(card,"Tiến độ nhặt",1,.5f,-15,0,78,48,collected?"1/1":"0/1",25,
                collected?teal:amber,true,TextAnchor.MiddleCenter);
        }

        private void DrawItemIcon(RectTransform image,Map002Stage stage,string kind,int keyIndex=0)
        {
            var sprite=stage.Get(kind)?.icon;
            if (kind=="key") sprite=SharedMapItems.KeyIcon(keyIndex,sprite);
            if(sprite==null)
            {
                DrawFallbackIcon(image,kind);
                return;
            }
            var graphic=image.gameObject.AddComponent<Image>();
            graphic.sprite=sprite;
            graphic.preserveAspect=true;
            graphic.raycastTarget=false;
        }

        private void DrawFallbackIcon(RectTransform image,string kind)
        {
            int equipment=Array.IndexOf(Map002Rules.EquipKinds,kind);
            int objective=Array.IndexOf(Map002Rules.MissionKinds,kind);
            var atlas=equipment>=0?equipmentIcons:objectiveIcons;
            if(atlas==null) return;
            int index=equipment>=0?equipment:objective>=0?objective+2:kind=="key"?0:1;
            int columns=equipment>=0?3:4;
            float width=1f/columns;
            var icon=image.gameObject.AddComponent<RawImage>();
            icon.texture=atlas; icon.uvRect=new Rect((index%columns)*width,1-(index/columns+1)*.5f,width,.5f);
            icon.raycastTarget=false;
        }

        internal static string MissionItemId(RoomMember member)=>
            member?.mission?.FirstOrDefault(id=>!string.IsNullOrWhiteSpace(id));

        internal static string Name(Map002Stage stage,RoomItem item)=>
            SharedMapItems.DisplayName(item, stage.ItemLabel(item.kind));
        private void Row(string value,Color tint,float height=32) =>
            Label(rows,"Dòng",0,1,0,0,621,height,value,17,tint).gameObject.AddComponent<LayoutElement>().preferredHeight=height;
        private Button Button(Transform parent,string word,float ax,float ay,float x,float y,float w,float h,Action action)
        {
            var node=Rect(parent,word,ax,ay,x,y,w,h);
            var image=node.gameObject.AddComponent<Image>(); image.color=new Color(.13f,.26f,.27f);
            var button=node.gameObject.AddComponent<Button>(); button.targetGraphic=image;
            button.navigation=new global::UnityEngine.UI.Navigation { mode = global::UnityEngine.UI.Navigation.Mode.None };
            button.onClick.AddListener(()=>{ if(Cursor.lockState!=CursorLockMode.Locked) action(); });
            Label(node,"Chữ",.5f,.5f,0,0,w-9,h,word,16,text,true,TextAnchor.MiddleCenter);
            return button;
        }
        private Text Label(Transform parent,string name,float ax,float ay,float x,float y,float w,float h,string value,int size,
            Color tint,bool bold=false,TextAnchor alignment=TextAnchor.MiddleLeft)
        {
            var label=Rect(parent,name,ax,ay,x,y,w,h).gameObject.AddComponent<Text>();
            label.text=value; label.font=font;label.fontSize=size;label.supportRichText=false;
            label.color=tint;label.alignment=alignment;label.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            label.raycastTarget=false;
            return label;
        }
        private RectTransform Card(Transform parent,string name,float ax,float ay,float x,float y,float w,float h)
        {
            var node=Rect(parent,name,ax,ay,x,y,w,h);node.gameObject.AddComponent<Image>().color=panel;return node;
        }
        private static RectTransform Rect(Transform parent,string name,float ax,float ay,float x,float y,float w,float h)
        {
            var node=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent,false);node.anchorMin=node.anchorMax=node.pivot=new Vector2(ax,ay);
            node.sizeDelta=new Vector2(w,h);node.anchoredPosition=new Vector2(x,y);return node;
        }
    }
}
