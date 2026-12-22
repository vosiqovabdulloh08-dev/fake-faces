using System.IO; using UnityEngine;

/// Test only: records what the player hears into a raw file, so the loudness can be measured.
public class Tape : MonoBehaviour
{
    FileStream f;
    public void Open(string path) { f = File.Create(path); Debug.Log($"BOT SOUND rate {AudioSettings.outputSampleRate} {AudioSettings.speakerMode}"); }
    void OnAudioFilterRead(float[] d, int channels) { if (f == null) return; var b = new byte[d.Length * 4]; System.Buffer.BlockCopy(d, 0, b, 0, b.Length); f.Write(b, 0, b.Length); }
    void OnDestroy() { var x = f; f = null; x?.Dispose(); }
}
