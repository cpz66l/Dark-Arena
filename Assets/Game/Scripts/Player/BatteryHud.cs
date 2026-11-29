using UnityEngine;

namespace Game.Player
{
    public sealed class BatteryHud : MonoBehaviour
    {
        [SerializeField] private FlashlightBattery battery;
        [SerializeField] private ArenaRun arenaRun;
        [SerializeField] private UnityEngine.UI.Slider chargeSlider;
        [SerializeField] private TMPro.TMP_Text promptText;

        private void LateUpdate()
        {
            chargeSlider.SetValueWithoutNotify(battery.Charge01);

            string prompt = "";
            if (arenaRun.Result == ArenaRun.RunResult.Playing && battery.IsLow)
                prompt = battery.HasSpare ? "[E] 换电池" : "低电量，背包没有电池";

            if (promptText.text != prompt)
                promptText.text = prompt;

        }
    }
}