#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MazeGenerator))]
public class MazeGeneratorEditor : Editor
{
    private const string koFiURL = "https://ko-fi.com/exil_s/tip";
    private const string discordURL = "https://discord.gg/sV5NXus3WP";

    private Texture2D koFiIcon;
    private Texture2D discordIcon;

    private GUIStyle labelStyle;
    private GUIStyle buttonStyle;

    private void OnEnable()
    {
        koFiIcon = EditorGUIUtility.Load("Assets/EzBackRoomsGenerator/Resources/Logo_white_stroke@2x.png") as Texture2D;
        discordIcon = EditorGUIUtility.Load("Assets/EzBackRoomsGenerator/Resources/discordIcon.png") as Texture2D;
    }

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        MazeGenerator generator = (MazeGenerator)target;

        labelStyle = new GUIStyle(EditorStyles.label);
        labelStyle.fontStyle = FontStyle.Bold;
        labelStyle.fontSize = 16;

        buttonStyle = new GUIStyle();
        buttonStyle.imagePosition = ImagePosition.ImageOnly;
        buttonStyle.alignment = TextAnchor.MiddleCenter;

        GUILayout.Space(5);

        EditorGUILayout.LabelField($"Total Walls: {CalculateWallCount(generator.dimensions.x, generator.dimensions.z)}", labelStyle);

        GUILayout.Space(10);

        if (GUILayout.Button("Generate Maze"))
        {
            generator.GenerateMaze();
        }

        if (GUILayout.Button("Clear Maze"))
        {
            generator.ClearMaze();
        }

        if (GUILayout.Button("Make Mesh Static"))
        {
            generator.MakeMeshStatic();
        }

        GUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();

        if (GUILayout.Button(new GUIContent(koFiIcon, "Support me on Ko-Fi!"), buttonStyle, GUILayout.Width(70), GUILayout.Height(70)))
        {
            Application.OpenURL(koFiURL);
        }

        if (GUILayout.Button(new GUIContent(discordIcon, "Join the Discord!"), buttonStyle, GUILayout.Width(70), GUILayout.Height(70)))
        {
            Application.OpenURL(discordURL);
        }

        GUILayout.FlexibleSpace();
        GUILayout.EndHorizontal();
    }

    private int CalculateWallCount(int width, int height)
    {
        int innerWalls = (width - 1) * (height - 1) * 4;
        int outerWalls = (width * 2) + ((height - 2) * 2) * 2;
        return innerWalls + outerWalls;
    }
}

#endif
