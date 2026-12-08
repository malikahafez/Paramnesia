using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Selectable))]
public class UIButtonClickSound : MonoBehaviour, IPointerDownHandler
{
    [Range(0f, 1f)] public float volume = 0.75f;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        var selectable = GetComponent<Selectable>();
        if (selectable != null && !selectable.IsInteractable()) return;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(AudioManager.Instance.uiTickClip, volume);
        }
    }
}