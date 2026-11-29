using System;
using UnityEngine;

namespace hamburbur.Components;

public class NonMenuButtonCollider : MonoBehaviour
{
    public Action OnPress;
    private void Awake() => gameObject.SetLayer(UnityLayer.GorillaInteractable);

    private void OnTriggerEnter(Collider other)
    {
        GorillaTriggerColliderHandIndicator hand = other.GetComponentInParent<GorillaTriggerColliderHandIndicator>();

        if (!hand)
            return;
        
        OnPress.Invoke();
    }
}