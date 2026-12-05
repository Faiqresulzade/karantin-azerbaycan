// Baku Quarantine - oyun vəziyyətinə görə obyektləri yandırıb-söndürür (güc işıqları, evakuasiya effekti, helikopter).
using BakuQuarantine.Core;
using BakuQuarantine.Networking;
using UnityEngine;

namespace BakuQuarantine.World
{
    public class WorldToggle : MonoBehaviour
    {
        public enum Condition { PowerOn, Extraction }
        public Condition When;
        public GameObject Target;

        void Update()
        {
            if (Target == null) return;
            bool on;
            if (When == Condition.PowerOn)
            {
                var w = WorldState.Instance;
                on = w != null && w.GenState.Count > 0 && w.AllGeneratorsOn;
            }
            else
            {
                var gs = GameStateManager.Instance;
                on = gs != null && (gs.State.Value == GameState.Extraction || (gs.State.Value == GameState.MatchEnded && gs.Result.Value == MatchResult.Victory));
            }
            if (Target.activeSelf != on) Target.SetActive(on);
        }
    }
}
