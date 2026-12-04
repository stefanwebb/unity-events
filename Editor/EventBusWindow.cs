// Copyright (c) 2025–2026 Stefan Webb
// Licensed under the MIT License. See LICENSE.md in the package root.
//
// Editor window that lists every event type on the EventBus, who is subscribed to it
// and how many times it has been raised. Subscriptions whose target object has been
// destroyed are flagged, since that means a script forgot to unsubscribe.
// Open it from Window > Analysis > Event Bus Debugger. Works in Edit and Play mode.

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StefanWebb.Events {

public class EventBusWindow : EditorWindow
{
    private readonly List<EventBus.EventTypeInfo> _info = new List<EventBus.EventTypeInfo>();
    private readonly HashSet<string> _expanded = new HashSet<string>();
    private Vector2 _scroll;
    private string _filter = "";
    private bool _hideEmpty;
    private GUIStyle _destroyedStyle;

    [MenuItem("Window/Analysis/Event Bus Debugger")]
    private static void Open()
    {
        var window = GetWindow<EventBusWindow>();
        window.titleContent = new GUIContent("Event Bus");
        window.Show();
    }

    // Called about 10 times a second; keeps counts and subscribers live.
    private void OnInspectorUpdate() => Repaint();

    private void OnGUI()
    {
        EventBus.GetDebugInfo(_info);
        _info.Sort((a, b) => string.CompareOrdinal(a.EventType.Name, b.EventType.Name));

        DrawToolbar();

        var destroyed = CountDestroyedTargets();
        if (destroyed > 0)
        {
            EditorGUILayout.HelpBox(
                $"{destroyed} subscription(s) belong to destroyed objects. Those scripts are missing an " +
                "UnsubscribeFrom (or Dispose) call in OnDisable/OnDestroy.",
                MessageType.Warning);
        }

        if (_info.Count == 0)
        {
            EditorGUILayout.HelpBox("No event has been subscribed to or raised yet.", MessageType.Info);
            return;
        }

        // Widen the label column so handler names aren't truncated. Restored afterwards
        // because labelWidth is shared editor-wide state.
        var previousLabelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = HandlerLabelWidth(previousLabelWidth);

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (var info in _info)
        {
            if (!IsVisible(info)) continue;
            DrawEventType(info);
        }
        EditorGUILayout.EndScrollView();

        EditorGUIUtility.labelWidth = previousLabelWidth;
    }

    private bool IsVisible(EventBus.EventTypeInfo info)
    {
        if (_hideEmpty && info.Handlers.Length == 0) return false;
        return _filter.Length == 0 ||
               info.EventType.Name.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // Wide enough for the longest handler name in an expanded event, but never narrower
    // than the default or wider than 60% of the window, so the value column stays usable.
    private float HandlerLabelWidth(float defaultWidth)
    {
        const float indent = 15f;   // one EditorGUI.indentLevel
        const float padding = 8f;

        var widest = 0f;
        foreach (var info in _info)
        {
            if (!IsVisible(info) || !_expanded.Contains(info.EventType.FullName)) continue;
            foreach (var handler in info.Handlers)
            {
                var width = EditorStyles.label.CalcSize(new GUIContent(DescribeMethod(handler))).x;
                if (width > widest) widest = width;
            }
        }

        var wanted = widest + indent + padding;
        return Mathf.Clamp(wanted, defaultWidth, Mathf.Max(defaultWidth, position.width * 0.6f));
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        _filter = GUILayout.TextField(_filter, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120));
        GUILayout.FlexibleSpace();
        _hideEmpty = GUILayout.Toggle(_hideEmpty, "Hide empty", EditorStyles.toolbarButton);

        if (GUILayout.Button("Expand all", EditorStyles.toolbarButton))
        {
            foreach (var info in _info) _expanded.Add(info.EventType.FullName);
        }
        if (GUILayout.Button("Collapse all", EditorStyles.toolbarButton))
        {
            _expanded.Clear();
        }

        EditorGUILayout.EndHorizontal();
    }

    private void DrawEventType(EventBus.EventTypeInfo info)
    {
        var key = info.EventType.FullName;
        var count = info.Handlers.Length;
        var label = $"{info.EventType.Name}   ({count} subscriber{(count == 1 ? "" : "s")}, raised {info.RaiseCount})";

        var expanded = EditorGUILayout.Foldout(_expanded.Contains(key), label, true);
        if (expanded) _expanded.Add(key);
        else _expanded.Remove(key);

        if (!expanded) return;

        EditorGUI.indentLevel++;
        if (count == 0) EditorGUILayout.LabelField("No subscribers", EditorStyles.miniLabel);
        foreach (var handler in info.Handlers) DrawHandler(handler);
        EditorGUI.indentLevel--;
    }

    private void DrawHandler(Delegate handler)
    {
        // Tooltip shows the full name in case the label is still clipped in a narrow window.
        var methodName = DescribeMethod(handler);
        var name = new GUIContent(methodName, methodName);
        var target = handler.Target;

        if (target is Object unityObject)
        {
            // Unity's == operator reports destroyed objects as null even though the C# reference isn't.
            if (unityObject == null)
            {
                if (_destroyedStyle == null)
                {
                    _destroyedStyle = new GUIStyle(EditorStyles.label);
                    _destroyedStyle.normal.textColor = new Color(0.9f, 0.35f, 0.3f);
                }
                EditorGUILayout.LabelField(name, new GUIContent($"Destroyed {target.GetType().Name}, never unsubscribed"), _destroyedStyle);
                return;
            }

            // Clicking the field pings the subscriber in the Hierarchy/Project window.
            EditorGUILayout.ObjectField(name, unityObject, unityObject.GetType(), true);
            return;
        }

        EditorGUILayout.LabelField(name, new GUIContent(DescribeTarget(target)));
    }

    // "ClassName.Method", or "lambda in ClassName.Method" for compiler-generated handlers.
    private static string DescribeMethod(Delegate handler)
    {
        var method = handler.Method;
        var type = method.DeclaringType;

        if (!IsCompilerGenerated(method.Name) && (type == null || !IsCompilerGenerated(type.Name)))
            return $"{type?.Name}.{method.Name}";

        // Lambdas compile to methods like "<OnEnable>b__3_0", sometimes inside a nested
        // closure class like "<>c__DisplayClass3_0"; the enclosing method's name is in angle brackets.
        var outerMethod = EnclosingName(method.Name) ?? (type != null ? EnclosingName(type.Name) : null) ?? "?";
        var outerType = type;
        while (outerType != null && IsCompilerGenerated(outerType.Name)) outerType = outerType.DeclaringType;
        return $"lambda in {outerType?.Name}.{outerMethod}";
    }

    private static bool IsCompilerGenerated(string name) => name.StartsWith("<", StringComparison.Ordinal);

    // "<OnEnable>b__3_0" -> "OnEnable"; "<>c" -> null.
    private static string EnclosingName(string name)
    {
        var end = name.IndexOf('>');
        return name.StartsWith("<", StringComparison.Ordinal) && end > 1 ? name.Substring(1, end - 1) : null;
    }

    private static string DescribeTarget(object target)
    {
        if (target == null) return "(static)";
        var type = target.GetType();
        return IsCompilerGenerated(type.Name) ? "(lambda)" : type.Name;
    }

    private int CountDestroyedTargets()
    {
        var destroyed = 0;
        foreach (var info in _info)
        {
            foreach (var handler in info.Handlers)
            {
                if (handler.Target is Object unityObject && unityObject == null) destroyed++;
            }
        }
        return destroyed;
    }
}

}
