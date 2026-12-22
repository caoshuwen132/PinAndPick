using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace CSW.PinHover {
public sealed class Mod : KMod.UserMod2 {
    public override void OnLoad(Harmony harmony) {
        base.OnLoad(harmony);
        Cards.InstallCompatibility(harmony);
        Debug.Log("[PinHover] 1.10.0 loaded");
    }
}

[HarmonyPatch(typeof(SelectToolHoverTextCard), "UpdateHoverElements")]
static class Cards {
    struct Card {
        public int index, cell;
        public KSelectable target;
        public bool terrain;
    }
    static readonly List<Card> cards = new List<Card>();
    static readonly FieldInfo bars = AccessTools.Field(typeof(HoverTextDrawer), "shadowBars");
    static readonly MethodInfo count = AccessTools.PropertyGetter(bars.FieldType, "DrawnCount");
    static readonly MethodInfo get = AccessTools.Method(bars.FieldType, "GetDrawn");
    static readonly FieldInfo selectedCell = AccessTools.Field(typeof(SelectTool), "selectedCell");
    static object pool;
    static readonly FieldInfo borders=AccessTools.Field(typeof(HoverTextDrawer),"selectBorders");
    static readonly MethodInfo beginBorder=AccessTools.Method(bars.FieldType,"BeginDrawing");
    static readonly MethodInfo drawBorder=AccessTools.Method(bars.FieldType,"Draw");
    static readonly MethodInfo endBorder=AccessTools.Method(bars.FieldType,"EndDrawing");
    static int outlined=-2;
    static readonly Dictionary<int,int> extensions=new Dictionary<int,int>();
    static readonly Dictionary<int,float> fullWidths=new Dictionary<int,float>();
    static bool JoinsRight(float x,float y,float w,float h,float ex,float ey,float ew,float eh) {
        return ew>0 && Mathf.Abs(x+w-ex)<.1f && Mathf.Abs(y-ey)<.1f && Mathf.Abs(h-eh)<.1f;
    }
    // Better Info Cards appends a second shadow bar to fill each column.
    // Match in unscaled UI coordinates so panning and zooming preserve ownership.
    static Rect[] barBounds=new Rect[64];
    static readonly List<Image> visibleBars=new List<Image>();
    static void MapExtensions() {
        visibleBars.Clear();
        extensions.Clear();
        fullWidths.Clear();
        if (pool==null) pool=bars.GetValue(HoverTextScreen.Instance.drawer);
        int total=(int)count.Invoke(pool,null);
        int firstExtra=0;
        foreach (var c in cards) firstExtra=System.Math.Max(firstExtra,c.index+1);

        if (barBounds.Length<total) System.Array.Resize(ref barBounds,total*2);
        for (int i=0;i<total;i++) {
            var image=(Image)get.Invoke(pool,new object[]{i});
            visibleBars.Add(image);
            barBounds[i]=default(Rect);
            if (!image || !image.isActiveAndEnabled) continue;
            var rect=image.rectTransform;
            barBounds[i]=new Rect(rect.anchoredPosition,rect.sizeDelta);
        }
        if (betterDrawer==null || cards.Count==0) return;
        for (int i=firstExtra;i<total;i++) {
            Rect extra=barBounds[i];
            if (extra.width<=0) continue;
            foreach (var c in cards) {
                Rect bar=barBounds[c.index];
                if (bar.width<=0 || !JoinsRight(bar.x,bar.y,bar.width,bar.height,
                    extra.x,extra.y,extra.width,extra.height)) continue;
                extensions[i]=c.index;
                fullWidths[c.index]=bar.width+extra.width;
                break;
            }
        }
    }

    // Use the native selection border after layout.
    static void SyncBorder() {
        var selected=SelectTool.Instance.selected;
        int index=-1;
        if (selected) {
            var cell=selected.GetComponent<CellSelectionObject>();
            foreach (var c in cards) {
                if (c.terrain ? (cell && cell.SelectedCell==c.cell) : c.target==selected) {
                    index=c.index;
                    break;
                }
            }
        }
        if (index==outlined) return;
        var drawer=HoverTextScreen.Instance.drawer;
        var borderPool=borders.GetValue(drawer);
        beginBorder.Invoke(borderPool,null);
        if (index>=0 && pool!=null && index<(int)count.Invoke(pool,null)) {
            var bar=((Image)get.Invoke(pool,new object[]{index})).rectTransform;
            Vector2 padding=drawer.skin.selectBorder;
            Vector2 position=bar.anchoredPosition+new Vector2(-padding.x,padding.y);
            drawBorder.Invoke(borderPool,new object[]{position});
            var border=((Image)get.Invoke(borderPool,new object[]{0})).rectTransform;
            border.anchoredPosition=position;
            Vector2 size=bar.sizeDelta;
            float width;
            if (fullWidths.TryGetValue(index,out width)) size.x=width;
            border.sizeDelta=size+padding*2f;
        }
        endBorder.Invoke(borderPool,null);
        outlined=index;
    }
    static FieldInfo intercepted, activeCard, betterDrawer, betterTarget;
    static readonly Dictionary<object,Card> sources = new Dictionary<object,Card>();
    static int hoverCell;
    internal static void InstallCompatibility(Harmony harmony) {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies()) {
            var info=asm.GetType("BetterInfoCards.InfoCard",false);
            if (info==null) continue;
            var intercept=asm.GetType("BetterInfoCards.InterceptHoverDrawer");
            if (intercept==null) continue;
            intercepted=AccessTools.Field(intercept,"<IsInterceptMode>k__BackingField");
            activeCard=AccessTools.Field(intercept,"curInfoCard");
            betterDrawer=AccessTools.Field(intercept,"drawerInstance");
            betterTarget=AccessTools.Field(info,"selectable");
            var draw=AccessTools.Method(info,"Draw");
            if (draw==null || betterTarget==null || betterDrawer==null || activeCard==null || intercepted==null) {
                Debug.LogWarning("[PinHover] Unsupported Better Info Cards version");
                return;
            }
            harmony.Patch(draw,postfix:new HarmonyMethod(typeof(Cards),"AfterBetterDraw"));
            Debug.Log("[PinHover] Better Info Cards compatibility enabled");
            return;
        }
    }
    // Better Info Cards collects the original bars and then draws them in a new order.
    static void AfterBetterDraw(object __instance) {
        if ((pinned && !refreshing) || frame!=Time.frameCount) return;
        var drawer=(HoverTextDrawer)betterDrawer.GetValue(null);
        if (drawer==null) return;
        Card card;
        if (!sources.TryGetValue(__instance,out card)) card=new Card {cell=hoverCell};
        var target=(KSelectable)betterTarget.GetValue(__instance);
        if (!card.terrain && target) card.target=target;
        AddBar(drawer,card);
    }
    static void AddBar(HoverTextDrawer drawer,Card card) {
        pool=bars.GetValue(drawer);
        card.index=(int)count.Invoke(pool,null)-1;
        if (card.index>=0) cards.Add(card);
    }
    static bool pinned, eatLeft, captureClick, dismissed;
    static Vector2 dismissedAt;
    static int frame = -10, world;
    static float last = -1f;
    static Vector2 lastPoint;
    static int rightFrame=-1, leftFrame=-1;
    static bool Ready() {
        return SelectTool.Instance != null && PlayerController.Instance != null &&
            (PlayerController.Instance.IsUsingDefaultTool() || PlayerController.Instance.ActiveTool == SelectTool.Instance) &&
            ClusterManager.Instance != null && HoverTextScreen.Instance != null;
    }
    // Project a one-tile reference into the UI plane. All pooled widgets share this root.
    static RectTransform root, plane;
    static Canvas canvas;
    static Vector3 anchor, initialScale, initialPosition;
    static Vector2 initialPivotOffset, initialAnchored;
    static float initialTile;
    static Vector3 layoutCursor;

    static bool refreshing;
    static readonly List<KSelectable> liveHits=new List<KSelectable>();
    static SelectToolHoverTextCard renderer;

    static bool Project(Camera camera, out Vector2 point, out float tile) {
        Camera ui=canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 next;
        tile=0;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(plane,
                camera.WorldToScreenPoint(anchor),ui,out point) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(plane,
                camera.WorldToScreenPoint(anchor+Vector3.right),ui,out next)) return false;
        tile=Vector2.Distance(point,next);
        return tile>0.0001f;
    }
    static void AttachToMap(Vector2 cursor) {
        Detach();
        layoutCursor=cursor;
        var camera=Camera.main;
        var screen=HoverTextScreen.Instance.transform as RectTransform;
        if (!camera || !screen) return;
        plane=screen.parent as RectTransform;
        canvas=screen.GetComponentInParent<Canvas>();
        if (!plane || !canvas) return;
        canvas=canvas.rootCanvas;
        anchor=camera.ScreenToWorldPoint(new Vector3(cursor.x,cursor.y,-camera.transform.position.z));
        Vector2 point;
        if (!Project(camera,out point,out initialTile)) return;
        root=screen;
        initialScale=root.localScale;
        initialAnchored=root.anchoredPosition;
        initialPosition=root.localPosition;
        initialPivotOffset=(Vector2)initialPosition-point;
        Canvas.preWillRenderCanvases+=FollowMap;
    }
    static void FollowMap() {
        var camera=Camera.main;
        if (!pinned || !root || !plane || !canvas || !camera) return;
        Vector2 point;
        float tile;
        if (!Project(camera,out point,out tile)) return;
        float ratio=tile/initialTile;
        Vector2 pivot=point+initialPivotOffset*ratio;
        root.localScale=new Vector3(initialScale.x*ratio,initialScale.y*ratio,initialScale.z);
        root.localPosition=new Vector3(pivot.x,pivot.y,initialPosition.z);
        SyncHover();
    }
    static void Detach() {
        visibleBars.Clear();
        if (hoverFrame) {
            hoverFrame.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(hoverFrame.gameObject);
            hoverFrame=null;
        }
        liveHits.Clear();
        extensions.Clear();
        fullWidths.Clear();
        Canvas.preWillRenderCanvases-=FollowMap;
        if (root) {
            root.localScale=initialScale;
            root.anchoredPosition=initialAnchored;
        }
        root=plane=null;
        canvas=null;
    }
    static void Reset() {
        renderer=null;
        press.Cancel();
        Detach();
        pinned = eatLeft = captureClick = dismissed = false;
        frame = -10;
        last = -1f;
        pool = null;
        cards.Clear();
        sources.Clear();
    }
    static bool Prefix(SelectToolHoverTextCard __instance) {
        if (!refreshing) {
            if (pinned && (!Ready() || world != ClusterManager.Instance.activeWorldId)) Reset();
            Poll();
            if (pinned) return false;
            renderer=__instance;
        }
        cards.Clear();
        sources.Clear();
        frame = Time.frameCount;
        return true;
    }

    // Query the original world position, then draw in the original UI coordinates.
    // The parent transform already handles camera movement and zoom.
    [HarmonyPatch(typeof(HoverTextScreen),"BeginDrawing")]
    static class LayoutOrigin {
        static void Prefix() {
            if (refreshing) KInputManager.lockedMousePos=layoutCursor;
        }
    }

    [HarmonyPatch(typeof(HoverTextScreen),"Update")]
    static class LiveRefresh {
        static void Postfix(HoverTextScreen __instance) {
            if (!pinned || refreshing || !root || !renderer || __instance!=HoverTextScreen.Instance ||
                frame==Time.frameCount || !Ready() || world!=ClusterManager.Instance.activeWorldId) return;
            var camera=Camera.main;
            if (!camera || !Grid.IsValidCell(Grid.PosToCell(anchor))) return;
            bool locked=KInputManager.isMousePosLocked;
            Vector3 saved=KInputManager.lockedMousePos;
            try {
                refreshing=true;
                KInputManager.lockedMousePos=camera.WorldToScreenPoint(anchor);
                KInputManager.isMousePosLocked=true;
                liveHits.Clear();
                SelectTool.Instance.GetSelectablesUnderCursor(liveHits);
                renderer.UpdateHoverElements(liveHits);
            } finally {
                KInputManager.lockedMousePos=saved;
                KInputManager.isMousePosLocked=locked;
                refreshing=false;
            }
            if (!pinned) return;
            MapExtensions();
            outlined=-2;
            SyncBorder();
        }
    }

    // Bind the actual drawn background to the loop's object, skipping warning bars.
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
        LocalBuilder selectable = null;
        int phase = 0;
        foreach (var ins in instructions) {
            yield return ins;
            var local = ins.operand as LocalBuilder;
            if (local != null && local.LocalType == typeof(KSelectable) && ins.opcode == OpCodes.Stloc_S)
                selectable = local;
            var method = ins.operand as MethodInfo;
            if (method == null) continue;
            if (method.Name == "GetUnitFormattedName" && selectable != null) phase = 1;
            if (method.Name != "EndShadowBar" || phase < 1 || phase > 2) continue;
            yield return new CodeInstruction(OpCodes.Ldloc_1);
            yield return new CodeInstruction(OpCodes.Ldloc_0);
            yield return phase == 1 ? new CodeInstruction(OpCodes.Ldloc, selectable) : new CodeInstruction(OpCodes.Ldnull);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Cards), "Record"));
            phase++;
        }
        if (phase != 3) Debug.LogWarning("[PinHover] Unrecognized hover layout");
    }
    static void Record(HoverTextDrawer drawer, int cell, KSelectable target) {
        hoverCell=cell;
        Card card=new Card {cell=cell, target=target, terrain=ReferenceEquals(target,null)};
        if (intercepted!=null && activeCard!=null && (bool)intercepted.GetValue(null)) {
            var key=activeCard.GetValue(null);
            if (key!=null) sources[key]=card;
            return;
        }
        AddBar(drawer,card);
    }
    // A negative result distinguishes empty map (-1) from a non-selectable notice (-2).
    static int HitCard(Vector2 point) {
        for (int i=visibleBars.Count-1;i>=0;i--) {
            Image image=visibleBars[i];
            if (!image || !image.isActiveAndEnabled || !image.canvas) continue;
            Canvas ui=image.canvas.rootCanvas;
            Camera camera=ui.renderMode==RenderMode.ScreenSpaceOverlay ? null : ui.worldCamera;
            if (!RectTransformUtility.RectangleContainsScreenPoint(image.rectTransform,point,camera)) continue;
            int owner;
            if (!extensions.TryGetValue(i,out owner)) owner=i;
            for (int j=cards.Count-1;j>=0;j--)
                if (cards[j].index==owner) return j;
            return -2;
        }
        return -1;
    }

    static RectTransform hoverFrame;
    static void AddEdge(float x,float y,float endX,float endY,float w,float h) {
        var edge=new GameObject("Edge",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
        edge.layer=hoverFrame.gameObject.layer;
        var image=edge.GetComponent<Image>();
        image.raycastTarget=false;
        image.color=Color.white;
        var t=image.rectTransform;
        t.SetParent(hoverFrame,false);
        t.anchorMin=new Vector2(x,y);
        t.anchorMax=new Vector2(endX,endY);
        t.sizeDelta=new Vector2(w,h);
        t.anchoredPosition=Vector2.zero;
    }
    static void SyncHover() {
        int hit=Application.isFocused ? HitCard(KInputManager.GetMousePos()) : -1;
        if (hit<0 || cards[hit].index==outlined ||
            (!cards[hit].terrain && !cards[hit].target)) {
            if (hoverFrame && hoverFrame.gameObject.activeSelf) hoverFrame.gameObject.SetActive(false);
            return;
        }
        int index=cards[hit].index;
        var bar=visibleBars[index].rectTransform;
        if (!hoverFrame) {
            var obj=new GameObject("PinHover.WhiteFrame",typeof(RectTransform));
            obj.layer=bar.gameObject.layer;
            hoverFrame=(RectTransform)obj.transform;
            hoverFrame.SetParent(bar.parent,false);
            AddEdge(0,0,1,0,0,1.5f);
            AddEdge(0,1,1,1,0,1.5f);
            AddEdge(0,0,0,1,1.5f,0);
            AddEdge(1,0,1,1,1.5f,0);
        }
        if (!hoverFrame.gameObject.activeSelf) hoverFrame.gameObject.SetActive(true);
        hoverFrame.SetAsLastSibling();
        hoverFrame.anchorMin=bar.anchorMin;
        hoverFrame.anchorMax=bar.anchorMax;
        hoverFrame.pivot=bar.pivot;
        Vector2 size=bar.sizeDelta;
        float width;
        if (fullWidths.TryGetValue(index,out width)) size.x=width;
        hoverFrame.sizeDelta=size;
        hoverFrame.anchoredPosition=bar.anchoredPosition;
    }
    static bool Click(Vector2 point) {
        int mapped=HitCard(point);
        if (mapped<0) return mapped==-2;
        Card c=cards[mapped];
        KSelectable target = c.target;
        Debug.Log("[PinHover] bar="+c.index+" object="+(target ? target.name : (c.terrain ? "cell" : "notice")));
        var tool = SelectTool.Instance;
        if (c.terrain) {
            if (!Grid.IsValidCell(c.cell) || !Grid.IsVisible(c.cell)) return true;
            var a = (CellSelectionObject)AccessTools.Field(typeof(CellSelectionObject),"selectionObjectA").GetValue(null);
            var b = (CellSelectionObject)AccessTools.Field(typeof(CellSelectionObject),"selectionObjectB").GetValue(null);
            var proxy = a && a.Selectable != tool.selected ? a : b;
            if (!proxy) return true;
            AccessTools.Field(typeof(CellSelectionObject),"mouseCell").SetValue(proxy,c.cell);
            proxy.transform.position = Grid.CellToPos(c.cell,0,0,0) + new Vector3(.5f,.5f,0);
            target = proxy.Selectable;
        }
        if (target && target.gameObject.activeInHierarchy) {
            selectedCell.SetValue(tool,c.cell);
            tool.Select(target,false);
            if (pinned && Ready()) SyncBorder();
        }
        return true;
    }
    [HarmonyPatch(typeof(HoverTextDrawer),"SetEnabled")]
    static class Visibility {
        static void Prefix(ref bool __0) {
            if (pinned) {
                if (!Ready() || world != ClusterManager.Instance.activeWorldId ||
                    (ManagementMenu.Instance && ManagementMenu.Instance.IsFullscreenUIActive())) {
                    Reset();
                    return;
                }
                SyncBorder();
                __0 = true;
            } else if (dismissed) {
                if (((Vector2)KInputManager.GetMousePos()-dismissedAt).sqrMagnitude > 4f)
                    dismissed=false;
                else __0=false;
            }
        }
    }
    internal sealed class RightPress {
        float x,y,start;
        public bool Active { get; private set; }
        bool dragged;
        public void Begin(float px,float py,float now) {
            x=px; y=py; start=now; dragged=false; Active=true;
        }
        public void Move(float px,float py) {
            float dx=px-x, dy=py-y;
            if (dx*dx+dy*dy>36f) dragged=true;
        }
        public bool Release(float px,float py,float now) {
            Move(px,py);
            bool click=Active && !dragged && now-start<=.30f;
            Cancel();
            return click;
        }
        public void Cancel() { Active=false; }
    }
    static readonly RightPress press=new RightPress();
    static int protectDetailsFrame=-1;
    static void PollRight(int tick) {
        bool down=Input.GetMouseButtonDown(1) && rightFrame!=tick;
        if (!down && !press.Active) return;
        Vector2 point=Input.mousePosition;
        float now=Time.realtimeSinceStartup;
        if (down) {
            rightFrame=tick;
            captureClick=false;
            if (!Ready()) { last=-1f; press.Cancel(); return; }
            press.Begin(point.x,point.y,now);
            captureClick=pinned || (!dismissed && now-last<=.50f &&
                (point-lastPoint).sqrMagnitude<=625f && tick-frame<=5 &&
                !(ManagementMenu.Instance && ManagementMenu.Instance.IsFullscreenUIActive()));
        }
        press.Move(point.x,point.y);
        if (!Input.GetMouseButtonUp(1)) {
            if (!Input.GetMouseButton(1) || !Application.isFocused) {
                press.Cancel();
                last=-1f;
            }
            return;
        }
        if (captureClick) protectDetailsFrame=tick;
        if (!press.Release(point.x,point.y,now) || !Ready() || !Application.isFocused ||
            PlayerController.Instance.IsDragging()) {
            last=-1f;
            return;
        }
        if (!captureClick) {
            last=now;
            lastPoint=point;
            return;
        }
        last=-1f;
        if (pinned) {
            Detach();
            pinned=false;
            dismissed=true;
            dismissedAt=point;
        } else {
            world=ClusterManager.Instance.activeWorldId;
            pinned=true;
            AttachToMap(point);
            MapExtensions();
            outlined=-2;
            Debug.Log("[PinHover] pinned "+cards.Count+" cards, joined "+extensions.Count+" extensions");
        }
    }
    static void Poll() {
        int tick=Time.frameCount;
        PollRight(tick);
        if (Input.GetMouseButtonDown(0) && leftFrame!=tick) {
            leftFrame=tick;
            last=-1f;
            eatLeft=pinned && Ready() && Click(KInputManager.GetMousePos());
            if (pinned) Debug.Log("[PinHover] card hit="+eatLeft);
        }
    }

    // Read physical clicks before the game dispatches them to UI and tools.
    [HarmonyPatch(typeof(KInputController),"Dispatch")]
    static class InputPatch {
        static void Prefix(KInputController __instance, List<KInputEvent> ___mEvents) {
            if (__instance.IsGamepad) return;
            Poll();
            // Right-button events must reach both PlayerController and CameraController.
            if (!eatLeft) return;
            for (int i=0;i<___mEvents.Count;i++) {
                var e=___mEvents[i] as KButtonEvent;
                if (e==null || !e.IsAction(Action.MouseLeft) || e.IsAction(Action.MouseRight)) continue;
                ___mEvents.RemoveAt(i--);
                if (e.Type==InputEventType.KeyUp) { eatLeft=false; break; }
            }
        }
    }

    // Suppress only the panel's deselection on the release used by PinHover.
    [HarmonyPatch(typeof(DetailsScreen),"OnKeyUp")]
    static class KeepDetails {
        static bool Prefix(KButtonEvent __0) {
            return protectDetailsFrame!=Time.frameCount || !__0.IsAction(Action.MouseRight);
        }
    }
    [HarmonyPatch(typeof(SelectTool),"OnLeftClickDown")]
    static class BlockMap {
        static bool Prefix() { return !pinned || !eatLeft || leftFrame!=Time.frameCount; }
    }
    [HarmonyPatch(typeof(SelectTool),"OnDeactivateTool")]
    static class Leave { static void Prefix() { Reset(); } }
    [HarmonyPatch(typeof(HoverTextScreen),"OnCleanUp")]
    static class Cleanup { static void Prefix() { Reset(); } }
}
}






