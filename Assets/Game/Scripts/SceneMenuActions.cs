using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game
{
    public sealed class SceneMenuActions : MonoBehaviour
    {
        [SerializeField] private string arenaScene = "Arena";
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private ArenaRun arenaRun;

        private bool loading;

        public void StartArena() => LoadScene(arenaScene);
        public void ReturnToMainMenu() => LoadScene(mainMenuScene);
        public void ReloadCurrentScene() => LoadScene(gameObject.scene.name);
        public void QuitGame() => Application.Quit();

        private void LoadScene(string sceneName)
        {
            if (loading)
                return;

            loading = true;
            
            if (arenaRun != null)   //主菜单跳过这一步
                arenaRun.PrepareForSceneExit();

            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneName);
        }
    }
}