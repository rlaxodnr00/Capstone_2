using System.Collections.Generic;
using UnityEngine;

public static class CF_EnvUI {
    // 실제 UI 매니저와 연결하기 전까지는 로그만
    private static readonly Dictionary<string, int> _icons = new();

    public static void UpdateIcon(string id, int remainingTurns) {
        _icons[id] = remainingTurns;
        Debug.Log($"[EnvUI] {id} : {remainingTurns}T left");
    }

    public static void Clear(string id) {
        if (_icons.Remove(id)) Debug.Log($"[EnvUI] Clear {id}");
    }
}
