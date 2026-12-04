// Copyright (c) 2025–2026 Stefan Webb
// Licensed under the MIT License. See LICENSE.md in the package root.
//
// Example subscriber: logs every ButtonClickedEvent to the Console.
// It can live on any GameObject; it has no reference to the button.

using UnityEngine;

namespace StefanWebb.Events.Samples {

public class ButtonClickLogger : MonoBehaviour
{
    private void OnEnable()
    {
        EventBus.SubscribeTo<ButtonClickedEvent>(OnButtonClicked);
    }

    // Always unsubscribe, or the bus keeps calling a destroyed object
    // (the Event Bus Debugger window flags this).
    private void OnDisable()
    {
        EventBus.UnsubscribeFrom<ButtonClickedEvent>(OnButtonClicked);
    }

    private void OnButtonClicked(ref ButtonClickedEvent e)
    {
        Debug.Log($"[ButtonClickLogger] '{e.ButtonName}' clicked at t={e.Time:F2}s", this);
    }
}

}
