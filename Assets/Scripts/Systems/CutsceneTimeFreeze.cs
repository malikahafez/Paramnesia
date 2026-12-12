using UnityEngine;

/// <summary>
/// Keeps the game paused while the CutsceneManager on this object plays a cutscene
/// (re-applies it if the pause menu, inventory or a hitstop resets Time.timeScale).
/// </summary>
public class CutsceneTimeFreeze : MonoBehaviour
{
    private CutsceneManager _manager;
    private bool _frozen;

    private void Awake()
    {
        _manager = GetComponent<CutsceneManager>();
    }

    private void Update() => Apply();
    private void LateUpdate() => Apply();

    private void Apply()
    {
        bool playing = _manager != null && _manager.IsPlaying;
        if (playing)
        {
            _frozen = true;
            Time.timeScale = 0f;
        }
        else if (_frozen)
        {
            _frozen = false;
            Time.timeScale = 1f;
        }
    }

    private void OnDestroy()
    {
        if (_frozen) Time.timeScale = 1f;
    }
}
