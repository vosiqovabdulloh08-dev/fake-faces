using System.Linq; using UnityEngine; using UnityEngine.AI; using UnityEditor.SceneManagement;
/// Walkable ground must stay on the ground: nothing above the porches, where the hero cannot follow.
public static class NavCheck
{
    public static void Run()
    {
        foreach (var n in new[] { "Crafted" })
        {
            EditorSceneManager.OpenScene($"Assets/Scenes/{n}.unity"); var t = NavMesh.CalculateTriangulation(); var high = t.vertices.Where(v => v.y > 1.5f).ToArray();
            Debug.Log($"NOTE nav {n} vertices {t.vertices.Length} high {high.Length} top {(t.vertices.Length > 0 ? t.vertices.Max(v => v.y) : 0):0.00} {string.Join(" ", high.Take(12).Select(v => v.ToString("0.0")))}");
        }
    }
}
