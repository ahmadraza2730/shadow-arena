using UnityEngine;

namespace ShadowArena
{
    public class Bootstrap : MonoBehaviour
    {
        GameObject systems;
        GameObject current;
        static bool autoJoined;

        void Awake()
        {
            Game.Boot = this;
            Application.runInBackground = true;
            Physics.IgnoreLayerCollision(Game.LayerCharacter, Game.LayerCharacter, true);
            Physics.IgnoreLayerCollision(Game.LayerCharacter, Game.LayerIgnoreRaycast, true);
            Physics.IgnoreLayerCollision(Game.LayerIgnoreRaycast, Game.LayerIgnoreRaycast, true);
            systems = new GameObject("Systems");
            DontDestroyOnLoad(systems);
            systems.AddComponent<Sfx>();
            systems.AddComponent<Music>();
            systems.AddComponent<Net>();
            Game.LoadSettings();
            Game.ApplySettings();
        }

        void Start()
        {
            ShowMenu();
        }

        void Replace(GameObject next)
        {
            if (current != null)
            {
                current.SetActive(false);
                Destroy(current);
            }
            current = next;
        }

        public void ShowMenu()
        {
            Time.timeScale = 1f;
            GameInput.CaptureMouse(false);
            GameObject menu = new GameObject("Menu");
            Replace(menu);
            MainMenu main = menu.AddComponent<MainMenu>();
            string joinCode = NetConfig.UrlParameter("join");
            if (joinCode != "" && !autoJoined)
            {
                autoJoined = true;
                main.JoinFromLink(joinCode);
            }
        }

        public void StartMatch()
        {
            Time.timeScale = 1f;
            GameObject match = new GameObject("Match");
            Replace(match);
            match.AddComponent<TdmMatch>();
        }
    }
}
