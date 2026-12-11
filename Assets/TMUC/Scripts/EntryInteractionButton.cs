using Oculus.Interaction;
using TMPro;
using UnityEngine;

namespace TMUC
{
    // Both official Meta interactables feed the same action, with a shared debounce.
    public class EntryInteractionButton : MonoBehaviour
    {
        public PoolEntryMenu menu;
        public int action;
        public MonoBehaviour[] interactables;
        public Renderer face;
        public TMP_Text label;
        float lastPress = -10f;
        MaterialPropertyBlock properties;
        readonly Color normal = new Color(.07f,.27f,.30f);
        readonly Color hover = new Color(.13f,.53f,.55f);

        void OnEnable()
        {
            if (interactables == null) return;
            foreach (var component in interactables)
                if (component is IInteractableView view) view.WhenStateChanged += StateChanged;
        }
        void OnDisable()
        {
            if (interactables == null) return;
            foreach (var component in interactables)
                if (component is IInteractableView view) view.WhenStateChanged -= StateChanged;
        }
        void StateChanged(InteractableStateChangeArgs args)
        {
            if (args.NewState == InteractableState.Select) Activate();
        }
        void Update()
        {
            bool highlighted = Time.unscaledTime-lastPress < .18f;
            if (interactables != null)
                foreach (var component in interactables)
                    if (component is IInteractableView view &&
                        (view.State == InteractableState.Hover || view.State == InteractableState.Select)) highlighted = true;
            if (!face) return;
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", highlighted ? hover : normal);
            face.SetPropertyBlock(properties);
        }
        public void Activate()
        {
            if (!isActiveAndEnabled || !menu || Time.unscaledTime-lastPress < .35f) return;
            lastPress=Time.unscaledTime;
            menu.Perform(action);
        }
    }
}
