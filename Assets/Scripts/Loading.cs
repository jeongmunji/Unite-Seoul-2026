using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;
using UnityEngine.ResourceManagement.AsyncOperations;

public class Loading : MonoBehaviour
{
    private AsyncOperationHandle m_SceneHandle;

    [SerializeField]
    private Slider m_LoadingSlider;

    [SerializeField]
    private GameObject m_PlayButton, m_LoadingText;

    // Shaders are compiled/uploaded to the GPU lazily on first draw, which causes the
    // magenta/white flash for the first few frames of a freshly loaded level. Warming
    // this collection while the loading screen is visible hides that cost from the player.
    [SerializeField]
    private ShaderVariantCollection m_ShaderWarmup;

    private string language;

    // GoToNextLevel kicks off an async scene load that takes several frames to complete.
    // Without this guard, Update() would re-trigger the load every frame while the handle
    // still reports Succeeded, loading the level scene multiple times in a row.
    private bool m_IsLoadingNextLevel;

    void OnEnable()
    {
        m_SceneHandle = Addressables.DownloadDependenciesAsync("Level_0" + GameManager.s_CurrentLevel);
        m_SceneHandle.Completed += OnSceneLoaded;
    }

    private void OnDisable()
    {
        m_SceneHandle.Completed -= OnSceneLoaded;
    }

    private void OnSceneLoaded(AsyncOperationHandle obj)
    {
        // We show the UI button once the scene is successfully downloaded      
        if(obj.Status == AsyncOperationStatus.Succeeded)
        {  
            language = ApplyRemoteConfigSettings.Instance.language;

            if (language == "English")
            {
                m_PlayButton.GetComponentInChildren<Text>().text = "Play";
                m_LoadingText.GetComponent<Text>().text = "Loading...";
            }
            else if (language == "Spanish")
            {
                m_PlayButton.GetComponentInChildren<Text>().text = "Jugar";
                m_LoadingText.GetComponent<Text>().text = "Cargando...";
            }
            else if (language == "French")
            {
                m_PlayButton.GetComponentInChildren<Text>().text = "Jouer";
                m_LoadingText.GetComponent<Text>().text = "Chargement...";
            }
            else if (language == "German")
            {
                m_PlayButton.GetComponentInChildren<Text>().text = "Abspielen";
                m_LoadingText.GetComponent<Text>().text = "Die Beladung...";
            }
            
            m_PlayButton.SetActive(true);
        }
    }

    // Function to handle which level is loaded next
    public void GoToNextLevel()
    {
        // Ensure the level scene is only loaded once, even if this is called repeatedly
        // (e.g. from Update every frame, or from Update AND the Play button).
        if (m_IsLoadingNextLevel)
            return;
        m_IsLoadingNextLevel = true;

        // Resolve the season safely.Remote Config is fetched asynchronously and may
        // not have loaded yet, may return an empty/unrecognized value, or the settings
        // singleton may have been unloaded with the previous scene. Use ReferenceEquals
        // so a destroyed-but-still-readable singleton is not mistaken for null.
        var rc = ApplyRemoteConfigSettings.Instance;
        string season = !ReferenceEquals(rc, null) ? rc.season : "Default";

        // Map the season to a scene key. Any unrecognized or empty value falls back to
        // the normal level progression so pressing Play ALWAYS starts a level.
        string sceneKey;
        switch (season)
        {
            case "Winter":
                sceneKey = "Level_04";
                break;
            case "Halloween":
                sceneKey = "Level_02";
                break;
            default:
                sceneKey = "Level_0" + GameManager.s_CurrentLevel;
                break;
        }

        Addressables.LoadSceneAsync(sceneKey, UnityEngine.SceneManagement.LoadSceneMode.Single, true);
    }

    private void Update()
    {
        // We don't need to check for this value every single frame, and certainly not after the scene has been loaded
        m_LoadingSlider.value = m_SceneHandle.GetDownloadStatus().Percent;

        if (m_SceneHandle.Status == AsyncOperationStatus.Succeeded)
        {
            m_LoadingSlider.value = 1.0f;

            GoToNextLevel();
        }
    }
}
