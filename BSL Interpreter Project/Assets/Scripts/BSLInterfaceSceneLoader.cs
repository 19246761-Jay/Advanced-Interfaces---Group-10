using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class BSLInterfaceSceneLoader : MonoBehaviour
{
    [SerializeField] private string sceneName = "BSLInterface";

    private void Start()
    {
        Scene interfaceScene = SceneManager.GetSceneByName(sceneName);
        if (interfaceScene.IsValid() && interfaceScene.isLoaded)
            return;

        SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
    }
}
