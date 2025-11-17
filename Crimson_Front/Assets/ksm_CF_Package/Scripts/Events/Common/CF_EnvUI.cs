using System.Collections.Generic;
using UnityEngine;

public static class CF_EnvUI {
    private static readonly Dictionary<string, int> _icons = new();
    private static CF_BattleUIController _controller;

    public static void BindUI(CF_BattleUIController controller) {
        _controller = controller;

        if (_controller == null)
        {
            return;
        }

        foreach (var kvp in _icons)
        {
            _controller.UpdateEnvironmentEffect(kvp.Key, kvp.Value);
        }
    }

    public static void UpdateIcon(string id, int remainingTurns) {
        _icons[id] = remainingTurns;
        Debug.Log($"[EnvUI] {id} : {remainingTurns}T left");
        _controller?.UpdateEnvironmentEffect(id, remainingTurns);
    }

    public static void Clear(string id) {
        if (_icons.Remove(id)) {
            Debug.Log($"[EnvUI] Clear {id}");
            _controller?.ClearEnvironmentEffect(id);
        }
    }
}
