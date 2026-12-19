using UnityEngine;
using UnityEngine.SceneManagement;

namespace VakaOdasi.Core
{
    public sealed class BootstrapLoader : MonoBehaviour
    {
        [SerializeField] private string mainRoomSceneName = "InvestigationRoom";

        private void Start()
        {
            if (SceneManager.GetActiveScene().name != mainRoomSceneName)
            {
                SceneManager.LoadScene(mainRoomSceneName, LoadSceneMode.Single);
            }
        }
    }
}
