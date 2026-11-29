using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// 此宿主模拟Unity界面对象；正式模板另行针对游戏DLL编译。
namespace HarmonyLib
{
    public class Harmony { public Harmony(string id) { } public void Patch(MethodInfo m, HarmonyMethod prefix = null, HarmonyMethod postfix = null) { } }
    public class HarmonyMethod { public int priority; public HarmonyMethod(Type t, string method) { } }
    public static class Priority { public const int Last = 0; }
    public static class AccessTools
    {
        public static FieldInfo Field(Type t, string name) { return t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static); }
        public static MethodInfo Method(Type t, string name) { return t.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static); }
    }
}
namespace UnityEngine
{
    public class Object
    {
        public string name;
        public static T Instantiate<T>(T original, Transform parent) where T : global::UI.UIStoryProgressIconSlot, new()
        {
            T copy = new T(); copy.transform.parent = parent; parent.slots.Add(copy); return copy;
        }
    }
    public class Transform
    {
        public Transform parent;
        public Vector3 localPosition;
        public Vector3 position { get { return parent == null ? localPosition : parent.position + localPosition; } }
        public Vector3 InverseTransformPoint(Vector3 point) { return new Vector3(point.x - position.x, point.y - position.y, point.z - position.z); }
        public Vector3 TransformPoint(Vector3 point) { return position + point; }
        public List<global::UI.UIStoryProgressIconSlot> slots = new List<global::UI.UIStoryProgressIconSlot>();
        public T[] GetComponentsInChildren<T>(bool inactive) { return slots.Cast<T>().ToArray(); }
    }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
    }
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static implicit operator Vector3(Vector2 v) { return new Vector3(v.x, v.y, 0); }
    }
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; }
        public Vector2 center { get { return new Vector2(x + width / 2, y + height / 2); } }
    }
    public class RectTransform : Transform
    {
        public Rect rect = new Rect(-128, -128, 256, 256);
        public void GetWorldCorners(Vector3[] corners)
        {
            corners[0] = TransformPoint(new Vector3(rect.x, rect.y, 0));
            corners[1] = TransformPoint(new Vector3(rect.x, rect.y + rect.height, 0));
            corners[2] = TransformPoint(new Vector3(rect.x + rect.width, rect.y + rect.height, 0));
            corners[3] = TransformPoint(new Vector3(rect.x + rect.width, rect.y, 0));
        }
    }
    public class Texture2D
    {
        public int width, height;
        public Texture2D(int w, int h) { width = w; height = h; }
        public bool LoadImage(byte[] bytes) { width = 512; height = 256; return bytes.Length > 0; }
    }
    public class Sprite { public float ppu; public static Sprite Create(Texture2D t, Rect r, Vector2 v, float ppu) { return new Sprite { ppu = ppu }; } }
    public class GameObject { public bool activeInHierarchy = true; }
    public static class Debug { public static void Log(string message) { } }
    public static class Mathf { public static float Abs(float n) { return Math.Abs(n); } }
}
namespace UnityEngine.UI
{
    public class Button
    {
        public bool interactable = true;
        public UnityEngine.GameObject gameObject = new UnityEngine.GameObject();
        public UnityEngine.Transform transform = new UnityEngine.RectTransform();
        public global::UI.UIStoryProgressIconSlot owner;
        public T GetComponentInParent<T>() where T : class { return owner as T; }
    }
    public class Toggle
    {
        public bool isOn;
        public int callbackCount;
        public void SetIsOnWithoutNotify(bool value) { isOn = value; }
    }
}
public class ModInitializer { public virtual void OnInitializeMod() { } }
public class Singleton<T> where T : new() { public static T Instance = new T(); }
public class LorId { public int id; public string packageId; public LorId(string p, int i) { packageId = p; id = i; } public override string ToString() { return packageId + ":" + id; } }
public enum StoryState { FirstOpen, Open, Clear, Close }
public enum StageCombineType { BookRecipe, BookValue }
public class StageInvitationInfo { public StageCombineType combine; public int bookNum; public float bookValue; public List<LorId> needsBooks = new List<LorId>(); }
public class StageClassInfo
{
    public LorId id;
    public string storyType;
    public int chapter = 1;
    public StoryState currentState = StoryState.Open;
    public StageInvitationInfo invitationInfo = new StageInvitationInfo();
}
public class StageClassInfoList
{
    public Dictionary<string, List<StageClassInfo>> data = new Dictionary<string, List<StageClassInfo>>();
    public Dictionary<string, List<StageClassInfo>> GetAllWorkshopData() { return data; }
    public List<StageClassInfo> matches = new List<StageClassInfo>();
    public List<StageClassInfo> GetWorkshopDataFromBooks(List<LorId> books) { return matches; }
}
public class LibraryModel { public static LibraryModel Instance = new LibraryModel(); public int GetChapter() { return 7; } }
namespace UI
{
    public enum InvitationApply_State { Normal, Fixed }
    public enum UIStoryLine { Rats, Workshop }
    public class UIIconManager { public class IconSet { public UnityEngine.Sprite icon, iconGlow; } }
    public class UISpriteDataManager { public UIIconManager.IconSet GetStoryIcon(string story) { return null; } }
    public class UIStoryProgressIconSlot : UnityEngine.Object
    {
        public UnityEngine.Transform transform = new UnityEngine.Transform();
        public UIStoryLine currentStory;
        public List<StageClassInfo> _storyData;
        private List<UnityEngine.GameObject> connectLineList = new List<UnityEngine.GameObject>();
        public UIStoryProgressPanel panel;
        public bool active;
        public UIIconManager.IconSet icon;
        public void ClickMainIcon() { panel.currentSlot = panel.currentSlot == this ? null : this; }
        public void OnPointerClickLevelIcon(int index) { }
        public void Initialized(UIStoryProgressPanel panel) { this.panel = panel; }
        public void SetSlotData(List<StageClassInfo> stages) { if (panel == null) throw new Exception("Missing panel initialization"); _storyData = stages; }
        private void SetIcon(UIIconManager.IconSet data) { icon = data; }
        public void SetActiveStory(bool on) { active = on; }
    }
    public class UIStoryProgressPanel
    {
        private List<UIStoryProgressIconSlot> iconList = new List<UIStoryProgressIconSlot>();
        public UnityEngine.Transform parent = new UnityEngine.Transform();
        public List<UnityEngine.UI.Button> buttons = new List<UnityEngine.UI.Button>();
        public bool isActiveAndEnabled = true;
        public UIStoryProgressIconSlot currentSlot;
        private List<IEnumerator> routines = new List<IEnumerator>();
        public object StartCoroutine(IEnumerator routine) { routine.MoveNext(); routines.Add(routine); return routine; }
        public void RunDeferred() { foreach (var routine in routines.ToArray()) routine.MoveNext(); routines.Clear(); }
        public UIStoryProgressPanel()
        {
            var original = new UIStoryProgressIconSlot(); original.transform.parent = parent;
            original.transform.localPosition = new UnityEngine.Vector3(-950, 5556, 0);
            parent.slots.Add(original); iconList.Add(original);
        }
        public void SetStoryLine() { }
        public T[] GetComponentsInChildren<T>(bool inactive)
        {
            return typeof(T) == typeof(UnityEngine.UI.Button) ? buttons.Cast<T>().ToArray() : parent.slots.Cast<T>().ToArray();
        }
    }
    public class UIInvitationRightMainPanel
    {
        private UIInvitationPanel invPanel;
        public UIInvitationRightMainPanel(UIInvitationPanel panel) { invPanel = panel; }
        private UnityEngine.UI.Toggle _workshopInvitationToggle = new UnityEngine.UI.Toggle();
        public UnityEngine.UI.Toggle Toggle { get { return _workshopInvitationToggle; } }
        public InvitationApply_State state;
        public StageClassInfo lowerStage;
        public UIInvitationRightCustomPanel CustomInvPanel = new UIInvitationRightCustomPanel();
        public void SetInvBookApplyState(InvitationApply_State value) { state = value; }
        public List<LorId> GetAppliedBookModel() { return new List<LorId>(); }
        public StageClassInfo GetBookRecipe() { return null; }
        public void SetUpdatePanel() { }
        public void SetLowerIconData(StageClassInfo stage) { lowerStage = stage; }
    }
    public class UIInvitationRightCustomPanel { public void Close() { } }
    public class UIInvitationPanel
    {
        public UIInvitationRightMainPanel InvRightMainPanel;
        public UIInvitationPanel() { InvRightMainPanel = new UIInvitationRightMainPanel(this); }
        private UIStoryProgressIconSlot currentSelectedStorySlot;
        private int currentStoryidx;
        private InvitationApply_State _currentApplyState;
        public List<LorId> required;
        public void SetApplyState(UIStoryProgressIconSlot storySlot, int idx) { currentSelectedStorySlot = storySlot; currentStoryidx = idx; _currentApplyState = InvitationApply_State.Fixed; required = storySlot._storyData[idx].invitationInfo.needsBooks; }
    }
}
public static class StoryLineRuntimeHarness
{
    private static int passed;
    private static Type Support = typeof(RegressionStory.CustomStoryLineSupport);
    private static object Call(string method, params object[] args) { return Support.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args); }
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); passed++; Console.WriteLine("PASS: " + message); }
    public static int Main()
    {
        try
        {
            RegressionStory.CustomStoryLineSupport.Initialize();
            var index = Singleton<StageClassInfoList>.Instance;
            index.data["OtherMod"] = new List<StageClassInfo> { new StageClassInfo { id = new LorId("OtherMod", 1), storyType = "AuditStory" } };
            for (int count = 1; count <= 3; count++)
            {
                var list = Enumerable.Range(1, count).Reverse().Select(i => new StageClassInfo { id = new LorId("RegressionMod", i), storyType = "AuditStory",
                    invitationInfo = new StageInvitationInfo { needsBooks = Enumerable.Repeat(new LorId("", 31), i).ToList() } }).ToList();
                list.Add(new StageClassInfo { id = new LorId("RegressionMod", 999), storyType = "OtherStory" });
                index.data["RegressionMod"] = list;
                var panel = new UI.UIStoryProgressPanel();
                Call("SetStoryLine", panel);
                Check(panel.parent.slots.Count == 2, "Create one custom slot for " + count + " receptions");
                var slot = panel.parent.slots[1];
                Check(slot.panel == panel && slot.currentStory == UI.UIStoryLine.Workshop && slot._storyData.Count == count, "Initialize native slot and filter package/story for " + count + " nodes");
                Check(slot._storyData[0].id.id == 1 && slot._storyData[count - 1].id.id == count, "Sort native reception levels by ID for " + count + " nodes");
                Check(slot.transform.localPosition.x == -1150 && slot.transform.localPosition.y == 5556, "Avoid occupied position without changing the requested row");
                Check(slot.icon.icon.ppu == 200, "Normalize arbitrary image size to the native 256-unit sprite");
                Call("SetStoryLine", panel);
                Check(panel.parent.slots.Count == 2, "Repeated map rebuild reuses the existing slot");
                for (int i = 0; i < count; i++)
                {
                    var invitation = new UI.UIInvitationPanel();
                    Call("SetApplyState", invitation, slot, i);
                    invitation.SetApplyState(slot, i);
                    Check(invitation.InvRightMainPanel.Toggle.isOn && invitation.InvRightMainPanel.Toggle.callbackCount == 0 && invitation.required.Count == i + 1,
                        "Level " + (i + 1) + " selects mod invitation silently and passes its own recipe to native UI");
                    var selected = slot._storyData[i];
                    index.matches = new List<StageClassInfo>();
                    object[] recipeArgs = { invitation.InvRightMainPanel, null };
                    Call("GetBookRecipe", recipeArgs);
                    Check(recipeArgs[1] == null, "Insufficient or mismatched books cannot launch the selected reception");
                    index.matches.Add(selected);
                    Call("GetBookRecipe", recipeArgs);
                    Check(recipeArgs[1] == selected, "Matching books resolve the clicked reception rather than another mod");
                    selected.invitationInfo.combine = StageCombineType.BookValue;
                    Call("AfterApplyState", invitation); Call("AfterUpdatePanel", invitation.InvRightMainPanel);
                    Check(invitation.InvRightMainPanel.state == UI.InvitationApply_State.Normal && invitation.InvRightMainPanel.lowerStage == selected,
                        "Book-value invitations retain editable book slots and the selected receiver");
                }
            }
            var unrelated = new UI.UIStoryProgressIconSlot();
            var vanilla = new UI.UIInvitationPanel(); Call("SetApplyState", vanilla, unrelated, 0);
            Check(!vanilla.InvRightMainPanel.Toggle.isOn, "Unrelated native and third-party slots remain untouched");
            var crossParent = new UI.UIStoryProgressPanel();
            crossParent.parent.slots[0].transform.localPosition = new UnityEngine.Vector3(0, 250, 0);
            var foreign = new UI.UIStoryProgressIconSlot();
            foreign.transform.parent = new UnityEngine.Transform { localPosition = new UnityEngine.Vector3(1000, 0, 0) };
            foreign.transform.localPosition = new UnityEngine.Vector3(-1950, 5556, 0);
            crossParent.parent.slots.Add(foreign);
            Call("SetStoryLine", crossParent);
            Check(crossParent.parent.slots.Last().transform.localPosition.x == -1150, "Collision detection compares different chapter containers in a common coordinate system");
            var assetButtonPanel = new UI.UIStoryProgressPanel();
            var nativeNeighbor = new UI.UIStoryProgressIconSlot(); nativeNeighbor.transform.parent = assetButtonPanel.parent;
            nativeNeighbor.transform.localPosition = new UnityEngine.Vector3(-650, 5556, 0); assetButtonPanel.parent.slots.Add(nativeNeighbor);
            var assetButton = new UnityEngine.UI.Button();
            assetButton.transform.localPosition = new UnityEngine.Vector3(-1150, 5706, 0);
            assetButtonPanel.buttons.Add(assetButton);
            Call("SetStoryLine", assetButtonPanel);
            Check(assetButtonPanel.parent.slots.Last().transform.localPosition.x == -1550,
                "An independent AssetBundle button at the ColdSun position is avoided after a standard slot blocks the requested position");
            var latePanel = new UI.UIStoryProgressPanel();
            var lateNeighbor = new UI.UIStoryProgressIconSlot(); lateNeighbor.transform.parent = latePanel.parent;
            lateNeighbor.transform.localPosition = new UnityEngine.Vector3(-650, 5556, 0); latePanel.parent.slots.Add(lateNeighbor);
            Call("SetStoryLine", latePanel);
            var lateSlot = latePanel.parent.slots.Last();
            Check(lateSlot.transform.localPosition.x == -1150, "The initial pass preserves normal standard-slot avoidance");
            var lateButton = new UnityEngine.UI.Button();
            lateButton.transform.localPosition = new UnityEngine.Vector3(-1150, 5706, 0);
            latePanel.buttons.Add(lateButton);
            latePanel.RunDeferred();
            Check(lateSlot.transform.localPosition.x == -1550, "The deferred pass detects a button registered after this mod's postfix");
            Call("SetStoryLine", latePanel); latePanel.RunDeferred();
            Check(latePanel.parent.slots.Last() == lateSlot && lateSlot.transform.localPosition.x == -1550, "Repeated deferred checks reuse the slot and do not drift");
            var openedPanel = new UI.UIStoryProgressPanel(); Call("SetStoryLine", openedPanel);
            var openedSlot = openedPanel.parent.slots.Last(); openedSlot.ClickMainIcon();
            openedPanel.buttons.Add(lateButton); openedPanel.RunDeferred();
            Check(openedSlot.transform.localPosition.x == -1150, "The deferred pass does not move a slot the player already opened");
            var ignoredButtonPanel = new UI.UIStoryProgressPanel();
            var hidden = new UnityEngine.UI.Button(); hidden.gameObject.activeInHierarchy = false;
            hidden.transform.localPosition = new UnityEngine.Vector3(-1150, 5701, 0); ignoredButtonPanel.buttons.Add(hidden);
            var ownButton = new UnityEngine.UI.Button { owner = ignoredButtonPanel.parent.slots[0] };
            ownButton.transform.localPosition = new UnityEngine.Vector3(-1150, 5701, 0); ignoredButtonPanel.buttons.Add(ownButton);
            Call("SetStoryLine", ignoredButtonPanel);
            Check(ignoredButtonPanel.parent.slots.Last().transform.localPosition.x == -1150, "Hidden buttons and native slot child buttons do not cause false collisions");
            index.data["RegressionMod"].Add(new StageClassInfo { id = new LorId("RegressionMod", 4), storyType = "AuditStory" });
            var overfull = new UI.UIStoryProgressPanel(); Call("SetStoryLine", overfull);
            Check(overfull.parent.slots.Count == 1, "Reject more than three receptions with a diagnostic instead of truncating them");
            Console.WriteLine("PASS: " + passed + " simulated runtime checks"); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
