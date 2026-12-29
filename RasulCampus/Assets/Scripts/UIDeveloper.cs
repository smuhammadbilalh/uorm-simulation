using UnityEngine;
using UnityEngine.UIElements;

/// The developer's own picture and name, read from Assets/Resources/Developer. Nothing is credited while either is missing.
public static class DeveloperInfo
{
    public static Texture2D Photo { get; private set; }
    public static string Name { get; private set; } = "";
    /// Second line of the file: a role or a web address. May be empty.
    public static string Contact { get; private set; } = "";
    public static bool Ready => Photo && Name != "";
    /// Full address when the second line is one, otherwise empty.
    public static string Link => Contact.Contains(".") && Contact.Contains("/") && !Contact.Contains(" ") ? Contact.StartsWith("http") ? Contact : "https://www." + Contact.TrimEnd('/') + "/" : "";

    /// Parts of the picture, as shares of its size from the top left. The picture itself is never changed.
    public static readonly Rect HeadAndShoulders = new(.215f, .075f, .50f, .50f), WaistUp = new(.17f, .06f, .646f, .94f), Whole = new(0, 0, 1, 1);

    public static void Load()
    {
        Photo = Resources.Load<Texture2D>("Developer/photo"); var t = Resources.Load<TextAsset>("Developer/name"); var lines = t ? t.text.Split('\n') : new string[0];
        Name = lines.Length > 0 ? lines[0].Trim().Trim('\uFEFF') : ""; Contact = lines.Length > 1 ? lines[1].Trim() : "";
    }
}

/// The Vice Chancellor's picture, name, title and message, exactly as in Assets/Resources/ViceChancellor. Nothing is shown while a file is missing.
public static class ChancellorInfo
{
    public static Texture2D Photo { get; private set; }
    public static string Name { get; private set; } = "";
    public static string Title { get; private set; } = "";
    public static string Message { get; private set; } = "";
    public static bool Ready => Photo && Name != "" && Message != "";

    public static void Load()
    {
        Photo = Resources.Load<Texture2D>("ViceChancellor/photo"); var lines = Read("name").Split('\n');
        Name = lines[0].Trim(); Title = lines.Length > 1 ? lines[1].Trim() : ""; Message = Read("message");
    }
    static string Read(string file) { var t = Resources.Load<TextAsset>("ViceChancellor/" + file); return t ? t.text.Replace("\r", "").Trim('\uFEFF', '\n', ' ') : ""; }
}

/// Shows one part of a picture, filling the element without stretching it.
public class UIPhoto : VisualElement
{
    public UIPhoto(Texture2D picture, float width, float height, Rect part, float radius)
    {
        pickingMode = PickingMode.Ignore; AddToClassList("photo"); style.width = width; style.height = height; style.flexShrink = 0; style.overflow = Overflow.Hidden;
        style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = radius;
        float k = Mathf.Max(width / (part.width * picture.width), height / (part.height * picture.height));      // screen units per picture pixel
        var inner = Ui.Box(this); inner.style.position = Position.Absolute; inner.style.width = picture.width * k; inner.style.height = picture.height * k;
        inner.style.left = width / 2 - part.center.x * picture.width * k; inner.style.top = height / 2 - part.center.y * picture.height * k; inner.style.backgroundImage = picture;
    }
}
