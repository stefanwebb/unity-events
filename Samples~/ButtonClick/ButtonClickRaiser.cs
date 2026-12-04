// Copyright (c) 2025–2026 Stefan Webb
// Licensed under the MIT License. See LICENSE.md in the package root.
//
// Example publisher: put this next to a uGUI Button. Each click raises a
// ButtonClickedEvent on the EventBus. The button doesn't know or care who listens.

using UnityEngine;

namespace StefanWebb.Events.Samples {

[RequireComponent(typeof(UnityEngine.UI.Button))]
public class ButtonClickRaiser : MonoBehaviour
{
    private UnityEngine.UI.Button _button;

    private void Awake()
    {
        _button = GetComponent<UnityEngine.UI.Button>();
    }

    private void OnEnable()
    {
        _button.onClick.AddListener(RaiseClicked);
    }

    private void OnDisable()
    {
        _button.onClick.RemoveListener(RaiseClicked);
    }

    private void RaiseClicked()
    {
        EventBus.Raise(new ButtonClickedEvent
        {
            ButtonName = gameObject.name,
            Time = UnityEngine.Time.time,
        });
    }
}

}
