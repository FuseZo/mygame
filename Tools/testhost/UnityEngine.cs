// UnityEngine เท่าที่โค้ดของโปรเจกต์นี้ต้องใช้ สำหรับคอมไพล์และรันเทสต์นอก Unity
// พฤติกรรมเท่าที่เทสต์ต้องตรวจต้องตรงกับของจริง ส่วนที่เหลือเป็นโครงเปล่า ๆ
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine.Rendering;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public override string ToString() => "(" + x + ", " + y + ")";
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0; }
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);
        public Vector3 normalized => magnitude == 0 ? zero : this * (1 / magnitude);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator *(float s, Vector3 a) => a * s;
        public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x / s, a.y / s, a.z / s);
        public static bool operator ==(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t)
        {
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public override bool Equals(object other) => other is Vector3 v && this == v;
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() ^ z.GetHashCode();
        public override string ToString() => "(" + x + ", " + y + ", " + z + ")";
    }

    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public static Vector2Int zero => new Vector2Int(0, 0);
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2Int a, Vector2Int b) => !(a == b);
        public bool Equals(Vector2Int other) => this == other;
        public override bool Equals(object other) => other is Vector2Int v && this == v;
        public override int GetHashCode() => x * 397 ^ y;
        public override string ToString() => "(" + x + ", " + y + ")";
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);

        /// <summary>หมุนแบบ ZXY เหมือน Unity: หมุนตามแกน z ก่อน แล้ว x แล้ว y</summary>
        public static Quaternion Euler(float x, float y, float z)
        {
            const float deg = (float)(Math.PI / 180.0);
            Quaternion Axis(Vector3 axis, float angle)
            {
                float half = angle * deg / 2, s = (float)Math.Sin(half);
                return new Quaternion(axis.x * s, axis.y * s, axis.z * s, (float)Math.Cos(half));
            }

            return Axis(new Vector3(0, 1, 0), y) * Axis(new Vector3(1, 0, 0), x) * Axis(new Vector3(0, 0, 1), z);
        }

        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            return new Quaternion(
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        }

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z);
            Vector3 cross1 = Vector3.Cross(u, v), cross2 = Vector3.Cross(u, cross1);
            return v + (cross1 * q.w + cross2) * 2;
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color(float r, float g, float b) : this(r, g, b, 1) { }
        public static Color Lerp(Color x, Color y, float t)
        {
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t);
        }
        public static Color LerpUnclamped(Color x, Color y, float t)
        {
            return new Color(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t);
        }
        public static Color operator *(Color c, float s) => new Color(c.r * s, c.g * s, c.b * s, c.a * s);
        public static Color white => new Color(1, 1, 1, 1);
        public static Color black => new Color(0, 0, 0, 1);
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public Color32(byte r, byte g, byte b) : this(r, g, b, 255) { }
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
        public static implicit operator Color32(Color c) => new Color32((byte)Math.Round(c.r * 255), (byte)Math.Round(c.g * 255), (byte)Math.Round(c.b * 255), (byte)Math.Round(c.a * 255));
        public static Color32 Lerp(Color32 x, Color32 y, float t) => Color.Lerp(x, y, t);
        public override string ToString() => "RGBA(" + r + ", " + g + ", " + b + ", " + a + ")";
    }

    public static class Mathf
    {
        public const float Deg2Rad = (float)(Math.PI / 180.0), Rad2Deg = (float)(180.0 / Math.PI);
        public const float Epsilon = 1.401298E-45f;
        public static int FloorToInt(float value) => (int)Math.Floor(value);
        public static int CeilToInt(float value) => (int)Math.Ceiling(value);
        public static int RoundToInt(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
        public static float Floor(float value) => (float)Math.Floor(value);
        public static float Ceil(float value) => (float)Math.Ceiling(value);
        public static float Round(float value) => (float)Math.Round(value);
        public static float Abs(float value) => Math.Abs(value);
        public static int Abs(int value) => Math.Abs(value);
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Sqrt(float value) => (float)Math.Sqrt(value);
        public static float Sin(float value) => (float)Math.Sin(value);
        public static float Cos(float value) => (float)Math.Cos(value);
        public static float Tan(float value) => (float)Math.Tan(value);
        public static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
        public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        public static float Clamp01(float value) => Clamp(value, 0, 1);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
        public static float Sign(float value) => value < 0 ? -1f : 1f;
        public static float Exp(float power) => (float)Math.Exp(power);
        public static float MoveTowards(float current, float target, float maxDelta)
        {
            return Math.Abs(target - current) <= maxDelta ? target : current + Sign(target - current) * maxDelta;
        }
    }

    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class TooltipAttribute : Attribute { public TooltipAttribute(string tooltip) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class MinAttribute : Attribute { public MinAttribute(float min) { } }
    [AttributeUsage(AttributeTargets.Class)] public sealed class AddComponentMenu : Attribute { public AddComponentMenu(string menuName) { } }
    [AttributeUsage(AttributeTargets.Class)] public sealed class RequireComponent : Attribute { public RequireComponent(Type type) { } }
    [AttributeUsage(AttributeTargets.Method)] public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute() { }
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) { }
    }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, SubsystemRegistration, AfterAssembliesLoaded, BeforeSplashScreen }

    public enum LogType { Error, Assert, Warning, Log, Exception }
    public enum LogOption { None, NoStacktrace }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public enum TextureFormat { RGBA32 = 4, RGB24 = 3, Alpha8 = 1 }
    public enum CameraClearFlags { Skybox = 1, Color = 2, SolidColor = 2, Depth = 3, Nothing = 4 }
    public enum KeyCode
    {
        None = 0, A = 97, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        Alpha0 = 48, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9,
        UpArrow = 273, DownArrow, RightArrow, LeftArrow, Space = 32, Escape = 27, Return = 13, LeftShift = 304, Mouse0 = 323, Mouse1, Mouse2,
        Tab = 9, KeypadEnter = 259,
        F1 = 282, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12
    }
    [Flags] public enum HideFlags { None = 0, HideInHierarchy = 1, HideInInspector = 2, DontSaveInEditor = 4, NotEditable = 8, DontSaveInBuild = 16, DontUnloadUnusedAsset = 32, DontSave = 52, HideAndDontSave = 61 }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public bool Contains(Vector2 point) => point.x >= x && point.x < x + width && point.y >= y && point.y < y + height;
        public bool Contains(Vector3 point) => Contains(new Vector2(point.x, point.y));
    }

    public struct Ray
    {
        public Vector3 origin, direction;
        public Ray(Vector3 origin, Vector3 direction) { this.origin = origin; this.direction = direction; }
    }

    public static class Debug
    {
        public static readonly List<string> Messages = new List<string>();
        public static void Log(object message) { lock (Messages) Messages.Add("Log: " + message); }
        public static void LogWarning(object message) { lock (Messages) Messages.Add("Warning: " + message); }
        public static void LogError(object message) { lock (Messages) Messages.Add("Error: " + message); }
        public static void LogFormat(LogType type, LogOption options, Object context, string format, params object[] args)
        {
            lock (Messages) Messages.Add(type + ": " + (args.Length == 0 ? format : string.Format(format, args)));
        }
        public static void Clear() { lock (Messages) Messages.Clear(); }
    }

    public class Object
    {
        public string name = "";
        public HideFlags hideFlags;
        static readonly List<Object> Alive = new List<Object>();
        public static int AliveCount { get { lock (Alive) return Alive.Count; } }

        public Object() { lock (Alive) Alive.Add(this); }
        public static void Destroy(Object obj) { Forget(obj); }
        public static void DestroyImmediate(Object obj) { Forget(obj); }
        public static void DontDestroyOnLoad(Object target) { }
        static void Forget(Object obj) { lock (Alive) Alive.Remove(obj); }
        public static implicit operator bool(Object obj) => !ReferenceEquals(obj, null);
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !ReferenceEquals(a, b);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();
        public override string ToString() => name + " (" + GetType().Name + ")";
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
    }

    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }

    public class GameObject : Object
    {
        readonly List<Component> _components = new List<Component>();
        public bool activeSelf = true;
        public SceneManagement.Scene scene;
        public Transform transform { get; }

        public GameObject() : this("GameObject") { }

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform { gameObject = this };
            _components.Add(transform);
        }

        public T AddComponent<T>() where T : Component, new()
        {
            var component = new T { gameObject = this };
            _components.Add(component);
            Behaviour behaviour = component as Behaviour;
            if (behaviour != null) behaviour.enabled = true;
            return component;
        }

        public Component AddComponent(Type type)
        {
            var component = (Component)Activator.CreateInstance(type);
            component.gameObject = this;
            _components.Add(component);
            return component;
        }

        public T GetComponent<T>() where T : Component
        {
            return _components.OfType<T>().FirstOrDefault();
        }

        public Component[] AllComponents() => _components.ToArray();
        public void SetActive(bool value) { activeSelf = value; }
        public bool CompareTag(string tag) => Tag == tag;
        public string Tag = "Untagged";
    }

    public class Transform : Component
    {
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public Vector3 localScale = new Vector3(1, 1, 1);
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public void SetPositionAndRotation(Vector3 position, Quaternion rotation) { this.position = position; this.rotation = rotation; }
    }

    public class Mesh : Object
    {
        public IndexFormat indexFormat = IndexFormat.UInt16;
        public Vector3[] vertices = new Vector3[0];
        public Color32[] colors32 = new Color32[0];
        public Vector2[] uv = new Vector2[0];
        public int[] triangles = new int[0];
        public Vector3[] normals;
        public int vertexCount => vertices.Length;
        public Bounds bounds;

        public void SetVertices(List<Vector3> value) { vertices = value.ToArray(); Recalculate(); }
        public void SetColors(List<Color32> value) { colors32 = value.ToArray(); }
        public void SetUVs(int channel, List<Vector2> value) { uv = value.ToArray(); }
        public void SetTriangles(List<int> value, int submesh) { triangles = value.ToArray(); Recalculate(); }
        public void UploadMeshData(bool markNoLongerReadable) { }
        public void RecalculateBounds() { Recalculate(); }

        void Recalculate()
        {
            if (vertices.Length == 0) { bounds = new Bounds(Vector3.zero, Vector3.zero); return; }
            float minX = vertices.Min(v => v.x), maxX = vertices.Max(v => v.x);
            float minY = vertices.Min(v => v.y), maxY = vertices.Max(v => v.y);
            float minZ = vertices.Min(v => v.z), maxZ = vertices.Max(v => v.z);
            bounds = new Bounds(new Vector3((minX + maxX) / 2, (minY + maxY) / 2, (minZ + maxZ) / 2), new Vector3(maxX - minX, maxY - minY, maxZ - minZ));
        }
    }

    public struct Bounds
    {
        public Vector3 center, size;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.size = size; }
    }

    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component { public Material sharedMaterial; }
    public class MeshRenderer : Renderer { }

    public class Shader : Object
    {
        static readonly Dictionary<string, int> Ids = new Dictionary<string, int>();
        internal static readonly Dictionary<int, Vector4> Globals = new Dictionary<int, Vector4>();
        public bool isSupported = true;

        public static int PropertyToID(string name)
        {
            lock (Ids)
            {
                if (!Ids.TryGetValue(name, out int id)) Ids[name] = id = Ids.Count + 1;
                return id;
            }
        }

        public static void SetGlobalVector(int id, Vector4 value) { lock (Globals) Globals[id] = value; }
        public static Vector4 GetGlobalVector(string name) { lock (Globals) return Globals.TryGetValue(PropertyToID(name), out Vector4 value) ? value : new Vector4(0, 0, 0, 0); }
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    }

    public class Material : Object
    {
        public Texture mainTexture;
        public Shader shader;
        public Material(Shader shader) { this.shader = shader; }
    }

    public class Texture : Object
    {
        public int width, height, mipmapCount = 1;
        public FilterMode filterMode = FilterMode.Point;
        public TextureFormat format = TextureFormat.RGBA32;
    }

    public class Texture2D : Texture
    {
        public Texture2D(int width, int height) { this.width = width; this.height = height; }
    }

    public static class Resources
    {
        /// <summary>ไฟล์ที่เทสต์ขอ หาจาก Assets/**/Resources/&lt;ชื่อ&gt;.* ของจริง ขนาดภาพอ่านจากหัวไฟล์ PNG</summary>
        public static T Load<T>(string path) where T : Object
        {
            string root = UnityHost.ProjectRoot;
            if (root == null) return null;
            string folder = Path.Combine(root, "Assets");
            if (!Directory.Exists(folder)) return null;

            foreach (string file in Directory.GetFiles(folder, path + ".*", SearchOption.AllDirectories))
            {
                if (!file.Replace('\\', '/').Contains("/Resources/")) continue;
                object made = MakeAsset(typeof(T), file);
                if (made is T asset) return asset;
            }

            return null;
        }

        static object MakeAsset(Type type, string file)
        {
            if (type == typeof(Texture2D) || type == typeof(Texture))
            {
                var texture = new Texture2D(0, 0) { name = Path.GetFileNameWithoutExtension(file) };
                ReadPng(file, texture);
                ReadImportSettings(file + ".meta", texture);
                return texture;
            }

            if (type == typeof(Shader)) return new Shader { name = Path.GetFileNameWithoutExtension(file) };
            return null;
        }

        static void ReadPng(string file, Texture2D texture)
        {
            byte[] head = new byte[24];
            using (FileStream stream = File.OpenRead(file))
                if (stream.Read(head, 0, head.Length) == head.Length && head[1] == 'P' && head[2] == 'N' && head[3] == 'G')
                {
                    texture.width = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
                    texture.height = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                }
        }

        /// <summary>ค่า import ของ Unity อยู่ในไฟล์ .meta ข้างภาพ</summary>
        static void ReadImportSettings(string meta, Texture2D texture)
        {
            if (!File.Exists(meta)) return;
            string text = File.ReadAllText(meta);
            if (text.Contains("filterMode: 0")) texture.filterMode = FilterMode.Point;
            else if (text.Contains("filterMode: 1")) texture.filterMode = FilterMode.Bilinear;
            if (text.Contains("enableMipMap: 0")) texture.mipmapCount = 1;
        }
    }

    public class Camera : Behaviour
    {
        public static Camera main;
        public bool orthographic;
        public float orthographicSize = 5;
        public float nearClipPlane = 0.3f, farClipPlane = 1000;
        public Color backgroundColor = Color.black;
        public CameraClearFlags clearFlags = CameraClearFlags.Skybox;
        public Rect pixelRect = new Rect(0, 0, 640, 480);
        public new Transform transform => gameObject.transform;
        public Ray ScreenPointToRay(Vector3 point) => new Ray(new Vector3(point.x, point.y, 0), new Vector3(0, 0, 1));
    }

    public static class Input
    {
        public static Vector3 mousePosition;
        public static readonly HashSet<KeyCode> Held = new HashSet<KeyCode>();
        public static bool GetKey(KeyCode key) => Held.Contains(key);
        public static bool GetKeyDown(KeyCode key) => Held.Contains(key);
        public static bool GetMouseButton(int button) => Held.Contains(KeyCode.Mouse0 + button);
        public static bool GetMouseButtonDown(int button) => Held.Contains(KeyCode.Mouse0 + button);
        /// <summary>ล้อเมาส์ เทสต์ตั้งค่านี้เพื่อเลื่อนแถบของ</summary>
        public static float mouseScrollWheel;
        public static float GetAxis(string name) => name == "Mouse ScrollWheel" ? mouseScrollWheel : 0f;
    }

    public static class Time
    {
        public static float deltaTime = 1f / 60f;
        public static float time;
    }

    public static class Screen
    {
        public static int width = 640, height = 480;
    }

    public static class Application
    {
        public static string dataPath = Path.Combine(UnityHost.ProjectRoot ?? ".", "Assets");
        public static string streamingAssetsPath = Path.Combine(UnityHost.ProjectRoot ?? ".", "Assets", "StreamingAssets");
        public static string persistentDataPath = Path.Combine(Path.GetTempPath(), "hollow-choir-testhost");
        public static string version = "0.1";
        public static string unityVersion = "testhost";
        public static event Action<string, string, LogType> logMessageReceivedThreaded;
        public static event Action quitting;
        public static void RaiseLog(string message, string stackTrace, LogType type) => logMessageReceivedThreaded?.Invoke(message, stackTrace, type);
        public static void RaiseQuitting() => quitting?.Invoke();
    }

    public static class GUI
    {
        public static GUISkin skin = new GUISkin();
        public static Color color = Color.white;
        public static Color contentColor = Color.white;
        /// <summary>ข้อความที่เกมวาดในเดือนนี้ ใช้ตรวจ UI โดยไม่ต้องมีหน้าจอ</summary>
        public static readonly List<string> Drawn = new List<string>();
        /// <summary>ตั้งในเทสต์ = คลิกปุ่มที่เขียนข้อความนี้</summary>
        public static string Clicked;

        public static void Box(Rect position, GUIContent content) { Drawn.Add("box " + content.text); }
        public static void Box(Rect position, string text) { Drawn.Add("box " + text); }
        public static void Label(Rect position, GUIContent content) { Drawn.Add("label " + content.text); }
        public static void Label(Rect position, string text) { Drawn.Add("label " + text); }
        public static void Label(Rect position, GUIContent content, GUIStyle style) { Drawn.Add("label " + content.text); }
        public static void Label(Rect position, string text, GUIStyle style) { Drawn.Add("label " + text); }
        public static bool Button(Rect position, string text) { Drawn.Add("button " + text); return Clicked != null && Clicked == text; }
        public static bool Button(Rect position, GUIContent content) { Drawn.Add("button " + content.text); return Clicked != null && Clicked == content.text; }
        public static void Clear() { Drawn.Clear(); Clicked = null; }
    }

    public class GUISkin { public GUIStyle label = new GUIStyle(); }

    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum TextClipping { DoNotClip, Clip, Overflow }

    public class GUIStyle
    {
        public int fontSize = 12;
        public TextAnchor alignment = TextAnchor.UpperLeft;
        public bool wordWrap;
        public TextClipping clipping = TextClipping.Clip;

        public GUIStyle() { }
        public GUIStyle(GUIStyle source)
        {
            if (source == null) return;
            fontSize = source.fontSize;
            alignment = source.alignment;
            wordWrap = source.wordWrap;
            clipping = source.clipping;
        }

        public float CalcHeight(GUIContent content, float width) => 16 * Math.Max(1, (content.text ?? "").Split('\n').Length);
    }

    public struct GUIContent
    {
        public string text;
        public string tooltip;
        public GUIContent(string text) { this.text = text; tooltip = null; }
        public GUIContent(string text, string tooltip) { this.text = text; this.tooltip = tooltip; }
        public static GUIContent none => new GUIContent("", null);
    }

    /// <summary>ที่อยู่ของโปรเจกต์และไฟล์ชั่วคราวที่ shim ต้องรู้</summary>
    public static class UnityHost
    {
        public static string ProjectRoot;
        public static string ScratchDirectory;
    }
}

namespace UnityEngine.Rendering
{
    public enum IndexFormat { UInt16 = 0, UInt32 = 1 }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string path;
        public UnityEngine.GameObject[] roots;
        public UnityEngine.GameObject[] GetRootGameObjects() => roots ?? new UnityEngine.GameObject[0];
    }
}

namespace UnityEditor
{
    public enum ShaderCompilerMessageSeverity { Error, Warning, Info }

    public struct ShaderCompilerMessage
    {
        public ShaderCompilerMessageSeverity severity;
        public string file;
        public int line;
        public string message;
    }

    public static class ShaderUtil
    {
        public static void CompilePass(UnityEngine.Material material, int pass, bool forceSync) { }
        public static UnityEditor.ShaderCompilerMessage[] GetShaderMessages(UnityEngine.Shader shader) => new UnityEditor.ShaderCompilerMessage[0];
    }
}

namespace UnityEditor.Rendering
{
    // ว่างไว้ให้ using ในไฟล์เดิมไม่พัง แต่ต้องมี type สาธารณะอย่างน้อยหนึ่งตัว เพราะ assembly ของเทสต์อ่านข้าม assembly
    public static class TestHostPlaceholder
    {
    }
}

namespace UnityEngine.SceneManagement
{
    // ว่างไว้ให้ using ในไฟล์เดิมไม่พัง แต่ต้องมี type สาธารณะอย่างน้อยหนึ่งตัว เพราะ assembly ของเทสต์อ่านข้าม assembly
    public static class TestHostPlaceholder
    {
    }
}
