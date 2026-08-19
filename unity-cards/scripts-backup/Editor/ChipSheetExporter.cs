using System.IO;
using UnityEditor;
using UnityEngine;
using Cards.Core;
using Cards.ChipTools;

namespace Cards.EditorTools
{
    /// <summary>
    /// Меню Tools ▸ Cards ▸ Print Marks — складывает PNG-файлы марок в папку,
    /// чтобы распечатать и наклеить на настоящие карточки.
    /// </summary>
    public class ChipSheetExporter : EditorWindow
    {
        int _side = 512;
        int _seam = 12;
        string _folder = "Marks";

        [MenuItem("Tools/Cards/Print Marks")]
        static void Open() => GetWindow<ChipSheetExporter>("Марки");

        void OnGUI()
        {
            EditorGUILayout.LabelField("Размер", EditorStyles.boldLabel);
            _side = EditorGUILayout.IntSlider("Сторона, px", _side, 128, 2048);
            _seam = EditorGUILayout.IntSlider("Шов, px", _seam, 2, 48);
            _folder = EditorGUILayout.TextField("Папка", _folder);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Марка рисуется на каждый цвет игрока — всего " + Palette.Colours.Length + ".\n" +
                "Печатай не мельче 25 мм по стороне, иначе камера будет мазать по цветам.",
                MessageType.Info);

            if (GUILayout.Button("Сохранить PNG", GUILayout.Height(30))) Export();
        }

        void Export()
        {
            string path = Path.Combine(Application.dataPath, "..", _folder);
            Directory.CreateDirectory(path);

            for (int colour = 0; colour < Palette.Colours.Length; colour++)
            {
                Texture2D texture = MarkTexture.Build(colour, _side, _seam);
                File.WriteAllBytes(
                    Path.Combine(path, string.Format("mark-{0}-{1}.png", colour, Palette.Name(colour))),
                    texture.EncodeToPNG());
                DestroyImmediate(texture);
            }

            Debug.Log("[Марки] сохранено " + Palette.Colours.Length + " шт. в " +
                      Path.GetFullPath(path));
            EditorUtility.RevealInFinder(Path.GetFullPath(path));
        }
    }
}
