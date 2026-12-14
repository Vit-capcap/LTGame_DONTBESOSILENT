using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

[DisallowMultipleComponent]
public sealed class Map003Hud : MonoBehaviour
{
    public enum Page { Closed, Bag, Controls, Mission, Rules, Phone=6 }
    [Header("Giao diện Map003")]
    public Font typeface;
    public Color panelColor=new Color(.035f,.075f,.09f,.96f);
    public Color textColor=new Color(.92f,.96f,.95f);
    public Color accentColor=new Color(.50f,.89f,.80f);
    public Color noticeColor=new Color(1f,.72f,.45f);
    [Header("Xem trước trong Inspector")]
    public Page previewPage=Page.Closed;

    private Color panel=>panelColor;
    private Color text=>textColor;
    private Color teal=>accentColor;
    private Color amber=>noticeColor;

    internal struct Item
    {
        public string id, kind, name;
        public Sprite icon;
        public int count, gold;
        public bool selected;
    }

    internal struct Player
    {
        public string id, name, status;
        public int slot;
        public bool dead;
    }

    internal sealed class Data
    {
        public string progress, location, clock, notice, note, controls, mission, missionKind, monsterName;
        public string room, round, objective, hint, heldCaption, teammates, resultText;
        public Sprite missionIcon, monsterPortrait;
        public bool missionFound, phone, waiting, ended;
        public int elapsedSeconds;
        public IEnumerable<Item> bag;
        public IEnumerable<Player> players;
        public IEnumerable<string> messages;
    }

    internal Page CurrentPage { get; private set; }
    internal bool IsOpen => CurrentPage!=Page.Closed;
    internal bool IsBuilt => widgetsReady && root != null;
    internal bool IsPreview => isPreview;

    internal bool HasCompletePreview(Transform hub)
    {
        if (!isPreview || !IsBuilt || root != hub) return false;
        if (progress == null || location == null || timer == null || objectiveNotice == null || phoneNotice == null ||
            crosshair == null || heldCaption == null || prompt == null || status == null ||
            radar == null || deathNotice == null || phoneShortcut == null || recovery == null ||
            result == null || outcome == null || phoneTools == null || phoneInput == null ||
            windows.Count != MainPages.Length + 1) return false;

        for (int i = 0; i < PlayerSlots; i++)
            if (playerNames[i] == null || playerStatuses[i] == null) return false;
        foreach (var window in windows.Values)
            if (window.panel == null || window.rows == null || window.scroll == null) return false;
        return true;
    }
    internal bool Typing => phoneInput!=null&&phoneInput.isFocused;
    internal Action<string> SelectItem, SubmitPhone;
    internal Action Retry, Leave, Restart;

    private Transform root, rows;
    private GameObject phoneTools, recovery, result, phoneShortcut;
    private readonly Dictionary<Page, DetailWindow> windows = new Dictionary<Page, DetailWindow>();

    private sealed class DetailWindow
    {
        internal RectTransform panel, rows;
        internal ScrollRect scroll;
    }
    private Text progress,location,timer,prompt,status,outcome,crosshair,radar,phoneNotice,heldCaption,deathNotice,objectiveNotice;
    private readonly Text[] playerNames=new Text[PlayerSlots], playerStatuses=new Text[PlayerSlots];
    private readonly Dictionary<string,bool> deadStates=new Dictionary<string,bool>(StringComparer.Ordinal);
    private readonly List<(string name,float expires)> deathMessages=new List<(string,float)>();
    private const int PlayerSlots=4;
    private static readonly string[] EquipmentIconIds={"flashlight","phone","stick","slippers","map"};
    private static readonly string[] MissionIconIds={"mission1","mission2","mission3","mission4","mission5","mission6"};
    private string rosterRoom,rosterRound;
    private ScrollRect scroll;
    private InputField phoneInput;
    private Texture2D equipmentIcons,objectiveIcons;
    private Font font;
    private Page shown;
    private string signature;
    private Sprite renderedIcon;
    private bool isPreview, widgetsReady;
    internal const string HubRootName = "Generated HUD";
    internal static readonly Page[] MainPages = { Page.Mission, Page.Controls, Page.Rules, Page.Bag };


    internal void Build(Transform parent,bool editorPreview=false)
    {
        if(root!=null) return;
        widgetsReady = false;
        isPreview=editorPreview;
        CurrentPage=isPreview?previewPage:Page.Closed;
        shown=(Page)(-1);
        equipmentIcons=Resources.Load<Texture2D>("Map003Inventory/Equipment");
        objectiveIcons=Resources.Load<Texture2D>("Map003Inventory/Objectives");
        font=typeface!=null?typeface:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if(!isPreview && EventSystem.current==null)
        {
            var events=new GameObject("Sự kiện HUD",typeof(EventSystem));
            events.transform.SetParent(parent,false);
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }
        GameObject canvas;
        if (isPreview)
        {
            canvas = parent.gameObject;
            canvas.AddComponent<Canvas>();
            canvas.AddComponent<CanvasScaler>();
            canvas.AddComponent<GraphicRaycaster>();
        }
        else
        {
            canvas = new GameObject(HubRootName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(parent, false);
        }
        root = canvas.transform;
        if(isPreview) canvas.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
        var c=canvas.GetComponent<Canvas>();
        c.renderMode=RenderMode.ScreenSpaceOverlay; c.sortingOrder=100;
        var scale=canvas.GetComponent<CanvasScaler>();
        scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution=new Vector2(1280,720); scale.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var frame=Rect(root,"Khung màn hình",.5f,.5f,0,0,1280,720);

        var banner=Card(frame,"Tên màn",0,1,24,-21,516,119);
        var rail=Rect(banner,"Vạch màu",0,1,0,0,4,119); rail.gameObject.AddComponent<Image>().color=teal;
        Label(banner,"Tên màn",0,1,17,-11,486,33,"Map003",26,text,true);
        location = Label(banner, "Tầng và phòng hiện tại", 0, 1, 17, -50, 486, 27, "", 17, text, true);
        location.resizeTextForBestFit = true;
        location.resizeTextMinSize = 12;
        location.resizeTextMaxSize = 17;
        progress=Label(banner,"Tiến độ",0,1,17,-80,486,28,"",16,teal);
        var objectiveCard=Card(frame,"Thông báo trạm",0,1,554,-21,406,50);
        objectiveCard.GetComponent<Image>().raycastTarget=false;
        objectiveNotice=Label(objectiveCard,"Tiến độ mới",0,1,9,-3,388,44,"",22,teal,true,TextAnchor.MiddleCenter);
        objectiveCard.gameObject.SetActive(false);
        var clock=Card(frame,"Thời gian",1,1,-24,-21,267,60);
        timer=Label(clock,"Đồng hồ",0,1,17,-11,233,34,"",24,text,true);
        var rosterCard=Card(frame,"Bảng người chơi",1,1,-24,-91,267,157);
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
        var noticeCard=Card(frame,"Tin điện thoại",0,1,24,-150,516,66);
        phoneNotice=Label(noticeCard,"Tin mới",0,1,13,-8,490,50,"",16,text);

        var menu=Card(frame,"Thanh thao tác",.5f,0,0,19,600,62);
        string[] names={"Túi đồ","Thao tác","Nhiệm vụ","Giới thiệu"};
        Page[] pages={Page.Bag,Page.Controls,Page.Mission,Page.Rules};
        for(int i=0;i<names.Length;i++)
        {
            var target=pages[i];
            Button(menu,names[i],0,1,9+149*i,-9,138,44,()=>Toggle(target));
        }
        phoneShortcut=Button(frame,"Điện thoại",1,0,-24,19,138,44,()=>Toggle(Page.Phone)).gameObject;
        phoneShortcut.SetActive(false);
        heldCaption=Label(frame,"Đang cầm",.5f,0,0,90,550,27,"",17,text,true,TextAnchor.MiddleCenter);
        prompt=Label(frame,"Tương tác",.5f,0,0,126,760,25,"",17,teal,true,TextAnchor.MiddleCenter);
        status=Label(frame,"Thông báo",.5f,0,0,167,815,38,"",16,amber,false,TextAnchor.MiddleCenter);
        crosshair=Label(frame,"Tâm nhìn",.5f,.5f,0,0,28,30,"+",22,teal,true,TextAnchor.MiddleCenter);

        windows.Clear();
        foreach (Page page in MainPages)
            windows.Add(page, BuildWindow(root, page));
        windows.Add(Page.Phone, BuildWindow(frame, Page.Phone));
        var window = windows[Page.Phone].panel;
        var phone=Rect(window,"Gửi tin",0,1,17,-368,645,38); phoneTools=phone.gameObject;
        var input=Rect(phone,"Tin nhắn",0,1,0,0,510,38);
        input.gameObject.AddComponent<Image>().color=new Color(.14f,.22f,.24f);
        phoneInput=input.gameObject.AddComponent<InputField>();
        phoneInput.textComponent=Label(input,"Nội dung",0,1,9,-4,486,30,"",17,text);
        phoneInput.placeholder=Label(input,"Gợi ý",0,1,9,-4,486,30,"Nhập tin cho cả đội",17,teal);
        phoneInput.targetGraphic=input.GetComponent<Image>();
        phoneInput.characterLimit=160;
        Button(phone,"Gửi",1,1,0,0,123,38,()=>
        {
            if(SubmitPhone==null||string.IsNullOrWhiteSpace(phoneInput.text)) return;
            SubmitPhone(phoneInput.text.Trim());
            phoneInput.text="";
        });

        var problem=Card(frame,"Kết nối",.5f,0,0,218,332,54); recovery=problem.gameObject;
        Button(problem,"Thử lại",0,1,7,-7,149,40,()=>Retry?.Invoke());
        Button(problem,"Về MainHub",0,1,166,-7,159,40,()=>Leave?.Invoke());

        var summary=Card(frame,"Kết quả",.5f,.5f,0,0,553,265); result=summary.gameObject;
        outcome=Label(summary,"Kết quả trận",.5f,1,0,-26,508,152,"",23,text,true,TextAnchor.MiddleCenter);
        Button(summary,"Chơi lại",.5f,0,-87,26,153,45,()=>Restart?.Invoke());
        Button(summary,"Về MainHub",.5f,0,87,26,153,45,()=>Leave?.Invoke());
        recovery.SetActive(false); result.SetActive(false);
        objectiveNotice.resizeTextForBestFit=true;
        objectiveNotice.resizeTextMinSize=12;
        objectiveNotice.resizeTextMaxSize=22;
        widgetsReady = true;
    }


    private DetailWindow BuildWindow(Transform parent, Page page)
    {
        string title = page switch
        {
            Page.Mission => "Nhiệm vụ", Page.Controls => "Thao tác", Page.Rules => "Giới thiệu",
            Page.Bag => "Túi đồ", _ => "Điện thoại"
        };
        string hierarchyName = page == Page.Mission ? "Hub Nhiệm Vụ" : "Hub " + title;
        var panelRoot = Card(parent, hierarchyName, .5f, .5f, 0, 0, 678, 421);
        Label(panelRoot, "Tiêu đề", 0, 1, 17, -12, 465, 39, page == Page.Mission ? "Nhiệm vụ cá nhân" : title, 25, teal, true);
        Button(panelRoot, "Tiếp tục", 1, 1, -15, -12, 133, 38, () => Open(Page.Closed));
        var viewport = Rect(panelRoot, "Khung cuộn", 0, 1, 17, -62, 644, 291);
        viewport.gameObject.AddComponent<Image>().color = new Color(.06f,.13f,.15f,.66f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect(viewport, "Nội dung", 0, 1, 8, -7, 625, 0);
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 4;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var scroller = viewport.gameObject.AddComponent<ScrollRect>();
        scroller.viewport = viewport;
        scroller.content = content;
        scroller.horizontal = false;
        scroller.movementType = ScrollRect.MovementType.Clamped;
        panelRoot.gameObject.SetActive(false);
        return new DetailWindow { panel = panelRoot, rows = content, scroll = scroller };
    }

    internal void ForgetPreview()
    {
        if(!isPreview) return;
        widgetsReady = false;
        root=null;
        Array.Clear(playerNames, 0, playerNames.Length);
        Array.Clear(playerStatuses, 0, playerStatuses.Length);
        windows.Clear();
        CurrentPage=Page.Closed;
        deadStates.Clear();
        deathMessages.Clear();
    }

    internal void Toggle(Page page)=>Open(CurrentPage==page?Page.Closed:page);

    internal void Open(Page page)
    {
        if(CurrentPage==page) return;
        CurrentPage=page;
        if(isPreview) return;
        if(IsOpen) { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
        if(EventSystem.current!=null) EventSystem.current.SetSelectedGameObject(null);
    }

    internal void Draw(Data state)
    {
        if(!IsBuilt) return;
        progress.text=state.progress??"";
        location.text = state.location ?? "Đang xác định vị trí";
        timer.text=state.clock??"—";
        timer.color = state.elapsedSeconds >= GameRoundClock.WarningAt ? GameRoundClock.WarningColor : text;
        objectiveNotice.text=state.objective??"";
        objectiveNotice.transform.parent.gameObject.SetActive(!string.IsNullOrWhiteSpace(state.objective));
        phoneNotice.text=state.notice??"";
        phoneNotice.transform.parent.gameObject.SetActive(!state.ended&&CurrentPage!=Page.Phone&&!string.IsNullOrWhiteSpace(state.notice));
        crosshair.gameObject.SetActive(!isPreview&&!IsOpen&&Cursor.lockState==CursorLockMode.Locked);
        heldCaption.text=state.heldCaption??"Tay trống";
        prompt.text=state.hint??"";
        status.text = !state.ended && !state.waiting && GameRoundClock.IsWarning(state.elapsedSeconds)
            ? GameRoundClock.Warning + (string.IsNullOrEmpty(state.note) ? "" : " · " + state.note)
            : state.note ?? "";
        radar.text=state.teammates??"";
        DrawRoster(state);

        var messages=state.messages??Array.Empty<string>();
        phoneShortcut.SetActive(CurrentPage==Page.Closed&&!state.ended&&(state.phone||messages.Any()));
        recovery.SetActive(state.waiting&&!state.ended&&Retry!=null&&Leave!=null);
        result.SetActive(state.ended);
        if(state.ended) outcome.text=state.resultText??"TRẬN KẾT THÚC";
        windows.TryGetValue(CurrentPage, out var activeWindow);
        foreach (var window in windows.Values)
            window.panel.gameObject.SetActive(!state.ended && window == activeWindow);
        if (state.ended || activeWindow == null) { shown = Page.Closed; return; }

        rows = activeWindow.rows;
        scroll = activeWindow.scroll;
        bool composing=CurrentPage==Page.Phone&&state.phone;
        if(!composing&&phoneTools.activeSelf) phoneInput.text="";
        phoneTools.SetActive(composing);
        var items=CurrentPage==Page.Bag?(state.bag??Array.Empty<Item>()).ToArray():Array.Empty<Item>();
        string next=CurrentPage switch
        {
            Page.Bag=>string.Join("|",items.Select(item=>$"{item.id}/{item.kind}/{item.name}/{item.count}/{item.selected}/{item.gold}")),
            Page.Controls=>state.controls,
            Page.Mission=>$"{state.mission}/{state.missionFound}",
            Page.Rules=>state.monsterName,
            Page.Phone=>$"{state.phone}|"+string.Join("|",messages),
            _=>""
        };
        var icon=CurrentPage==Page.Mission?state.missionIcon:CurrentPage==Page.Rules?state.monsterPortrait:null;
        if(shown==CurrentPage&&signature==next&&renderedIcon==icon) return;
        float lastScroll=shown==CurrentPage?scroll.verticalNormalizedPosition:1f;
        shown=CurrentPage;
        signature=next;
        renderedIcon=icon;
        foreach(var child in rows.Cast<Transform>().ToArray())
        {
            child.gameObject.SetActive(false);
            if(Application.isPlaying) Destroy(child.gameObject); else DestroyImmediate(child.gameObject);
        }
        switch(CurrentPage)
        {
            case Page.Bag:
                DrawBag(items);
                break;
            case Page.Controls:
                DrawControls(state.controls);
                break;
            case Page.Mission:
                if(string.IsNullOrWhiteSpace(state.mission))
                    Row("Tìm ba chìa trong phòng tối và đem tới trạm bơm tầng giữa.",teal);
                else
                {
                    DrawMissionCard(state);
                    Row("Giữ vật phẩm nhiệm vụ trong túi cho đến lúc thoát.",text);
                    Row("Nếu bị loại, nhiệm vụ cá nhân thất bại dù đồng đội thắng.",text);
                }
                break;
            case Page.Rules:
                MonsterGuide(state);
                Row("Nhặt đủ ba chìa. Dùng phím tương tác ở trạm bơm tầng giữa để lắp cả ba.",teal,48);
                Row("Chờ 5 phút cho nước rút rồi qua cửa thoát ở tầng đáy. Vàng còn trong túi được tính khi chốt kết quả qua Lobby.",text,49);
                Row("Quái Bóng Tối dừng khi lọt vào tầm nhìn. Dùng đèn pin để thấy quái trong phòng tối. Đòn đầu gây thương tích, đòn thứ hai gây chết.",text,57);
                Row("Thắng khi cả đội còn sống đã thoát. Hết giờ hoặc cả đội bị loại thì thua.",text,48);
                break;
            case Page.Phone:
                if(!state.phone) Row("Bật điện thoại đã chọn để gửi tin.",teal);
                if(!messages.Any()) Row("Chưa có tin nhắn.",text);
                foreach(var message in messages) Row(message,text,47);
                break;
        }
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition=CurrentPage==Page.Phone?0f:lastScroll;
    }

    private void DrawRoster(Data state)
    {
        if(rosterRoom!=state.room || rosterRound!=state.round)
        {
            rosterRoom=state.room; rosterRound=state.round;
            deadStates.Clear();
            deathMessages.Clear();
        }
        const string empty="—";
        Color deadColor=new Color(1,.63f,.60f);
        float now=Time.unscaledTime;
        for(int i=0;i<PlayerSlots;i++)
        {
            if (playerNames[i] == null || playerStatuses[i] == null) continue;
            playerNames[i].text=empty;
            playerNames[i].color=text;
            playerStatuses[i].text="";
        }
        foreach(var player in state.players??Array.Empty<Player>())
        {
            if(player.slot<0 || player.slot>=PlayerSlots ||
                playerNames[player.slot] == null || playerStatuses[player.slot] == null) continue;
            playerNames[player.slot].text=string.IsNullOrWhiteSpace(player.name)?$"Người chơi {player.slot+1}":player.name;
            playerNames[player.slot].color=player.dead?deadColor:text;
            playerStatuses[player.slot].text=player.status;
            playerStatuses[player.slot].color=player.dead?deadColor:player.status is "Gục" or "Bị thương"?amber:teal;
            if(!isPreview&&!string.IsNullOrEmpty(player.id))
            {
                if(player.dead&&deadStates.TryGetValue(player.id,out bool wasDead)&&!wasDead)
                    deathMessages.Add((playerNames[player.slot].text,now+5f));
                deadStates[player.id]=player.dead;
            }
        }
        deathMessages.RemoveAll(message=>message.expires<=now);
        deathNotice.text=string.Join("\n",deathMessages.Select(message=>message.name+" đã chết"));
        deathNotice.transform.parent.gameObject.SetActive(deathMessages.Count>0);
    }

    private void DrawControls(string bindings)
    {
        foreach(var row in (bindings??string.Empty).Split('\n'))
        {
            if(string.IsNullOrWhiteSpace(row)) continue;
            var pair=row.Split('\t');
            ControlRow(pair[0],pair.Length>1?pair[1]:"");
        }
        Row("Cầm gậy để đập hoặc cầm đá để ném bằng phím dùng vật phẩm.",teal);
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


    private void DrawBag(Item[] items)
    {
        Row($"Giá trị vàng trong túi: {items.Sum(item=>item.gold)} Coins",amber);
        if(items.Length==0) { Row("Túi đồ đang trống.",text); return; }
        if(items.Any(item=>!string.IsNullOrEmpty(item.id)))
            Row("Bấm vào món để cầm. Xem phím dùng và bỏ món trong Thao tác.",teal);
        const int columns=5;
        var grid=Rect(rows,"Lưới vật phẩm",0,1,0,0,625,0);
        grid.gameObject.AddComponent<LayoutElement>().preferredHeight=Mathf.CeilToInt(items.Length/(float)columns)*122f;
        var cells=grid.gameObject.AddComponent<GridLayoutGroup>();
        cells.cellSize=new Vector2(112,112); cells.spacing=new Vector2(10,10);
        cells.padding=new RectOffset(4,0,0,0);
        cells.constraint=GridLayoutGroup.Constraint.FixedColumnCount; cells.constraintCount=columns;
        foreach(var item in items)
        {
            var cell=Rect(grid,item.name,0,1,0,0,112,112);
            var background=cell.gameObject.AddComponent<Image>();
            background.color=item.selected?new Color(.19f,.40f,.40f):new Color(.08f,.17f,.19f);
            if(!string.IsNullOrEmpty(item.id))
            {
                var button=cell.gameObject.AddComponent<Button>();
                button.targetGraphic=background;
                button.navigation=new global::UnityEngine.UI.Navigation {mode=global::UnityEngine.UI.Navigation.Mode.None};
                button.onClick.AddListener(()=>{ if(Cursor.lockState!=CursorLockMode.Locked) SelectItem?.Invoke(item.id); });
            }
            Icon(Rect(cell,"Ảnh vật phẩm",.5f,1,0,-5,61,61),item.icon,item.kind);
            var caption=Label(cell,"Tên vật phẩm",.5f,0,0,20,104,28,item.name,13,text,true,TextAnchor.MiddleCenter);
            caption.resizeTextForBestFit=true; caption.resizeTextMinSize=9; caption.resizeTextMaxSize=13;
            Label(cell,"Số lượng",.5f,0,0,3,104,18,$"×{item.count}",15,teal,true,TextAnchor.MiddleCenter);
            if(item.selected) Label(cell,"Đang cầm",0,1,5,-3,21,17,"✓",14,teal,true);
        }
    }

    private void DrawMissionCard(Data state)
    {
        var card=Rect(rows,"Vật phẩm cần tìm",0,1,0,0,625,116);
        card.gameObject.AddComponent<LayoutElement>().preferredHeight=116;
        var background=card.gameObject.AddComponent<Image>();
        background.color=new Color(.08f,.17f,.19f);
        background.raycastTarget=false;

        var icon=Rect(card,"Ảnh vật phẩm",0,.5f,15,0,84,84);
        Icon(icon,state.missionIcon,state.missionKind);
        var name=Label(card,"Tên vật phẩm",0,1,114,-17,407,36,state.mission,24,text,true);
        name.resizeTextForBestFit=true;
        name.resizeTextMinSize=14;
        name.resizeTextMaxSize=24;
        Label(card,"Số lượng yêu cầu",0,1,114,-59,407,32,"Cần tìm 1 món",17,text);
        Label(card,"Tiến độ nhặt",1,.5f,-15,0,78,48,state.missionFound?"1/1":"0/1",25,
            state.missionFound?teal:amber,true,TextAnchor.MiddleCenter);
    }


    private void MonsterGuide(Data state)
    {
        var card=Card(rows,"Quái vật Map003",0,1,0,0,625,85);
        card.gameObject.AddComponent<LayoutElement>().preferredHeight=85;
        Icon(Rect(card,"Ảnh quái",0,.5f,14,0,65,65),state.monsterPortrait,null);
        Label(card,"Tên quái",0,.5f,101,0,494,48,state.monsterName??"Bóng Tối",23,teal,true);
    }

    private void Icon(RectTransform image,Sprite sprite,string kind)
    {
        if(sprite!=null)
        {
            var graphic=image.gameObject.AddComponent<Image>();
            graphic.sprite=sprite; graphic.preserveAspect=true; graphic.raycastTarget=false;
            return;
        }
        int equipment=Array.IndexOf(EquipmentIconIds,kind);
        int mission=Array.IndexOf(MissionIconIds,kind);
        var atlas=equipment>=0?equipmentIcons:((kind is "key" or "coin")||mission>=0)?objectiveIcons:null;
        if(atlas!=null)
        {
            int index=equipment>=0?equipment:mission>=0?mission+2:kind=="key"?0:1;
            int columns=equipment>=0?3:4;
            float width=1f/columns;
            var graphic=image.gameObject.AddComponent<RawImage>();
            graphic.texture=atlas;
            graphic.uvRect=new Rect(index%columns*width,1-(index/columns+1)*.5f,width,.5f);
            graphic.raycastTarget=false;
        }
        else Label(image,"Ký hiệu",.5f,.5f,0,0,image.sizeDelta.x,image.sizeDelta.y,"◆",20,teal,true,TextAnchor.MiddleCenter);
    }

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
        var node=Rect(parent,name,ax,ay,x,y,w,h);var image=node.gameObject.AddComponent<Image>(); image.color=panel;
        image.raycastTarget=false; return node;
    }
    private static RectTransform Rect(Transform parent,string name,float ax,float ay,float x,float y,float w,float h)
    {
        var node=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        node.SetParent(parent,false);node.anchorMin=node.anchorMax=node.pivot=new Vector2(ax,ay);
        node.sizeDelta=new Vector2(w,h);node.anchoredPosition=new Vector2(x,y);return node;
    }
}
