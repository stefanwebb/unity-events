// Copyright (c) 2025–2026 Stefan Webb
// Licensed under the MIT License. See LICENSE.md in the package root.
//
// Example event: raised on the EventBus whenever a UI button is clicked.
// Events are small structs that implement IEvent; they carry whatever data
// the subscribers need.

namespace StefanWebb.Events.Samples {

public struct ButtonClickedEvent : IEvent
{
    /// <summary>Name of the GameObject whose Button was clicked.</summary>
    public string ButtonName;

    /// <summary>Time.time at the moment of the click.</summary>
    public float Time;
}

}
