using UnityEngine;

namespace HOLLOWVEIL
{
    public interface IInteractable
    {
        string Prompt { get; }
        bool CanInteract { get; }
        void Interact(GameObject interactor);
    }

    public abstract class InteractableBase : MonoBehaviour, IInteractable
    {
        [SerializeField] protected string prompt = "Examine";
        [SerializeField] protected string setsFlagOnInteract = "";
        [SerializeField] protected string requiresFlag = "";
        [SerializeField] protected string lockedPrompt = "";

        public virtual string Prompt
        {
            get
            {
                if (!string.IsNullOrEmpty(requiresFlag) && !HVGameState.Has(requiresFlag) && !string.IsNullOrEmpty(lockedPrompt))
                    return lockedPrompt;
                return prompt;
            }
        }

        public virtual bool CanInteract
        {
            get { return string.IsNullOrEmpty(requiresFlag) || HVGameState.Has(requiresFlag); }
        }

        public void ConfigureInteraction(string promptText, string setFlag, string requireFlag, string lockedText = "")
        {
            if (!string.IsNullOrEmpty(promptText)) prompt = promptText;
            setsFlagOnInteract = setFlag ?? "";
            requiresFlag = requireFlag ?? "";
            lockedPrompt = lockedText ?? "";
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract)
            {
                OnLockedInteract(interactor);
                return;
            }
            OnInteract(interactor);
            if (!string.IsNullOrEmpty(setsFlagOnInteract)) HVGameState.Set(setsFlagOnInteract);
        }

        protected abstract void OnInteract(GameObject interactor);
        protected virtual void OnLockedInteract(GameObject interactor) { }
    }
}
