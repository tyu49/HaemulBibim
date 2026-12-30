using System;
using System.IO;
using HaemulBibim.Board;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HaemulBibim.SubwayBoss.EditorTools
{
    // 씬을 만들 때 쓰는 작은 부품
    public static partial class SubwayBossBuilder
    {
        private static void Flow(ParticleSystem system, Vector3 min, Vector3 max)
        {
            ParticleSystem.VelocityOverLifetimeModule flow = system.velocityOverLifetime;
            flow.enabled = true;
            flow.space = system.main.simulationSpace;
            flow.x = new ParticleSystem.MinMaxCurve(min.x, max.x);
            flow.y = new ParticleSystem.MinMaxCurve(min.y, max.y);
            flow.z = new ParticleSystem.MinMaxCurve(min.z, max.z);
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static Transform Prop(string model, Transform parent, Vector3 position, float yaw)
        {
            Transform root = new GameObject(model).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var item = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Base}Props/{model}.fbx"), root);
            item.transform.localPosition = Vector3.zero;
            return root;
        }

        // ---------- 부품 ----------

        private static Light Sun(string name, Vector3 angles, Color color, float intensity, LightShadows shadows)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(angles);
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            return light;
        }

        private static ParticleSystem Particles(string name, Transform parent, Vector2 life, Vector2 speed, Vector2 size, float gravity, float angle, int max, Color color)
        {
            var system = new GameObject(name, typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = max;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.08f;
            ParticleSystem.SizeOverLifetimeModule over = system.sizeOverLifetime;
            over.enabled = true;
            over.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            renderer.sharedMaterial = LoadOrCreate(Base + "Props/Boss_Dust.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")));
            return system;
        }

        private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Base}Audio/{name}.wav");

        private static AudioSource Source(Transform parent, string name, string clip, float volume)
        {
            var source = new GameObject(name, typeof(AudioSource)).GetComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.loop = clip != null;
            if (clip != null) source.clip = Clip(clip);
            return source;
        }

        private static TextMeshPro WorldText(string name, Transform parent, Vector3 position, float size, Color color)
        {
            var label = new GameObject(name, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.rectTransform.sizeDelta = new Vector2(3f, 0.6f);
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            return label;
        }

        private static Material OutlinedText() => LoadOrCreate(Base + "UI/Text_Outline.mat", () =>
        {
            var material = new Material(font.material);
            material.EnableKeyword("OUTLINE_ON");
            material.SetColor(ShaderUtilities.ID_OutlineColor, Ink);
            material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
            material.SetFloat(ShaderUtilities.ID_FaceDilate, 0.2f);
            return material;
        });

        private static void CheckNotPlaying()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 중에는 만들 수 없습니다.");
        }

        private static void Set(Component target, params (string name, object value)[] fields)
        {
            var serialized = new SerializedObject(target);
            foreach ((string name, object value) in fields)
            {
                SerializedProperty property = serialized.FindProperty(name) ?? throw new ArgumentException($"{target.GetType().Name}.{name}");
                if (value is Array list)
                {
                    property.arraySize = list.Length;
                    for (int i = 0; i < list.Length; i++)
                    {
                        if (list.GetValue(i) is string text) property.GetArrayElementAtIndex(i).stringValue = text;
                        else property.GetArrayElementAtIndex(i).objectReferenceValue = (Object)list.GetValue(i);
                    }
                }
                else property.objectReferenceValue = (Object)value ?? throw new ArgumentException($"{target.GetType().Name}.{name}이 비었습니다.");
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T LoadOrCreate<T>(string path, Func<T> create) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ---------- 그림 ----------
        // 거리 함수로 그려 가장자리가 매끄럽다. 좌표는 -1~1이고 값이 음수면 안쪽이다.
        private const int IconSize = 256;

        private static float Line(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 way = b - a;
            return (p - a - way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude)).magnitude;
        }

        private static float Union(float a, float b) => Mathf.Min(a, b);

        private static float Box(Vector2 p, Vector2 half)
        {
            var d = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y);
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        private static void Draw(string name, Func<Vector2, (float distance, Color color)> shape, bool outlined = true, Vector4 border = default)
        {
            const float Outline = 0.11f, Soft = 1.5f / IconSize * 2f;
            var texture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            for (int y = 0; y < IconSize; y++)
                for (int x = 0; x < IconSize; x++)
                {
                    (float distance, Color color) = shape(new Vector2((x + 0.5f) / IconSize * 2f - 1f, (y + 0.5f) / IconSize * 2f - 1f));
                    float inside = Mathf.InverseLerp(Soft, -Soft, distance);
                    Color pixel = outlined ? Color.Lerp(Ink, color, inside) : color;
                    pixel.a = outlined ? Mathf.InverseLerp(Outline + Soft, Outline - Soft, distance) : inside;
                    texture.SetPixel(x, y, pixel);
                }
            SaveSprite(name, texture, border);
        }

        private static void SaveSprite(string name, Texture2D texture, Vector4 border = default)
        {
            string path = $"{Base}UI/{name}.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            ImportSprite(path, border);
        }

        private static void ImportSprite(string path, Vector4 border = default)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = IconSize;
            importer.spriteBorder = border;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Base}UI/{name}.png");
        private static Sprite WalkIcon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Walk}UI/{name}.png");

        private static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 position, float size)
        {
            var label = Rect(name, parent, anchor, position, new Vector2(1800f, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSharedMaterial = OutlinedText();
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Box(string name, Transform parent, Color color, Vector2 min, Vector2 max)
        {
            RectTransform rect = Rect(name, parent, min, Vector2.zero, Vector2.zero);
            Stretch(rect, min, max);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Image Picture(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, Color? color = null)
        {
            var image = Rect(name, parent, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color ?? Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static SerializedProperty AddRow(SerializedProperty list)
        {
            list.arraySize++;
            return list.GetArrayElementAtIndex(list.arraySize - 1);
        }
    }
}
