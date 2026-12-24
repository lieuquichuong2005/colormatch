using System.IO;
using UnityEditor;
using UnityEngine;

public static class DataEditor
{
    [MenuItem("Tools/ColorMatch/Open Save Folder")]
    private static void Open() => EditorUtility.RevealInFinder(Application.persistentDataPath);

    [MenuItem("Tools/ColorMatch/Clear All Save Data")]
    private static void Clear()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Đang Play", "Thoát Play mode rồi xoá.", "OK");
            return;
        }

        var path = Application.persistentDataPath;
        if (!EditorUtility.DisplayDialog("Xoá dữ liệu",
                "Xoá PlayerPrefs và mọi file .json trong:\n" + path, "Xoá", "Huỷ"))
            return;

        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();

        if (Directory.Exists(path))
            foreach (var file in Directory.GetFiles(path, "*.json", SearchOption.AllDirectories))
                File.Delete(file);

        Debug.Log("Đã xoá dữ liệu, lần Play tiếp theo là user mới.");
    }
}