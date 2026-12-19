using UnityEngine;

namespace VakaOdasi.Interaction
{
    public interface IInteractable
    {
        string InteractableId { get; }
        string ActionPrompt { get; }
        float MaxInteractDistance { get; }
        int FocusPriority { get; }
        Transform FocusPoint { get; }
        bool CanInteract { get; }
        void SetHighlighted(bool highlighted);
        void Interact();
    }
}
