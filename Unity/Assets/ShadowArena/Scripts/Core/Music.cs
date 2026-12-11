using UnityEngine;

namespace ShadowArena
{
    public class Music : MonoBehaviour
    {
        public static Music Instance;

        const float FadeTime = 1.5f;

        AudioSource[] players = new AudioSource[2];
        float[] targetVolume = new float[2];
        int active;
        string current = "";

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < 2; i++)
            {
                players[i] = gameObject.AddComponent<AudioSource>();
                players[i].loop = true;
                players[i].playOnAwake = false;
                players[i].spatialBlend = 0f;
                players[i].volume = 0f;
                players[i].ignoreListenerPause = true;
            }
        }

        public static void Play(string track)
        {
            if (Instance != null)
            {
                Instance.PlayTrack(track);
            }
        }

        void PlayTrack(string track)
        {
            if (track == current)
            {
                return;
            }
            current = track;
            targetVolume[active] = 0f;
            active = 1 - active;
            if (track == "")
            {
                return;
            }
            AudioClip clip = null;
            float gain = 1f;
            if (track == "menu")
            {
                clip = Resources.Load<AudioClip>("Music/menu_theme");
            }
            else if (track == "match")
            {
                clip = Resources.Load<AudioClip>("Music/match_theme");
                gain = 0.56f;
            }
            if (clip == null)
            {
                return;
            }
            AudioSource player = players[active];
            player.clip = clip;
            player.volume = 0f;
            player.Play();
            targetVolume[active] = gain;
        }

        void Update()
        {
            float musicVolume = Mathf.Clamp01(Game.GetFloat("music_volume"));
            float step = Time.unscaledDeltaTime / FadeTime;
            for (int i = 0; i < 2; i++)
            {
                AudioSource player = players[i];
                float goal = targetVolume[i] * musicVolume;
                player.volume = Mathf.MoveTowards(player.volume, goal, step);
                if (targetVolume[i] <= 0f && player.volume <= 0.001f && player.isPlaying)
                {
                    player.Stop();
                }
            }
        }
    }
}
