using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TMUC
{
    /// <summary>Small helpers shared by the title screen, tutorial, objective board and TV prompt.</summary>
    public static class TMUCUI
    {
        static Shader panelShader;
        public static Material PanelMaterial(Color color, float edge = 0, bool round = false, Color? edgeColor = null, float fade = 0, int queue = 2990)
        {
            if (!panelShader) panelShader = Shader.Find("TMUC/UIPanel");
            var m = new Material(panelShader) { name = "TMUC UI Panel" };
            m.SetColor("_Color", color);
            m.SetFloat("_Edge", edge);
            m.SetFloat("_Round", round ? 1 : 0);
            m.SetFloat("_Fade", fade);
            m.SetColor("_EdgeColor", edgeColor ?? new Color(.55f, 1, .9f, 1));
            m.renderQueue = queue;   // panels draw before text (3000)
            return m;
        }

        public static GameObject Quad(string name, Transform parent, Vector3 localPos, Vector2 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name; Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return go;
        }

        // ---- translucent cards behind floating text -------------------------------------------------
        static readonly Color CardFill = new Color(.03f, .11f, .13f, .74f), CardEdge = new Color(.55f, 1f, .9f, .5f);
        /// <summary>A rounded translucent card drawn just behind texts that sit under <paramref name="parent"/>.</summary>
        public static Transform Card(Transform parent, bool onTop)
        {
            var mat = PanelMaterial(CardFill, .02f, true, CardEdge, 0, onTop ? 3090 : 2990);
            if (onTop) mat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            return Quad("Card", parent, new Vector3(0, 0, .01f), new Vector2(1, .3f), mat).transform;
        }
        /// <summary>Sizes the card around the given texts (centred ones, in the parent's space) and fades it with them.</summary>
        public static void FitCard(Transform card, float alpha, params TMP_Text[] texts)
        {
            if (!card) return;
            float top = float.MinValue, bottom = float.MaxValue, w = 0;
            foreach (var t in texts)
            {
                if (!t || string.IsNullOrWhiteSpace(t.text)) continue;
                var pref = t.GetPreferredValues(t.text, t.rectTransform.sizeDelta.x, 10f);
                float y = t.transform == card.parent ? 0 : t.transform.localPosition.y;
                top = Mathf.Max(top, y + pref.y / 2); bottom = Mathf.Min(bottom, y - pref.y / 2); w = Mathf.Max(w, pref.x);
            }
            bool show = alpha > .01f && w > 0;
            card.gameObject.SetActive(show);
            if (!show) return;
            const float pad = .06f;
            card.localPosition = new Vector3(0, (top + bottom) / 2, .01f);
            card.localScale = new Vector3(w + pad * 2.4f, top - bottom + pad * 2, 1);
            var m = card.GetComponent<MeshRenderer>().sharedMaterial;
            var c = CardFill; c.a *= alpha; m.SetColor("_Color", c);
            var e = CardEdge; e.a *= alpha; m.SetColor("_EdgeColor", e);
        }

        public static TextMeshPro Text(string name, Transform parent, Vector3 localPos, float size, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<TextMeshPro>();
            t.font = TMP_Settings.defaultFontAsset;
            t.fontSize = size; t.alignment = align; t.richText = true;
            t.rectTransform.sizeDelta = box;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.color = Color.white;
            return t;
        }

        /// <summary>Thin dark outline so white text stays readable over bright walls.</summary>
        public static void Outline(TMP_Text t, float width = .18f)
        {
            var m = t.fontMaterial;
            m.EnableKeyword("OUTLINE_ON");
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            m.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0, 0, 0, .85f));
            t.fontMaterial = m;
        }

        /// <summary>Draw this text over everything (tutorial prompts must never hide behind a locker door).</summary>
        public static void AlwaysOnTop(TMP_Text t)
        {
            var m = t.fontMaterial;
            m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            m.renderQueue = 3100;
            t.fontMaterial = m;
        }

        static AudioClip chime;
        public static AudioClip Chime()
        {
            if (chime) return chime;
            const int sr = 48000; var s = new float[sr * 7 / 10];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)sr, e = Mathf.Exp(-t * 6f);
                s[i] = (Mathf.Sin(2 * Mathf.PI * 880 * t) * .5f + Mathf.Sin(2 * Mathf.PI * 1320 * t) * .3f * Mathf.Exp(-t * 3)) * e * .28f;
            }
            chime = AudioClip.Create("TMUC chime", s.Length, 1, sr, false); chime.SetData(s, 0);
            return chime;
        }

        public static bool DesktopView => !DesktopFallback.HeadsetTracked() || Object.FindAnyObjectByType<DesktopRig>();

        /// <summary>Horizontal forward of the player's view.</summary>
        public static Vector3 FlatForward(Transform cam)
        {
            var f = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
            return f.sqrMagnitude < .01f ? Vector3.forward : f.normalized;
        }
    }

    /// <summary>
    /// Shared "press this object" input: desktop = left click on it; VR = point a controller at it and pull the
    /// trigger, or touch it with the controller and pull the trigger.
    /// </summary>
    public static class TMUCPointer
    {
        static int frame = -1; static bool lDown, rDown, lPress, rPress; static Transform lc, rc; static float nextLookup;
        static bool Btn(UnityEngine.XR.XRNode n) => UnityEngine.XR.InputDevices.GetDeviceAtXRNode(n).TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out bool v) && v;
        static Transform Find(string name)
        {
            var cam = Camera.main; if (!cam) return null;
            foreach (var t in cam.transform.root.GetComponentsInChildren<Transform>()) if (t.name == name && t.gameObject.activeInHierarchy) return t;
            return null;
        }
        /// <summary>The tracked controller transforms (for laser lines etc.).</summary>
        public static Transform Left { get { Refresh(); return lc; } }
        public static Transform Right { get { Refresh(); return rc; } }
        static void Refresh()
        {
            if (frame == Time.frameCount) return; frame = Time.frameCount;
            bool l = Btn(UnityEngine.XR.XRNode.LeftHand), r = Btn(UnityEngine.XR.XRNode.RightHand);
            lPress = l && !lDown; rPress = r && !rDown; lDown = l; rDown = r;
            if (Time.unscaledTime > nextLookup || !lc || !rc)
            {
                nextLookup = Time.unscaledTime + 1;
                lc = Find("Left Controller") ?? Find("LeftControllerAnchor") ?? Find("LeftHandAnchor");
                rc = Find("Right Controller") ?? Find("RightControllerAnchor") ?? Find("RightHandAnchor");
            }
        }
        /// <summary>True on the frame the object is pressed. hovered: the player is pointing at / touching it.</summary>
        /// <summary>Editor demo recording only: the collider the autopilot "clicks" this frame.</summary>
        public static Collider PilotPress;
        public static bool Pressed(Collider c, float range, out bool hovered)
        {
            hovered = false;
            if (c && PilotPress == c) { PilotPress = null; hovered = true; return true; }
            if (!c || GameSession.Paused) return false;
            if (TMUCUI.DesktopView)
            {
                var cam = Camera.main; var mouse = Mouse.current;
                if (!cam || mouse == null || DesktopObjectInteraction.HeldBody) return false;
                if (c.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()), out _, range)) { hovered = true; return mouse.leftButton.wasPressedThisFrame; }
                return false;
            }
            Refresh();
            bool pressed = false;
            foreach (var (ctl, press) in new[] { (rc, rPress), (lc, lPress) })
            {
                if (!ctl) continue;
                bool touch = (c.ClosestPoint(ctl.position) - ctl.position).sqrMagnitude < .07f * .07f;
                if (touch || c.Raycast(new Ray(ctl.position, ctl.forward), out _, range)) { hovered = true; pressed |= press; }
            }
            return pressed;
        }
    }
}
