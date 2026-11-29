using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    [DefaultExecutionOrder(-50)]
    public sealed class ArenaMenus : MonoBehaviour
    {
        [SerializeField] private ArenaRun arenaRun;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultTitle;
        [SerializeField] private TMP_Text resultDetail;

        private void OnEnable()
        {
            arenaRun.Finished += ShowResult;
            pausePanel.SetActive(arenaRun.IsPaused);
            ShowResult(arenaRun.Result);
        }

        private void OnDisable() => arenaRun.Finished -= ShowResult;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && arenaRun.Result == ArenaRun.RunResult.Playing)
            {
                ApplyPause(!arenaRun.IsPaused);
            }
        }

        public void ContinueGame() => ApplyPause(false);

        private void ApplyPause(bool paused)
        {
            arenaRun.SetPaused(paused);
            pausePanel.SetActive(arenaRun.IsPaused);
        }

        private void ShowResult(ArenaRun.RunResult result)
        {
            bool finished = result != ArenaRun.RunResult.Playing;
            if (finished)
                pausePanel.SetActive(false);

            if (resultPanel == null)
                return;

            if (finished)
            {
                resultTitle.text = result == ArenaRun.RunResult.Won ? "胜利" : "失败";
                resultDetail.text = result switch
                {
                    ArenaRun.RunResult.Won => "已清空所有波次",
                    ArenaRun.RunResult.OutOfHealth => "生命耗尽",
                    ArenaRun.RunResult.OutOfPower => "手电筒电量耗尽",
                    _ => ""
                };
            }

            resultPanel.SetActive(finished);
        }
    }
}
