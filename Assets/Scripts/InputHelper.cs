using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public static class InputHelper
{
    public static bool IsGamepadLastUsed()
    {
        if (Gamepad.current == null) return false;

        double lastGamepadTime = Gamepad.current.lastUpdateTime;
        double lastMouseTime = Mouse.current != null ? Mouse.current.lastUpdateTime : 0.0;
        double lastKeyboardTime = Keyboard.current != null ? Keyboard.current.lastUpdateTime : 0.0;

        return lastGamepadTime >= lastMouseTime && lastGamepadTime >= lastKeyboardTime;
    }

    public static string GetBindingString(string actionName, InputBinding.DisplayStringOptions options = InputBinding.DisplayStringOptions.DontIncludeInteractions)
    {
        InputAction action = InputSystem.actions.FindAction(actionName);
        if (action == null) return "";

        bool isGamepad = IsGamepadLastUsed();
        
        for (int i = 0; i < action.bindings.Count; i++)
        {
            var binding = action.bindings[i];
            if (binding.isComposite) continue;

            bool isGamepadBinding = binding.effectivePath.Contains("<Gamepad>");
            bool isKeyboardBinding = binding.effectivePath.Contains("<Keyboard>") || binding.effectivePath.Contains("<Mouse>");

            if ((isGamepad && isGamepadBinding) || (!isGamepad && isKeyboardBinding))
            {
                return KeyName(action.GetBindingDisplayString(i, options));
            }
        }

        // Fallback to default binding display string if no specific match found
        return KeyName(action.GetBindingDisplayString(options));
    }

    // The input system's own names for keys and buttons, which it only has in English: those with a translation.
    // Letters, LB, RT, Esc and the like are the same everywhere.
    private static readonly Dictionary<string, string> KeyIds = new Dictionary<string, string>
    {
        { "LMB", "LMB" },
        { "RMB", "RMB" },
        { "MMB", "MMB" },
        { "Space", "Space" },
        { "Shift", "Shift" },
        { "Left Shift", "LShift" },
        { "Right Shift", "RShift" },
        { "Left Control", "LCtrl" },
        { "Right Control", "RCtrl" },
        { "Left Alt", "LAlt" },
        { "Right Alt", "RAlt" },
        { "Enter", "Enter" },
        { "Backspace", "Backspace" },
        { "Delete", "Delete" },
        { "Caps Lock", "Caps" },
        { "Up", "Up" },
        { "Down", "Down" },
        { "Left", "Left" },
        { "Right", "Right" },
        { "Up Arrow", "UpArrow" },
        { "Down Arrow", "DownArrow" },
        { "Left Arrow", "LeftArrow" },
        { "Right Arrow", "RightArrow" },
        { "D-Pad", "DPad" },
        { "Left Stick Press", "LStick" },
        { "Right Stick Press", "RStick" },
    };

    /// <summary>A binding's display string ("Hold F", "LMB", "D-Pad/Up") in the player's language.</summary>
    public static string KeyName(string display)
    {
        if (string.IsNullOrEmpty(display)) return display;
        const string hold = "Hold ";
        if (display.StartsWith(hold)) return MetaUi.L("Meta_Key_Hold", KeyName(display.Substring(hold.Length)));

        string[] parts = display.Split('/');
        for (int i = 0; i < parts.Length; i++)
            if (KeyIds.TryGetValue(parts[i], out string id)) parts[i] = MetaUi.L("Meta_Key_" + id);
        return string.Join("/", parts);
    }
}