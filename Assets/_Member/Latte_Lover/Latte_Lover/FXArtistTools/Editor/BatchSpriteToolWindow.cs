using UnityEngine;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using System.Collections.Generic;

public class BatchSpriteToolWindow : EditorWindow
{
    private Vector2 scrollPos;

    private TextureImporterType textureType = TextureImporterType.Sprite;
    private TextureImporterShape textureShape = TextureImporterShape.Texture2D;

    private SpriteImportMode spriteMode = SpriteImportMode.Multiple;
    private float pixelsPerUnit = 100f;
    private SpriteMeshType meshType = SpriteMeshType.FullRect;
    private int extrudeEdges = 1;
    private bool generatePhysicsShape = true;

    private bool applySlicing = true;
    private int columns = 3;
    private int rows = 1;
    private SpriteAlignment alignment = SpriteAlignment.Center;
    private Vector2 customPivot = new Vector2(0.5f, 0.5f);

    private bool sRGBTexture = true;
    private TextureImporterAlphaSource alphaSource = TextureImporterAlphaSource.FromInput;
    private bool alphaIsTransparency = true;
    private bool isReadable = false;
    private bool mipmapEnabled = false;

    private TextureWrapMode wrapMode = TextureWrapMode.Clamp;
    private FilterMode filterMode = FilterMode.Point;
    private int anisoLevel = 1;

    private int maxTextureSize = 2048;
    private TextureResizeAlgorithm resizeAlgorithm = TextureResizeAlgorithm.Bilinear;
    private TextureImporterFormat textureFormat = TextureImporterFormat.Automatic;
    private TextureImporterCompression compression = TextureImporterCompression.Uncompressed;

    private readonly int[] maxSizeOptions = { 32, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 16384 };
    private readonly string[] maxSizeLabels = { "32", "64", "128", "256", "512", "1024", "2048", "4096", "8192", "16384" };

    [MenuItem("Tools/ArtTools/Batch Sprite Slicer Window")]
    public static void ShowWindow()
    {
        GetWindow<BatchSpriteToolWindow>("Batch Texture & Sprite Tool");
    }

    private void OnGUI()
    {
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        GUILayout.Label("Main Settings", EditorStyles.boldLabel);
        textureType = (TextureImporterType)EditorGUILayout.EnumPopup("Texture Type", textureType);
        textureShape = (TextureImporterShape)EditorGUILayout.EnumPopup("Texture Shape", textureShape);

        if (textureType == TextureImporterType.Sprite)
        {
            EditorGUILayout.Space();
            GUILayout.Label("Sprite Settings", EditorStyles.boldLabel);
            spriteMode = (SpriteImportMode)EditorGUILayout.EnumPopup("Sprite Mode", spriteMode);
            pixelsPerUnit = EditorGUILayout.FloatField("Pixels Per Unit", pixelsPerUnit);
            meshType = (SpriteMeshType)EditorGUILayout.EnumPopup("Mesh Type", meshType);
            extrudeEdges = EditorGUILayout.IntSlider("Extrude Edges", extrudeEdges, 0, 32);
            generatePhysicsShape = EditorGUILayout.Toggle("Generate Physics Shape", generatePhysicsShape);

            EditorGUILayout.Space();
            GUILayout.Label("Slicing & Pivot Settings", EditorStyles.boldLabel);
            alignment = (SpriteAlignment)EditorGUILayout.EnumPopup("Pivot Alignment", alignment);
            if (alignment == SpriteAlignment.Custom)
            {
                customPivot = EditorGUILayout.Vector2Field("Custom Pivot", customPivot);
            }

            if (spriteMode == SpriteImportMode.Multiple)
            {
                applySlicing = EditorGUILayout.Toggle("Apply Grid Slicing", applySlicing);
                if (applySlicing)
                {
                    columns = EditorGUILayout.IntField("Columns (X)", columns);
                    rows = EditorGUILayout.IntField("Rows (Y)", rows);
                }
            }
        }

        EditorGUILayout.Space();
        GUILayout.Label("Advanced", EditorStyles.boldLabel);
        sRGBTexture = EditorGUILayout.Toggle("sRGB (Color Texture)", sRGBTexture);
        alphaSource = (TextureImporterAlphaSource)EditorGUILayout.EnumPopup("Alpha Source", alphaSource);
        alphaIsTransparency = EditorGUILayout.Toggle("Alpha Is Transparency", alphaIsTransparency);
        isReadable = EditorGUILayout.Toggle("Read/Write", isReadable);
        mipmapEnabled = EditorGUILayout.Toggle("Generate Mipmap", mipmapEnabled);

        EditorGUILayout.Space();
        wrapMode = (TextureWrapMode)EditorGUILayout.EnumPopup("Wrap Mode", wrapMode);
        filterMode = (FilterMode)EditorGUILayout.EnumPopup("Filter Mode", filterMode);
        EditorGUI.BeginDisabledGroup(filterMode == FilterMode.Point);
        anisoLevel = EditorGUILayout.IntSlider("Aniso Level", anisoLevel, 1, 16);
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space();
        GUILayout.Label("Default Platform Settings", EditorStyles.boldLabel);
        maxTextureSize = EditorGUILayout.IntPopup("Max Size", maxTextureSize, maxSizeLabels, maxSizeOptions);
        resizeAlgorithm = (TextureResizeAlgorithm)EditorGUILayout.EnumPopup("Resize Algorithm", resizeAlgorithm);
        textureFormat = (TextureImporterFormat)EditorGUILayout.EnumPopup("Format", textureFormat);
        compression = (TextureImporterCompression)EditorGUILayout.EnumPopup("Compression", compression);

        EditorGUILayout.Space(15);
        if (GUILayout.Button("Apply to Selected Textures", GUILayout.Height(35)))
        {
            ApplySettings();
        }
        EditorGUILayout.Space(10);

        EditorGUILayout.EndScrollView();
    }

    private void ApplySettings()
    {
        Object[] selectedTextures = Selection.GetFiltered(typeof(Texture2D), SelectionMode.Assets);

        if (selectedTextures.Length == 0)
        {
            Debug.LogWarning("No Texture2D selected in the Project window.");
            return;
        }

        int safeCols = Mathf.Max(1, columns);
        int safeRows = Mathf.Max(1, rows);
        Vector2 finalPivot = GetPivotVector(alignment, customPivot);

        var factory = new SpriteDataProviderFactories();
        factory.Init();

        foreach (Object obj in selectedTextures)
        {
            Texture2D texture = obj as Texture2D;
            string path = AssetDatabase.GetAssetPath(texture);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

            if (importer == null) continue;

            importer.textureType = textureType;
            importer.textureShape = textureShape;

            importer.sRGBTexture = sRGBTexture;
            importer.alphaSource = alphaSource;
            importer.alphaIsTransparency = alphaIsTransparency;
            importer.isReadable = isReadable;
            importer.mipmapEnabled = mipmapEnabled;

            importer.wrapMode = wrapMode;
            importer.filterMode = filterMode;
            importer.anisoLevel = anisoLevel;

            TextureImporterPlatformSettings platformSettings = importer.GetDefaultPlatformTextureSettings();
            platformSettings.maxTextureSize = maxTextureSize;
            platformSettings.resizeAlgorithm = resizeAlgorithm;
            platformSettings.format = textureFormat;
            platformSettings.textureCompression = compression;
            importer.SetPlatformTextureSettings(platformSettings);

            if (textureType == TextureImporterType.Sprite)
            {
                importer.spriteImportMode = spriteMode;
                importer.spritePixelsPerUnit = pixelsPerUnit;

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = meshType;
                settings.spriteExtrude = (uint)extrudeEdges;
                settings.spriteGenerateFallbackPhysicsOutline = generatePhysicsShape;

                if (spriteMode == SpriteImportMode.Single)
                {
                    settings.spriteAlignment = (int)alignment;
                    settings.spritePivot = finalPivot;
                }

                importer.SetTextureSettings(settings);
            }

            importer.SaveAndReimport();

            if (textureType == TextureImporterType.Sprite && spriteMode == SpriteImportMode.Multiple && applySlicing)
            {
                var dataProvider = factory.GetSpriteEditorDataProviderFromObject(texture);
                dataProvider.InitSpriteEditorDataProvider();

                int cellWidth = texture.width / safeCols;
                int cellHeight = texture.height / safeRows;

                List<SpriteRect> spriteRects = new List<SpriteRect>();

                for (int r = 0; r < safeRows; r++)
                {
                    for (int c = 0; c < safeCols; c++)
                    {
                        SpriteRect rect = new SpriteRect();
                        rect.name = $"{texture.name}_{r * safeCols + c}";
                        rect.alignment = alignment;
                        rect.pivot = finalPivot;
                        rect.rect = new Rect(c * cellWidth, texture.height - (r + 1) * cellHeight, cellWidth, cellHeight);
                        rect.spriteID = GUID.Generate();

                        spriteRects.Add(rect);
                    }
                }

                dataProvider.SetSpriteRects(spriteRects.ToArray());
                dataProvider.Apply();

                importer.SaveAndReimport();
            }
        }

        Debug.Log($"Successfully applied all settings to {selectedTextures.Length} textures.");
    }

    private Vector2 GetPivotVector(SpriteAlignment align, Vector2 custom)
    {
        switch (align)
        {
            case SpriteAlignment.Center: return new Vector2(0.5f, 0.5f);
            case SpriteAlignment.TopLeft: return new Vector2(0f, 1f);
            case SpriteAlignment.TopCenter: return new Vector2(0.5f, 1f);
            case SpriteAlignment.TopRight: return new Vector2(1f, 1f);
            case SpriteAlignment.LeftCenter: return new Vector2(0f, 0.5f);
            case SpriteAlignment.RightCenter: return new Vector2(1f, 0.5f);
            case SpriteAlignment.BottomLeft: return new Vector2(0f, 0f);
            case SpriteAlignment.BottomCenter: return new Vector2(0.5f, 0f);
            case SpriteAlignment.BottomRight: return new Vector2(1f, 0f);
            case SpriteAlignment.Custom: return custom;
            default: return new Vector2(0.5f, 0.5f);
        }
    }
}
