using TMPro;
using UnityEngine;

public class VisitorBubbles : Service, IVisitorBubbles
{
    private class Bubble
    {
        public Transform Root;
        public TextMeshPro Text;
        public float HideTime;
    }

    [SerializeField] private Sprite _background;
    [SerializeField] private Sprite _star;
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private int _poolSize = 3;
    [SerializeField] private int _sortingOrder = 100;
    [SerializeField] private float _unit = 0.012f;
    [SerializeField] private Vector2 _backgroundSize = new Vector2(180f, 128f);
    [SerializeField] private Vector2 _backgroundCenter = new Vector2(54f, 64f);
    [SerializeField] private Vector2 _starCenter = new Vector2(10.4f, 73.1f);
    [SerializeField] private Vector2 _starSize = new Vector2(48f, 46f);
    [SerializeField] private Vector2 _textCenter = new Vector2(90.4f, 73.1f);
    [SerializeField] private Vector2 _textSize = new Vector2(86f, 60f);
    [SerializeField] private float _fontSize = 54f;
    [SerializeField] private float _frontOffset = -3f;

    private Bubble[] _bubbles;
    private Camera _camera;
    private int _active;

    public override void DoRegistry() => ServiceLocator.Register<IVisitorBubbles>(this);

    protected override void Awake()
    {
        base.Awake();
        enabled = false;
        Build();
    }

    private void Start() => _camera = Camera.main;

    private void OnDestroy() => ServiceLocator.Unregister<IVisitorBubbles>(this);

    public void Show(Vector3 worldPosition, int amount, float duration)
    {
        Bubble bubble = Acquire();

        if (_camera == null) _camera = Camera.main;

        bubble.Root.SetPositionAndRotation(worldPosition, _camera != null ? _camera.transform.rotation : Quaternion.identity);
        bubble.Text.SetText("+{0}", amount);
        bubble.HideTime = Time.time + duration;

        if (!bubble.Root.gameObject.activeSelf)
        {
            bubble.Root.gameObject.SetActive(true);
            _active++;
        }

        enabled = true;
    }

    private void Update()
    {
        float now = Time.time;

        for (int i = 0; i < _bubbles.Length; i++)
        {
            Bubble bubble = _bubbles[i];

            if (!bubble.Root.gameObject.activeSelf || now < bubble.HideTime) continue;

            bubble.Root.gameObject.SetActive(false);
            _active--;
        }

        if (_active <= 0) enabled = false;
    }

    private Bubble Acquire()
    {
        Bubble oldest = _bubbles[0];

        for (int i = 0; i < _bubbles.Length; i++)
        {
            Bubble bubble = _bubbles[i];

            if (!bubble.Root.gameObject.activeSelf) return bubble;

            if (bubble.HideTime < oldest.HideTime) oldest = bubble;
        }

        return oldest;
    }

    private void Build()
    {
        _bubbles = new Bubble[Mathf.Max(1, _poolSize)];

        for (int i = 0; i < _bubbles.Length; i++)
        {
            _bubbles[i] = CreateBubble();
        }
    }

    private Bubble CreateBubble()
    {
        var root = new GameObject("VisitorBubble").transform;
        root.SetParent(transform, false);

        var background = CreateSprite("Background", root, _background, _backgroundCenter, 0f, _sortingOrder);
        background.drawMode = SpriteDrawMode.Sliced;
        background.size = _backgroundSize * 0.01f;
        background.transform.localScale = Vector3.one * (_unit / 0.01f);

        var star = CreateSprite("Star", root, _star, _starCenter, _frontOffset, _sortingOrder + 1);
        Vector2 starNative = star.sprite.rect.size;
        float fit = Mathf.Min(_starSize.x / starNative.x, _starSize.y / starNative.y);
        star.transform.localScale = Vector3.one * (fit * _unit / 0.01f);

        var textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshPro));
        var textTransform = (RectTransform)textObject.transform;
        textTransform.SetParent(root, false);
        textTransform.localPosition = new Vector3(_textCenter.x, _textCenter.y, _frontOffset) * _unit;
        textTransform.sizeDelta = _textSize * _unit;

        var text = textObject.GetComponent<TextMeshPro>();
        text.font = _font;
        text.fontSize = _fontSize * _unit * 10f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.GetComponent<MeshRenderer>().sortingOrder = _sortingOrder + 2;

        root.gameObject.SetActive(false);

        return new Bubble { Root = root, Text = text };
    }

    private SpriteRenderer CreateSprite(string name, Transform parent, Sprite sprite, Vector2 center, float z, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(center.x, center.y, z) * _unit;

        var renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;

        return renderer;
    }
}
