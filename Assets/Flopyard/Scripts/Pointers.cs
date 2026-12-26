using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Flopyard
{
    // Fingers and the mouse as one list, for either of Unity's two input systems.
    // Positions are in screen pixels with y pointing up. The mouse has id -1.
    public class Pointers
    {
        public const int Mouse = -1;
        public readonly Dictionary<int, Vector2> Now = new Dictionary<int, Vector2>();
        public readonly List<int> Pressed = new List<int>(), Released = new List<int>();
        public float Wheel;
        readonly Dictionary<int, Vector2> before = new Dictionary<int, Vector2>();
        readonly Dictionary<int, Vector2> lastSeen = new Dictionary<int, Vector2>();

        public Vector2 Last(int id) { Vector2 v; return lastSeen.TryGetValue(id, out v) ? v : Vector2.zero; }

        public void Poll()
        {
            before.Clear(); foreach (KeyValuePair<int, Vector2> k in Now) before[k.Key] = k.Value;
            Now.Clear(); Pressed.Clear(); Released.Clear(); Wheel = 0f;
#if ENABLE_LEGACY_INPUT_MANAGER
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase != TouchPhase.Ended && t.phase != TouchPhase.Canceled) Now[t.fingerId] = t.position;
            }
            if (Input.touchCount == 0)
            {
                if (Input.mousePresent && Input.GetMouseButton(0)) Now[Mouse] = Input.mousePosition;
                Wheel = Input.mouseScrollDelta.y;
            }
#elif ENABLE_INPUT_SYSTEM
            Touchscreen screen = Touchscreen.current;
            if (screen != null)
                foreach (TouchControl t in screen.touches)
                    if (t.press.isPressed) Now[t.touchId.ReadValue()] = t.position.ReadValue();
            UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
            if (m != null && Now.Count == 0)
            {
                if (m.leftButton.isPressed) Now[Mouse] = m.position.ReadValue();
                Wheel = Mathf.Clamp(m.scroll.ReadValue().y, -1f, 1f);
            }
#endif
            foreach (KeyValuePair<int, Vector2> k in Now) { if (!before.ContainsKey(k.Key)) Pressed.Add(k.Key); lastSeen[k.Key] = k.Value; }
            foreach (int id in before.Keys) if (!Now.ContainsKey(id)) Released.Add(id);
        }
    }
}
