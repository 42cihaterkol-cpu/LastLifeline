using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Runtime
{
    /// <summary>
    /// Açılış sahnesi (<c>Boot</c>): oyun sahnesini yükler, başka iş yapmaz. Katman: <c>Game.Runtime</c>.
    /// </summary>
    public sealed class BootLoader : MonoBehaviour
    {
        [SerializeField] private string gameScene = "SectorFlight";

        private void Start()
        {
            SceneManager.LoadScene(gameScene);
        }
    }
}
