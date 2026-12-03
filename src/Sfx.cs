using UnityEngine;

namespace WKConsolePlus
{
    // Feedback sounds for adding items and perks.
    internal static class Sfx
    {
        static AudioSource src;
        static AudioClip chime;

        // Item: the game's own inventory pickup sound, using one of the item's pickup clips when it has any.
        public static void PlayPickup(System.Collections.Generic.List<AudioClip> clips)
        {
            var inv = Inventory.instance;
            if (inv == null) return;
            var set = inv.GetComponent<UT_AudioClipHandler>().GetGroup("inventory").GetSet("inventory-swap");
            if (clips != null && clips.Count > 0) set.PlaySound(1f, clips[UnityEngine.Random.Range(0, clips.Count)]);
            else set.Play(1f);
        }

        // Perk: a short two-note chime, generated at runtime so the mod ships no audio files.
        public static void PlayChime()
        {
            if (chime == null) chime = MakeChime();
            if (src == null)
            {
                var go = new GameObject("WKConsolePlus_Sfx");
                Object.DontDestroyOnLoad(go);
                src = go.AddComponent<AudioSource>();
                src.spatialBlend = 0f; // 2D: no distance falloff
            }
            src.PlayOneShot(chime, 0.6f);
        }

        static AudioClip MakeChime()
        {
            const int rate = 44100;
            var data = new float[rate * 3 / 10];
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float f = i < data.Length / 3 ? 880f : 1320f;
                phase += 2f * Mathf.PI * f / rate;
                data[i] = Mathf.Sin(phase) * Mathf.Exp(-i / (float)rate * 9f) * 0.5f;
            }
            var clip = AudioClip.Create("WKConsolePlus_Chime", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
