using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.UI;
using XR = UnityEngine.XR;

namespace CinemaSeatFeature
{
    [RequireComponent(typeof(CinemaSeatManager))]
    [DisallowMultipleComponent]
    public sealed class CinemaUI : MonoBehaviour
    {
        public float menuDistance = 1.2f;
        public float menuScale = 0.00105f;
        private CinemaSeatManager manager;
        private RectTransform canvasRect, grid;
        private GameObject panel;
        private Text currentText, currentCinemaText, distanceText, selectedText, selectedCinemaText, heightText, screenText, mapHint, mapTitle, countText;
        private Button basicButton, imaxButton, moveButton, selectedButton, backButton;
        private Font font, ownedFont;
        private GameObject buttonPrefab;
        private CinemaMenuStyle style;
        private Slider heightSlider;
        private float verticalOffset = -.05f;
        private bool keepMenuOpenAfterMove = true;
        private bool followHead = false;
        private bool followRig = true;
        private bool followTrackedPosition = true;
        // Orientation is captured on open/seat change; tracked translation is optional.
        private Vector3 rigAnchorLocal;
        private Quaternion rigMenuRotation = Quaternion.identity;
        private Sprite roundedSprite;
        private Texture2D roundedTexture;
        private Camera menuCamera;
        private int originalCullingMask;
        private bool imax, ready, previousB, previousA, selectedWheelchair;
        private int rowIndex = 6, seatNumber = 15, focusRow = -1;
        private readonly Color background = new Color32(12,18,30,255);
        private readonly Color surface = new Color32(21,31,47,255);
        private Color inset = new Color32(29,42,61,255);
        private Color normal = new Color32(62,80,103,255);
        private Color selected = new Color32(30,123,94,255);
        private Color wheelchair = new Color32(54,99,163,255);
        private Color currentColor = new Color32(248,192,84,255);
        private Color accent = new Color32(36,105,174,255);
        private readonly Color ink = new Color32(236,242,251,255);
        private readonly Color muted = new Color32(166,184,207,255);
        private readonly Color teal = new Color32(117,232,185,255);
        private readonly Dictionary<Button, Color> seatColors = new Dictionary<Button, Color>();
        private readonly Dictionary<Button, Text> seatLabels = new Dictionary<Button, Text>();

        private IEnumerator Start()
        {
            manager = GetComponent<CinemaSeatManager>();
            if (!manager.Configure()) yield break;
            manager.PrepareRig();
            float start = Time.realtimeSinceStartup;
            // On Quest, wait briefly for the first tracked head pose.
            while (Time.realtimeSinceStartup - start < 5f)
            {
                if (XR.InputDevices.GetDeviceAtXRNode(XR.XRNode.Head).TryGetFeatureValue(XR.CommonUsages.isTracked, out bool tracked) && tracked) break;
#if UNITY_EDITOR
                if (!XR.XRSettings.isDeviceActive) break;
#endif
                yield return null;
            }
            yield return null;
            if (!manager.SelectSeat(false,rowIndex,seatNumber))
            {
                bool found = false;
                for (int r = 0; r < manager.RowCount(false) && !found; r++)
                    if (manager.Seats(false,r).Count > 0)
                    { rowIndex = r; seatNumber = manager.SeatNumber(manager.Seats(false,r)[0]); found = manager.SelectSeat(false,r,seatNumber); }
                if (!found) yield break;
            }
            CreateUI();
            BuildSeats();
            ready = true;
            OpenMenu();
        }
        private void Update()
        {
            if (!ready) return;
            var hand = XR.InputDevices.GetDeviceAtXRNode(XR.XRNode.RightHand);
            bool b = hand.TryGetFeatureValue(XR.CommonUsages.secondaryButton, out bool pressed) && pressed;
            bool a = hand.TryGetFeatureValue(XR.CommonUsages.primaryButton, out bool primaryPressed) && primaryPressed;
            // Input System XR devices (including the XRI simulator) may not appear in XR.InputDevices.
            foreach (var device in InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.XR.XRController)) continue;
                bool right = false;
                foreach (var usage in device.usages)
                    if (usage == UnityEngine.InputSystem.CommonUsages.RightHand) { right = true; break; }
                if (!right) continue;
                var primary = device.TryGetChildControl("primaryButton") as UnityEngine.InputSystem.Controls.ButtonControl;
                var secondary = device.TryGetChildControl("secondaryButton") as UnityEngine.InputSystem.Controls.ButtonControl;
                a |= primary != null && primary.isPressed;
                b |= secondary != null && secondary.isPressed;
            }
            var keyboard = Keyboard.current;
            bool pcMenu = keyboard != null &&
                (keyboard.bKey.wasPressedThisFrame || keyboard.mKey.wasPressedThisFrame);
            bool pcMove = keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
            bool toggle = (b && !previousB) || pcMenu;
            bool confirm = (a && !previousA) || pcMove;
            // Track both buttons even with the menu hidden, so a held button
            // cannot accidentally confirm when the menu is reopened.
            previousB = b;
            previousA = a;
            if (toggle)
            {
                if (panel.activeSelf) CloseMenu(); else OpenMenu();
                return;
            }
            if (confirm && panel.activeSelf && moveButton.interactable)
                Move();
        }
        private void LateUpdate()
        {
            if (ready && canvasRect != null && manager != null && manager.HeadCamera != null)
                UpdateMenuPose(false);
        }
        private void OnDestroy()
        {
            if (canvasRect != null) Destroy(canvasRect.gameObject);
            if (menuCamera != null) menuCamera.cullingMask = originalCullingMask;
            if (ownedFont != null) Destroy(ownedFont);
            if (roundedSprite != null) Destroy(roundedSprite);
            if (roundedTexture != null) Destroy(roundedTexture);
        }
        private RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(w,h);
            return rect;
        }
        private Text Label(Transform parent,string name,string value,float x,float y,float w,float h,int size,Color color)
        {
            var rect = Rect(name,parent,x,y,w,h);
            var t = rect.gameObject.AddComponent<Text>();
            t.font = font; t.text = value; t.fontSize = size; t.color = color;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
        private Image Fill(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
            image.color = color; image.raycastTarget = raycast;
            return image;
        }
        private Button MakeButton(Transform parent,string name,string text,float x,float y,float w,float h,int size,Color color,UnityEngine.Events.UnityAction click)
        {
            if (buttonPrefab != null)
            {
                var instance = Instantiate(buttonPrefab, parent, false);
                instance.name = name;
                var r = (RectTransform)instance.transform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f,.5f);
                r.anchoredPosition = new Vector2(x,y);
                r.sizeDelta = new Vector2(w,h);
                var b = instance.GetComponent<Button>();
                b.image.color = color;
                var label = b.GetComponentInChildren<Text>(true);
                label.font = font; label.text = text; label.fontSize = size;
                label.raycastTarget = false;
                label.rectTransform.sizeDelta = new Vector2(w,h);
                b.onClick.AddListener(click);
                return b;
            }
            var rect = Rect(name,parent,x,y,w,h);
            var image = Fill(rect,color,true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            var colors = button.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(.86f,.9f,1f); colors.pressedColor = new Color(.70f,.75f,.82f); colors.selectedColor = Color.white; colors.disabledColor = new Color(.46f,.49f,.55f,.75f);
            button.colors = colors;
            Label(rect,"Label",text,0,0,w,h,size,Color.white).fontStyle = FontStyle.Bold;
            button.onClick.AddListener(click);
            return button;
        }
        private Font LoadKoreanFont()
        {
            // Optional user-provided font for identical text on PC and Quest.
            Font bundled = Resources.Load<Font>("CinemaKorean");
            if (bundled != null && bundled.dynamic && bundled.HasCharacter('한'))
                return bundled;
            // Windows normally has Malgun Gothic; Android may supply Noto CJK.
            try
            {
                string[] candidates = { "Malgun Gothic", "맑은 고딕", "Noto Sans CJK KR",
                    "Noto Sans KR", "Noto Sans CJK", "NanumGothic", "Nanum Gothic",
                    "Apple SD Gothic Neo", "Gulim", "Arial Unicode MS" };
                ownedFont = Font.CreateDynamicFontFromOSFont(candidates, 32);
                if (ownedFont != null && ownedFont.HasCharacter('한') && ownedFont.HasCharacter('좌'))
                    return ownedFont;
                if (ownedFont != null) { Destroy(ownedFont); ownedFont = null; }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Cinema UI font lookup: " + e.Message, this);
            }
            Debug.LogWarning("Cinema UI: 한글 폰트가 없으면 Resources/CinemaKorean.ttf를 추가하세요.", this);
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        // One shared nine-sliced sprite; no external art or textures required.
        private void CreateRoundedSprite()
        {
            const int size = 64;
            const float radius = 13f;
            roundedTexture = new Texture2D(size,size,TextureFormat.RGBA32,false);
            roundedTexture.name = "Cinema UI rounded corners";
            roundedTexture.wrapMode = TextureWrapMode.Clamp;
            roundedTexture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size*size];
            for (int y=0;y<size;y++) for (int x=0;x<size;x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x+.5f-size*.5f)-(size*.5f-radius),0f);
                float dy = Mathf.Max(Mathf.Abs(y+.5f-size*.5f)-(size*.5f-radius),0f);
                float alpha = Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));
                pixels[y*size+x] = new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255f));
            }
            roundedTexture.SetPixels32(pixels); roundedTexture.Apply(false,false);
            roundedSprite = Sprite.Create(roundedTexture,new UnityEngine.Rect(0,0,size,size),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect,new Vector4(16,16,16,16));
        }
        private RectTransform Card(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var r = Rect(name,parent,x,y,w,h); Fill(r,color); return r;
        }
        private Text LeftLabel(Transform parent,string name,string text,float x,float y,float w,float h,int size,Color color,bool bold=false)
        {
            var t = Label(parent,name,text,x,y,w,h,size,color);
            t.alignment=TextAnchor.MiddleLeft;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;
            if(bold) t.fontStyle=FontStyle.Bold;
            return t;
        }
        private void Legend(Transform parent,string name,string label,float x,Color color)
        {
            Card(parent,name+"Swatch",x,-462,26,26,color);
            LeftLabel(parent,name,label,x+105,-462,166,42,26,muted);
        }
        private void CreateUI()
        {
            font = LoadKoreanFont();
            buttonPrefab = Resources.Load<GameObject>("CinemaSeatButton");
            CreateRoundedSprite();
            var obj = new GameObject("CinemaCanvas (Runtime)",typeof(RectTransform),typeof(Canvas));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,gameObject.scene);
            int uiLayer=LayerMask.NameToLayer("UI"); if(uiLayer>=0) obj.layer=uiLayer;
            canvasRect=(RectTransform)obj.transform;
            canvasRect.sizeDelta=new Vector2(2100,1200);
            canvasRect.localScale=Vector3.one*menuScale;
            var canvas=obj.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace; canvas.worldCamera=manager.HeadCamera; canvas.sortingOrder=10;
            menuCamera=manager.HeadCamera; originalCullingMask=menuCamera.cullingMask;
            if(uiLayer>=0) menuCamera.cullingMask|=1<<uiLayer;
            obj.AddComponent<GraphicRaycaster>(); obj.AddComponent<TrackedDeviceGraphicRaycaster>();

            var menuPrefab = Resources.Load<GameObject>("CinemaMenu");
            if (menuPrefab != null)
            {
                panel = Instantiate(menuPrefab, canvasRect, false);
                panel.name = "SeatPanel (Prefab)";
                style = panel.GetComponent<CinemaMenuStyle>();
                if (style != null)
                {
                    menuDistance = style.menuDistance; menuScale = style.menuScale;
                    verticalOffset = style.verticalOffset;
                    keepMenuOpenAfterMove = style.keepMenuOpenAfterMove;
                    followHead = style.followHead;
                    followRig = style.followRig;
                    followTrackedPosition = style.followTrackedPosition;
                    normal = style.normalSeat; selected = style.selectedSeat;
                    wheelchair = style.wheelchairSeat; currentColor = style.currentSeat;
                    accent = style.activeTab; inset = style.inactiveTab;
                }
                canvasRect.localScale = Vector3.one * menuScale;
                canvasRect.sizeDelta = ((RectTransform)panel.transform).sizeDelta;
                foreach (var label in panel.GetComponentsInChildren<Text>(true)) label.font = font;
                grid = FindPart<RectTransform>("SeatGrid");
                mapTitle = FindPart<Text>("MapTitle"); countText = FindPart<Text>("Count");
                mapHint = FindPart<Text>("MapHint"); screenText = FindPart<Text>("ScreenText");
                currentText = FindPart<Text>("CurrentSeat"); currentCinemaText = FindPart<Text>("CurrentCinema");
                distanceText = FindPart<Text>("Distance"); selectedText = FindPart<Text>("SelectedSeat");
                selectedCinemaText = FindPart<Text>("SelectedCinema"); heightText = FindPart<Text>("HeightText");
                basicButton = BindButton("BasicButton", () => ChangeCinema(false));
                imaxButton = BindButton("IMAXButton", () => ChangeCinema(true));
                BindButton("CloseButton", CloseMenu);
                backButton = BindButton("BackToMap", () => { focusRow = -1; BuildSeats(); });
                BindButton("HeightDown", () => AdjustHeight(-.05f));
                BindButton("HeightUp", () => AdjustHeight(.05f));
                moveButton = BindButton("MoveButton", Move);
                heightSlider = FindPart<Slider>("HeightSlider");
                heightSlider.SetValueWithoutNotify(manager.eyeHeight);
                heightSlider.onValueChanged.AddListener(value =>
                {
                    manager.ChangeEyeHeight(value - manager.eyeHeight);
                    Refresh();
                });
                ApplyLegendColors();
                panel.SetActive(false);
                Debug.Log("Cinema UI: editable VR template-style prefab loaded.", this);
                return;
            }
            Debug.LogWarning("Cinema UI: CinemaMenu prefab not found; using previous runtime layout.", this);
                        var root=Rect("SeatPanel",canvasRect,0,0,2100,1200); panel=root.gameObject; Fill(root,background);
            Card(root,"BrandMark",-966,525,12,82,teal);
            LeftLabel(root,"Title","VR 영화관",-695,546,490,64,48,ink,true);
            LeftLabel(root,"Subtitle","나에게 맞는 관람 좌석을 찾아보세요",-615,492,650,38,26,muted);
            var tabs=Card(root,"CinemaTabs",380,525,760,92,surface);
            basicButton=MakeButton(tabs,"BasicButton","일반 영화관",-185,0,354,72,32,accent,()=>ChangeCinema(false));
            imaxButton=MakeButton(tabs,"IMAXButton","IMAX 영화관",185,0,354,72,32,inset,()=>ChangeCinema(true));
            MakeButton(root,"CloseButton","닫기",930,525,156,76,30,inset,CloseMenu);

            var map=Card(root,"MapCard",-278,-30,1508,1010,surface);
            mapTitle=LeftLabel(map,"MapTitle","좌석 배치도",-470,450,510,55,34,ink,true);
            countText=Label(map,"Count","",515,450,390,50,27,muted);
            var screen=Card(map,"ScreenBar",0,367,1120,50,new Color32(196,214,235,255));
            screenText=Label(screen,"ScreenText","스크린",0,0,1100,50,27,background);
            screenText.fontStyle=FontStyle.Bold;
            grid=Rect("SeatGrid",map,0,-22,1440,710);
            mapHint=Label(map,"MapHint","좌석을 선택하거나 열 이름을 눌러 확대하세요",0,-397,1360,42,25,muted);
            backButton=MakeButton(map,"BackToMap","전체 배치도",-540,450,350,60,27,accent,()=>{focusRow=-1;BuildSeats();});
            Legend(map,"CurrentLegend","현재 위치",-640,currentColor);
            Legend(map,"SelectedLegend","선택 좌석",-280,selected);
            Legend(map,"WheelchairLegend","휠체어석",80,wheelchair);
            Legend(map,"NormalLegend","일반 좌석",440,normal);

            var side=Card(root,"InfoCard",768,-30,520,1010,surface);
            LeftLabel(side,"InfoTitle","관람 정보",0,450,444,55,34,ink,true);
            var currentCard=Card(side,"CurrentCard",0,282,450,240,inset);
            LeftLabel(currentCard,"CurrentCaption","현재 위치",0,81,380,42,26,currentColor,true);
            currentText=LeftLabel(currentCard,"CurrentSeat","",0,16,380,88,70,currentColor,true);
            currentCinemaText=LeftLabel(currentCard,"CurrentCinema","",0,-51,380,38,29,ink);
            distanceText=LeftLabel(currentCard,"Distance","",0,-92,380,35,24,muted);
            var targetCard=Card(side,"TargetCard",0,18,450,248,inset);
            LeftLabel(targetCard,"SelectedCaption","선택 좌석",0,84,380,42,26,teal,true);
            selectedText=LeftLabel(targetCard,"SelectedSeat","",0,13,380,88,64,teal,true);
            selectedCinemaText=LeftLabel(targetCard,"SelectedCinema","",0,-66,380,65,26,ink);
            LeftLabel(side,"HeightCaption","관람 눈높이",0,-152,442,40,28,muted,true);
            heightText=Label(side,"HeightText","",0,-210,230,64,34,ink);
            MakeButton(side,"HeightDown","-",-172,-210,92,64,36,inset,()=>AdjustHeight(-.05f));
            MakeButton(side,"HeightUp","+",172,-210,92,64,36,inset,()=>AdjustHeight(.05f));
            moveButton=MakeButton(side,"MoveButton","좌석으로 이동",0,-365,450,82,32,selected,Move);
            Label(side,"Hint","B / M : 메뉴 열기 · 닫기\nEnter / A : 좌석 이동",0,-458,460,64,24,muted);
            Label(root,"Footer","좌석을 선택한 후 Enter 또는 오른쪽 A 버튼으로 이동할 수 있습니다.",0,-570,2000,40,25,muted);
            style = panel.AddComponent<CinemaMenuStyle>();
            style.menuDistance = menuDistance;
            style.menuScale = menuScale;
            panel.SetActive(false);
        }
        private T FindPart<T>(string partName) where T : Component
        {
            foreach (var part in panel.GetComponentsInChildren<T>(true))
                if (part.name == partName) return part;
            throw new System.InvalidOperationException("CinemaMenu prefab missing: " + partName);
        }
        private Button BindButton(string name, UnityEngine.Events.UnityAction action)
        {
            var b = FindPart<Button>(name);
            b.onClick.AddListener(action);
            return b;
        }
        private void ApplyLegendColors()
        {
            FindPart<Image>("CurrentLegendSwatch").color = currentColor;
            FindPart<Image>("SelectedLegendSwatch").color = selected;
            FindPart<Image>("WheelchairLegendSwatch").color = wheelchair;
            FindPart<Image>("NormalLegendSwatch").color = normal;
            moveButton.image.color = selected;
            currentText.color = currentColor;
            FindPart<Text>("CurrentCaption").color = currentColor;
        }
        private void ChangeCinema(bool value)
        {
            if(imax==value) return;
            imax=value; focusRow=-1;
            // Returning to the cinema you occupy selects the real current seat.
            seatNumber=0;
            if(imax==manager.CurrentIsIMAX && !string.IsNullOrEmpty(manager.CurrentSeatName))
            {
                rowIndex=manager.CurrentSeatName[0]-'A';
                int.TryParse(manager.CurrentSeatName.Substring(1),out seatNumber);
                foreach(var seat in manager.Seats(imax,rowIndex))
                    if(manager.SeatNumber(seat)==seatNumber) selectedWheelchair=manager.IsWheelchair(seat);
            }
            BuildSeats();
        }
        private void BuildSeats()
        {
            selectedButton=null; seatColors.Clear(); seatLabels.Clear();
            foreach(Transform child in grid) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            float min=float.PositiveInfinity,max=float.NegativeInfinity, gap=float.PositiveInfinity;
            int total=0;
            for(int r=0;r<manager.RowCount(imax);r++)
            {
                var seats=manager.Seats(imax,r); total+=seats.Count;
                for(int c=0;c<seats.Count;c++)
                {
                    float x=manager.SeatX(imax,seats[c]); min=Mathf.Min(min,x);max=Mathf.Max(max,x);
                    if(c>0) {float d=x-manager.SeatX(imax,seats[c-1]);if(d>.001f) gap=Mathf.Min(gap,d);}
                }
            }
            bool focused=focusRow>=0;
            backButton.gameObject.SetActive(focused); mapTitle.gameObject.SetActive(!focused);
            countText.text=focused?$"{(char)('A'+focusRow)}열 · {manager.Seats(imax,focusRow).Count}자리":$"{total}자리 · {manager.RowCount(imax)}열";
            mapHint.text=focused?"확대된 열에서 좌석을 선택하세요 · 전체 배치도로 돌아갈 수 있어요":"좌석을 선택하거나 열 이름을 눌러 확대하세요";
            if(focused)
            {
                var seats=manager.Seats(imax,focusRow);
                Label(grid,"FocusTitle",$"{(char)('A'+focusRow)}열 좌석 선택",0,250,1300,70,44,ink).fontStyle=FontStyle.Bold;
                // Large targets, split into lines; original seat numbers are preserved.
                const int perLine=20;
                int lines=Mathf.Max(1,Mathf.CeilToInt(seats.Count/(float)perLine));
                for(int i=0;i<seats.Count;i++)
                {
                    int line=i/perLine, column=i%perLine;
                    int lineCount=Mathf.Min(perLine,seats.Count-line*perLine);
                    float x=(column-(lineCount-1)*.5f)*68f;
                    float y=90f-line*125f;
                    AddSeat(focusRow,seats[i],x,y,62,86,28,true);
                }
                if(lines==1) Label(grid,"FocusNote","좌석 번호는 실제 영화관 배치와 동일합니다.",0,-110,1300,52,29,muted);
            }
            else if(!float.IsInfinity(min))
            {
                float width=max-min>.001f&&!float.IsInfinity(gap)?Mathf.Clamp(1270f*gap/(max-min)-3f,12f,52f):40f;
                float pitch=655f/manager.RowCount(imax);
                for(int r=0;r<manager.RowCount(imax);r++)
                {
                    int rr=r; float y=327.5f-(r+.5f)*pitch;
                    MakeButton(grid,$"Row_{r}",((char)('A'+r)).ToString(),-682,y,62,Mathf.Min(50,pitch-3),26,inset,()=>{focusRow=rr;BuildSeats();});
                    foreach(var seat in manager.Seats(imax,r))
                    {
                        float x=Mathf.Lerp(-605f,665f,Mathf.InverseLerp(min,max,manager.SeatX(imax,seat)));
                        AddSeat(r,seat,x,y,width,Mathf.Min(50,pitch-5),Mathf.Clamp(Mathf.FloorToInt(width*.68f),10,25),false);
                    }
                }
            }
            Refresh();
        }
        private void AddSeat(int r,Transform seat,float x,float y,float w,float h,int size,bool fullName)
        {
            int number=manager.SeatNumber(seat); bool accessible=manager.IsWheelchair(seat);
            string id=$"{(char)('A'+r)}{number}";
            Color baseColor=accessible?wheelchair:normal;
            Button button=null;
            button=MakeButton(grid,"Seat_"+id,fullName?id:number.ToString(),x,y,w,h,size,baseColor,()=>Choose(r,number,button,accessible));
            seatColors.Add(button,baseColor); seatLabels.Add(button,button.GetComponentInChildren<Text>());
            if(r==rowIndex&&number==seatNumber) {selectedButton=button;selectedWheelchair=accessible;}
        }
        private void Choose(int r,int n,Button button,bool accessible)
        {
            rowIndex=r; seatNumber=n; selectedButton=button;selectedWheelchair=accessible;Refresh();
        }
        private void RefreshSeatColors()
        {
            foreach(var entry in seatColors)
            {
                Button button=entry.Key;if(button==null)continue;
                bool isCurrent=imax==manager.CurrentIsIMAX&&button.name=="Seat_"+manager.CurrentSeatName;
                button.image.color=isCurrent?currentColor:button==selectedButton?selected:entry.Value;
                seatLabels[button].color=isCurrent?background:ink;
            }
        }
        private void AdjustHeight(float delta) {manager.ChangeEyeHeight(delta);Refresh();}
        private void Move()
        {
            // A selected seat can remain selected while switching between map and row zoom.
            if (seatNumber <= 0 || !manager.SelectSeat(imax, rowIndex, seatNumber)) return;

            // Capture the new seat reference after the XR Origin has moved.
            PositionMenu();
            Refresh();
            if (!keepMenuOpenAfterMove) CloseMenu();
        }
        private void Refresh()
        {
            RefreshSeatColors();
            currentText.text=manager.CurrentSeatName;
            currentCinemaText.text=manager.CurrentIsIMAX?"IMAX 영화관":"일반 영화관";
            distanceText.text=$"스크린 중앙까지 {manager.GetScreenDistance():F1} m";
            selectedText.text=seatNumber<=0?"미선택":$"{(char)('A'+rowIndex)}{seatNumber}";
            selectedCinemaText.text=seatNumber<=0?"좌석을 선택하세요":(imax?"IMAX 영화관":"일반 영화관")+(selectedWheelchair?" · 휠체어석":"");
            heightText.text=$"{manager.eyeHeight:F2} m";
            if (heightSlider != null) heightSlider.SetValueWithoutNotify(manager.eyeHeight);
            screenText.text=imax?"IMAX 스크린":"스크린";
            basicButton.image.color=imax?inset:accent; imaxButton.image.color=imax?accent:inset;
            moveButton.interactable=seatNumber>0;
        }
        private void PositionMenu() => UpdateMenuPose(true);

        private void UpdateMenuPose(bool recenter)
        {
            if (canvasRect == null || manager == null || manager.HeadCamera == null) return;
            float oldDistance = menuDistance;
            float oldOffset = verticalOffset;
            if (style != null)
            {
                menuDistance = Mathf.Max(.5f, style.menuDistance);
                menuScale = Mathf.Max(.0001f, style.menuScale);
                verticalOffset = style.verticalOffset;
                followHead = style.followHead;
                followRig = style.followRig;
                followTrackedPosition = style.followTrackedPosition;
                keepMenuOpenAfterMove = style.keepMenuOpenAfterMove;
            }
            Transform head = manager.HeadCamera.transform;
            Transform rig = manager.xrOrigin != null ? manager.xrOrigin.transform : null;
            if (followHead)
            {
                // Optional legacy head-locked mode.
                if (canvasRect.parent != head) canvasRect.SetParent(head, false);
                canvasRect.localPosition = new Vector3(0f, verticalOffset, menuDistance);
                canvasRect.localRotation = Quaternion.identity;
                canvasRect.localScale = Vector3.one * menuScale;
                return;
            }
            if (followRig && rig != null)
            {
                // Follow the rig and, optionally, the tracked eye position.
                // Never use the local head rotation to orient this flat panel.
                if (canvasRect.parent != rig)
                {
                    canvasRect.SetParent(rig, false);
                    recenter = true;
                }
                if (recenter)
                {
                    rigAnchorLocal = rig.InverseTransformPoint(head.position);
                    Vector3 forward = Vector3.ProjectOnPlane(
                        manager.ScreenCenter(manager.CurrentIsIMAX) - head.position, Vector3.up);
                    if (forward.sqrMagnitude < .001f)
                        forward = Vector3.ProjectOnPlane(rig.forward, Vector3.up);
                    if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
                    rigMenuRotation = Quaternion.Inverse(rig.rotation) *
                        Quaternion.LookRotation(forward.normalized, Vector3.up);
                }
                // The simulator may translate the tracked camera without moving XR Origin.
                // Follow that translation every frame, but keep the captured orientation.
                // World-space offsets preserve the requested distance even if the rig is scaled.
                Vector3 anchor = followTrackedPosition ? head.position : rig.TransformPoint(rigAnchorLocal);
                Quaternion orientation = rig.rotation * rigMenuRotation;
                canvasRect.SetPositionAndRotation(
                    anchor + orientation * new Vector3(0f, verticalOffset, menuDistance),
                    orientation);
                canvasRect.localScale = Vector3.one * menuScale;
                return;
            }
            // Optional world-fixed mode: both tracking toggles off.
            if (canvasRect.parent != null)
            {
                canvasRect.SetParent(null, true);
                recenter = true;
            }
            canvasRect.localScale = Vector3.one * menuScale;
            if (!recenter && Mathf.Approximately(oldDistance, menuDistance) &&
                Mathf.Approximately(oldOffset, verticalOffset)) return;
            Vector3 worldForward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (worldForward.sqrMagnitude < .001f)
                worldForward = Vector3.ProjectOnPlane(manager.ScreenCenter(manager.CurrentIsIMAX) - head.position, Vector3.up);
            if (worldForward.sqrMagnitude < .001f) worldForward = Vector3.forward;
            worldForward.Normalize();
            canvasRect.position = head.position + worldForward * menuDistance + Vector3.up * verticalOffset;
            canvasRect.rotation = Quaternion.LookRotation(worldForward, Vector3.up);
        }
        private void OpenMenu()
        {
            PositionMenu();
            panel.SetActive(true); Refresh();
        }
        private void CloseMenu() { panel.SetActive(false); }
    }
}
