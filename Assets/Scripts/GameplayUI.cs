using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class GameplayUI : MonoBehaviour
{
    [SerializeField]
    private Button m_ExitButton;
 
    [SerializeField]
    private Image m_KeyIndicator;

    [SerializeField]
    private GameManager m_GameManager;

    [SerializeField]
    private GameObject m_KeyPopup;

    [SerializeField]
    private string m_KeyMessage = "Congrats, now you've acquired the key.";

    [SerializeField]
    private string m_DoorMessage = "Now head to the door!";

    [SerializeField]
    private float m_MessageDisplayTime = 2f;

    [SerializeField]
    private float m_PopupFadeTime = 0.3f;

    private Coroutine m_PopupRoutine;

    private void OnEnable()
    {
        m_ExitButton.onClick.AddListener(GameManager.ExitGameplay);
    }

    private void OnDisable()
    {
        m_ExitButton.onClick.RemoveListener(GameManager.ExitGameplay);
    }

    public void KeyCollected()
    {
        m_KeyIndicator.color = Color.white;

        if (m_KeyPopup != null)
        {
            if (m_PopupRoutine != null)
            {
                StopCoroutine(m_PopupRoutine);
            }

            m_PopupRoutine = StartCoroutine(ShowKeyPopup());
        }
    }

    private IEnumerator ShowKeyPopup()
    {
        CanvasGroup canvasGroup = m_KeyPopup.GetComponent<CanvasGroup>();
        RectTransform rect = m_KeyPopup.GetComponent<RectTransform>();
        Text popupText = m_KeyPopup.GetComponentInChildren<Text>(true);

        if (popupText != null)
        {
            popupText.text = m_KeyMessage;
        }

        m_KeyPopup.SetActive(true);

        // Fade + pop-scale in
        float t = 0f;
        while (t < m_PopupFadeTime)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / m_PopupFadeTime);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = p;
            }
            if (rect != null)
            {
                rect.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, p);
            }
            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
        }
        if (rect != null)
        {
            rect.localScale = Vector3.one;
        }

        // First message
        yield return new WaitForSeconds(m_MessageDisplayTime);

        // Swap to second message
        if (popupText != null)
        {
            popupText.text = m_DoorMessage;
        }

        yield return new WaitForSeconds(m_MessageDisplayTime);

        // Fade out
        t = 0f;
        while (t < m_PopupFadeTime)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / m_PopupFadeTime);
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f - p;
            }
            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
        }

        m_KeyPopup.SetActive(false);
        m_PopupRoutine = null;
    }
}
