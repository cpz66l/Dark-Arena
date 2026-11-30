using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.Performance
{
    public sealed class StressMenuEntry : MonoBehaviour
    {
        private static readonly int[] FrameLimits = { 0, 30, 60 };

        [SerializeField] private CanvasGroup mainMenuControls;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private UnityEngine.UI.Button entryButton;
        [SerializeField] private UnityEngine.UI.Button firstTierButton;
        [SerializeField] private TMP_Text repathText;
        [SerializeField] private TMP_Text frameLimitText;

        private int frameLimitIndex;
        private bool sharedPaths;
        private bool launching;

        private void Awake()
        {
            optionsPanel.SetActive(false);
            RefreshLabels();
        }

        public void OpenOptions() => SetOpen(true);
        public void CloseOptions() => SetOpen(false);

        public void ToggleRepath()
        {
            sharedPaths = !sharedPaths;
            RefreshLabels();
        }

        public void CycleFrameLimit()
        {
            frameLimitIndex = (frameLimitIndex + 1) % FrameLimits.Length;
            RefreshLabels();
        }

        public void LaunchTier(int enemyCount)
        {
            if (launching)
                return;

            launching = true;
            ArenaStressRun.StartTier(enemyCount, sharedPaths, FrameLimits[frameLimitIndex]);
        }

        private void SetOpen(bool open)
        {
            optionsPanel.SetActive(open);
            mainMenuControls.interactable = !open;
            mainMenuControls.blocksRaycasts = !open;

            // 弹层打开后将焦点交给档位按钮，返回时交还入口。
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(
                    (open ? firstTierButton : entryButton).gameObject);
        }

        private void RefreshLabels()
        {
            repathText.text = sharedPaths ? "B 共享反向寻路" : "A 逐怪 A*";
            int cap = FrameLimits[frameLimitIndex];
            frameLimitText.text = cap == 0 ? "帧率不限" : $"{cap} FPS";
        }
    }
}