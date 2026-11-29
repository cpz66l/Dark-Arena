using System;
using Game.Persistence;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game
{
    public sealed class SceneMenuActions : MonoBehaviour
    {
        [SerializeField] private string arenaScene = "Arena";
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private ArenaRun arenaRun;
        [SerializeField] private Button continueButton;

        private static RunSnapshot pendingContinue;
        private static string rejectedRunId;
        private bool loading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPendingContinue()
        {
            pendingContinue = null;
            rejectedRunId = null;
        }

        internal static void RejectContinue(string runId) => rejectedRunId = runId;

        private void Start()
        {
            if (continueButton != null)
                continueButton.interactable = ReadSavedArena() != null;
        }

        public void StartArena()
        {
            if (CanLoadScene(arenaScene))
                LoadScene(arenaScene);
        }

        public void ContinueArena()
        {
            if (!CanLoadScene(arenaScene))
                return;

            RunSnapshot saved = ReadSavedArena();
            if (saved == null)
            {
                if (continueButton != null)
                    continueButton.interactable = false;

                Debug.LogWarning("没有可继续的对局存档。", this);
                return;
            }

            LoadScene(arenaScene, saved);
        }

        internal static RunSnapshot TakePendingContinue()
        {
            RunSnapshot saved = pendingContinue;
            pendingContinue = null;
            return saved;
        }

        public void ReturnToMainMenu()
        {
            if (!CanLoadScene(mainMenuScene) || (arenaRun != null && !arenaRun.TrySaveRun()))
                return;

            LoadScene(mainMenuScene);
        }

        public void ReloadCurrentScene()
        {
            string sceneName = gameObject.scene.name;
            if (!CanLoadScene(sceneName) || (arenaRun != null && !arenaRun.TryDiscardRunSave()))
                return;

            LoadScene(sceneName);
        }

        public void QuitGame()
        {
            if (Application.isEditor || loading || (arenaRun != null && !arenaRun.TrySaveRun()))
                return;

            loading = true;
            Application.Quit();
        }

        private RunSnapshot ReadSavedArena()
        {
            try
            {
                RunSnapshot saved = RunSaveStore.Load();
                if (saved != null && saved.runId == rejectedRunId)
                    return null;
                if (saved != null && !string.Equals(saved.sceneName, arenaScene, StringComparison.Ordinal))
                {
                    Debug.LogWarning("存档的场景与当前竞技场配置不匹配。", this);
                    return null;
                }

                return saved;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"读取对局存档失败：{error.Message}", this);
                return null;
            }
        }

        private bool CanLoadScene(string sceneName)
        {
            if (loading)
                return false;

            if (string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogWarning($"无法加载场景 {sceneName}。", this);
                return false;
            }

            return true;
        }

        private void LoadScene(string sceneName, RunSnapshot saved = null)
        {
            loading = true;
            if (arenaRun != null)
                arenaRun.PrepareForSceneExit();

            // 只向下个场景传一次续玩快照，并冻结到竞技场完成恢复。
            pendingContinue = saved;
            Time.timeScale = saved == null ? 1f : 0f;
            SceneManager.LoadScene(sceneName);
        }
    }
}
