using System.Collections;
using UnityEngine;
using LoadyDungeons.RecordPlayback;

[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    // Reference to Instace of Remote Config
    private ApplyRemoteConfigSettings rcInstance;

    [SerializeField]
    private float m_MovementSpeed = 5.0f, m_CharacterSize = 1.0f;

    [SerializeField]
    private Animator m_AnimatorController;

    [SerializeField]
    private LayerMask m_InputCollisionLayer;

    // [SerializeField]
    // private GameManager m_GameManager;

    private bool m_HasKey = false;

    private Rigidbody m_Rigidbody;

    private int m_VelocityHash = Animator.StringToHash("Velocity");

    private Camera m_MainCamera;
    
    private RaycastHit m_HitInfo;
    
    const float k_MinMovementDistance = 1.2f;

    private DustParticles m_DustParticles;
    private float m_ParticleTimer = 0f;
    private const float k_ParticleInterval = 0.4f;

    void Awake()
    {
        rcInstance = ApplyRemoteConfigSettings.Instance;
        
        SetMovementSpeed(rcInstance.characterSpeed);
        SetCharacterSize(rcInstance.characterSize);
    }

    void Start()
    {   
        m_Rigidbody = GetComponent<Rigidbody>();
        m_MainCamera = Camera.main;
        m_DustParticles = GetComponentInChildren<DustParticles>();
        m_ParticleTimer = k_ParticleInterval;
    }

    private void KeyCollected()
    {
        m_HasKey = true;

        //TODO: Put this outside of the PlayerController
        GameObject.FindObjectOfType<GameplayUI>().KeyCollected();
    }

    private void OnTriggerEnter(Collider other)
    {
        //TODO: Cache the string value
        if (other.CompareTag("Chest"))
        {
            // TODO: Maybe cache the getcomponent read, although it is only read once
            other.gameObject.GetComponent<Chest>().Open();

            KeyCollected();
        }

        if (other.CompareTag("Door"))
        {
            Debug.Log("Triggered by a door");

            if(m_HasKey)
            {
                Debug.Log("Opened the door");

                other.gameObject.GetComponent<Door>().Open();

                // TODO: Change this number to a member variable
                // StartCoroutine(LevelCompleted());
                GameManager.LevelCompleted();
            }
        }
    }

    private IEnumerator LevelCompleted()
    {
        yield return new WaitForSeconds(2.15f);

        GameManager.LevelCompleted();
    }

    void Update()
    {
        bool pressed;
        Vector2 screenPosition;
        ResolveInput(out pressed, out screenPosition);

        if (pressed)
        {
            MoveToPosition(screenPosition);
        }
        else
        {
            m_Rigidbody.linearVelocity = Vector3.zero;
        }

        // apply animation
        float currentSpeed = m_Rigidbody.linearVelocity.magnitude;
        m_AnimatorController.SetFloat(m_VelocityHash, currentSpeed);

        // populate dust particles while moving
        if (m_DustParticles != null && currentSpeed > 0.1f)
        {
            m_ParticleTimer += Time.deltaTime;

            if (m_ParticleTimer >= k_ParticleInterval)
            {
                m_DustParticles.PlayParticles();
                m_ParticleTimer = 0f;
            }
        }
        else
        {
            // ensure the next movement puffs dust immediately
            m_ParticleTimer = k_ParticleInterval;
        }
    }

    // Resolves this frame's input. During replay the values come from the recording;
    // otherwise live input is read (and captured when a recording is active).
    void ResolveInput(out bool pressed, out Vector2 screenPosition)
    {
        var recordPlay = RecordPlayService.Instance;

        if (recordPlay != null && recordPlay.IsReplaying)
        {
            recordPlay.GetReplayInput(out pressed, out screenPosition);
            return;
        }

        ReadLiveInput(out pressed, out screenPosition);

        if (recordPlay != null && recordPlay.IsRecording)
        {
            recordPlay.RecordFrame(pressed, screenPosition);
        }
    }

    void ReadLiveInput(out bool pressed, out Vector2 screenPosition)
    {
#if UNITY_EDITOR || UNITY_STANDALONE
        pressed = Input.GetMouseButton(0);
        screenPosition = Input.mousePosition;
#elif UNITY_IOS || UNITY_ANDROID
        if (Input.touchCount > 0)
        {
            pressed = true;
            screenPosition = Input.GetTouch(0).position;
        }
        else
        {
            pressed = false;
            screenPosition = Vector2.zero;
        }
#else
        pressed = false;
        screenPosition = Vector2.zero;
#endif
    }

    void MoveToPosition(Vector2 screenPosition)
    {
        Ray ray = m_MainCamera.ScreenPointToRay(screenPosition);

        if (Physics.Raycast(ray, out m_HitInfo, Mathf.Infinity, m_InputCollisionLayer))
        {
            ApplyMoveToPosition();
        }
		// Did we click on something else thats not the ground? If so find where that object is
        else if (Physics.Raycast(ray, out m_HitInfo, Mathf.Infinity))
        {
            Ray downRay = new Ray(m_HitInfo.point, Vector3.down);

            // And now cast down to find the ground point to move to
            if (Physics.Raycast(downRay, out m_HitInfo, Mathf.Infinity, m_InputCollisionLayer))
            {
                ApplyMoveToPosition();
            }
        }
    }

    void ApplyMoveToPosition()
    {
        // don't move if touching close to character
        if (Vector3.Distance(m_Rigidbody.position, m_HitInfo.point) < k_MinMovementDistance)
        {
            return;
        }

        // rotation
        m_Rigidbody.transform.LookAt(m_HitInfo.point, Vector3.up);
        // lock rotation to y 
        Vector3 eulerAngle = m_Rigidbody.transform.eulerAngles;
        m_Rigidbody.transform.eulerAngles = new Vector3(0, eulerAngle.y, 0);

        // calculate move direction vector
        Vector3 movementDirection = m_HitInfo.point - m_Rigidbody.position;
        movementDirection.Normalize();

        // apply calculated velocity
        m_Rigidbody.linearVelocity = movementDirection * m_MovementSpeed;
    }

    public void SetMovementSpeed(float speed)
    {
        // Remote Config can return 0 when the key is missing/unset, which would leave
        // the player unable to move. Keep the existing (inspector) value in that case.
        if (speed <= 0f)
        {
            Debug.LogWarning("Ignoring invalid movement speed (" + speed + "), keeping " + m_MovementSpeed);
            return;
        }

        m_MovementSpeed = speed;
        Debug.Log("Movement Speed Set! " + m_MovementSpeed);
    }

    public void SetCharacterSize(float size)
    {
        // Remote Config can return 0 when the key is missing/unset, which would scale
        // the character to (0,0,0) and make it invisible. Keep the existing value then.
        if (size <= 0f)
        {
            Debug.LogWarning("Ignoring invalid character size (" + size + "), keeping " + m_CharacterSize);
            return;
        }

        m_CharacterSize = size;
        gameObject.transform.localScale = new Vector3(m_CharacterSize,m_CharacterSize,m_CharacterSize);
        Debug.Log("Local Scale Set! " + gameObject.transform.localScale);
    }
}
