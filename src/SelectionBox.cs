using Comfort.Common;
using EFT.UI;
using EFT.UI.Chat;
using EFT.UI.DragAndDrop;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiSelect;

/// <summary>Draws the selection rectangle. Selecting is possible only while a screen with this component is open.</summary>
public class SelectionBox(IntPtr ptr) : MonoBehaviour(ptr)
{
    private static SelectionBox? _current;

    private GraphicRaycaster _screen = null!;
    private GraphicRaycaster _overlay = null!;
    private Vector2 _start;
    private bool _drawing;
    private List<string> _kept = [];

    /// <summary>A supported screen is open.</summary>
    public static bool Open => _current != null;

    public static bool Active => Open && Settings.MultiSelect.Value;

    public static bool Trading { get; private set; }

    public static bool ShiftOnly => Held(KeyCode.LeftShift, KeyCode.RightShift) && !Held(KeyCode.LeftControl, KeyCode.RightControl) && !Held(KeyCode.LeftAlt, KeyCode.RightAlt);

    public static bool CtrlOnly => Held(KeyCode.LeftControl, KeyCode.RightControl) && !Held(KeyCode.LeftShift, KeyCode.RightShift) && !Held(KeyCode.LeftAlt, KeyCode.RightAlt);

    private static bool Held(KeyCode left, KeyCode right) => Input.GetKey(left) || Input.GetKey(right);

    public void OnEnable()
    {
        _current = this;
        Trading = GetComponent<TraderDealScreen>() != null;
    }

    public void OnDisable()
    {
        _drawing = false;
        if (_current == this) _current = null;
        GroupUnload.Stop();
        Selection.Clear();
    }

    public void Start()
    {
        _screen = GetComponentInParent<GraphicRaycaster>();
        _overlay = Singleton<PreloaderUI>.Instance.transform.GetChild(0).GetComponent<GraphicRaycaster>();
    }

    public void Update()
    {
        GroupUnload.Update();
        if (!Active)
        {
            _drawing = false;
            return;
        }

        Vector2 mouse = Input.mousePosition;
        if (Input.GetMouseButtonDown(0) && ItemUiContext.Instance.CurrentItemContext == null && !IsClickable(mouse))
        {
            _start = mouse;
            _drawing = true;
            if (!ShiftOnly) Selection.Clear();
            _kept = Selection.Ids;
        }

        if (!Input.GetMouseButton(0)) _drawing = false;
        if (!_drawing || (mouse - _start).magnitude < 5f) return;

        var box = Rect.MinMaxRect(Mathf.Min(_start.x, mouse.x), Mathf.Min(_start.y, mouse.y), Mathf.Max(_start.x, mouse.x), Mathf.Max(_start.y, mouse.y));
        foreach (var view in transform.root.GetComponentsInChildren<GridItemView>().Concat(Singleton<PreloaderUI>.Instance.GetComponentsInChildren<GridItemView>()))
        {
            if (view.Item == null) continue;
            var transform = view.GetComponent<RectTransform>();
            Vector2 scale = transform.lossyScale;
            var rect = new Rect((Vector2)transform.position + transform.rect.position * scale, transform.rect.size * scale);

            if (!box.Overlaps(rect))
            {
                if (!_kept.Contains(view.Item.Id)) Selection.Remove(view.Item.Id);
            }
            else if (!Selection.Contains(view.Item) && Selection.CanSelect(view) && IsVisible(rect, transform))
            {
                Selection.Add(view);
            }
        }
    }

    public void OnGUI()
    {
        Vector2 mouse = Input.mousePosition;
        if (_drawing)
        {
            // GUI has its origin at the top left
            var area = new Rect(Mathf.Min(_start.x, mouse.x), Screen.height - Mathf.Max(_start.y, mouse.y), Mathf.Abs(mouse.x - _start.x), Mathf.Abs(mouse.y - _start.y));
            GUI.DrawTexture(new Rect(area.x, area.y, area.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(area.x, area.yMax, area.width, 1), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(area.x, area.y, 1, area.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(area.xMax, area.y, 1, area.height), Texture2D.whiteTexture);
        }

        var dragged = ItemUiContext.Instance._dragItemContext;
        if (dragged != null && Selection.IsGroup(dragged.Item))
        {
            GUI.Label(new Rect(mouse.x + 20, Screen.height - mouse.y - 40, 100, 40), $"<size=28><b>{Selection.Count}</b></size>");
        }
    }

    private static GameObject? Hit(GraphicRaycaster raycaster, Vector2 at)
    {
        var results = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
        raycaster.Raycast(new PointerEventData(EventSystem.current) { position = at }, results);
        return results.Count > 0 ? results[0].gameObject : null;
    }

    private bool IsClickable(Vector2 mouse)
    {
        var target = Hit(_overlay, mouse) ?? Hit(_screen, mouse);
        if (target == null) return false;

        // Same exceptions as UI Fixes: ScrollRectNoDrag does not drag, "Inner" is a stray trigger of the inspect window,
        // and windows take clicks only to get the focus.
        return target.GetComponentsInParent<MonoBehaviour>().Any(c =>
            c is ChatScreen or TextMeshProUGUI
            || c.name == "Search Icon"
            || (c is IDragHandler or IBeginDragHandler && c is not ScrollRectNoDrag && c.name != "Inner" && !IsWindow(c))
            || (c is IPointerClickHandler or IPointerDownHandler or IPointerUpHandler && !IsWindow(c)));
    }

    private static bool IsWindow(MonoBehaviour component)
    {
        for (var type = component.GetType(); type != null; type = type.BaseType)
        {
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Window<>)) return true;
        }
        return false;
    }

    /// <summary>False if a window covers one of the corners.</summary>
    private bool IsVisible(Rect rect, Transform view)
    {
        var (dx, dy) = (rect.width * 0.1f, rect.height * 0.1f);
        Vector2[] corners = [new(rect.xMin + dx, rect.yMin + dy), new(rect.xMin + dx, rect.yMax - dy), new(rect.xMax - dx, rect.yMin + dy), new(rect.xMax - dx, rect.yMax - dy)];
        return corners.All(corner =>
        {
            var top = Hit(_overlay, corner) ?? Hit(_screen, corner);
            return top == null || top.transform.IsChildOf(view);
        });
    }
}
