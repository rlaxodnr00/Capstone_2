using System;
using System.Diagnostics;
using UnityEngine;
using Photon.Pun;

[DisallowMultipleComponent]
public class LayerChangeWatcher : MonoBehaviour
{
    private int lastLayer;

    private void Awake()
    {
        lastLayer = gameObject.layer;
    }

    private void Update()
    {
        if (gameObject.layer != lastLayer)
        {
            LogChange(lastLayer, gameObject.layer);
            lastLayer = gameObject.layer;
        }

        // 자식들 감시
        foreach (Transform t in transform)
        {
            var go = t.gameObject;
            var comp = go.GetComponent<ChildLayerMonitor>();
            if (comp == null) go.AddComponent<ChildLayerMonitor>();
        }
    }

    private void LogChange(int from, int to)
    {
        var pv = GetComponent<PhotonView>();
        string pvInfo = pv != null
            ? $"PhotonView? yes. OwnerActor:{pv.Owner?.ActorNumber.ToString() ?? "null"}, IsMine:{pv.IsMine}, InstData:{FormatInst(pv.InstantiationData)}"
            : "PhotonView? no";

        string stack = new StackTrace(true).ToString();
        string env = Environment.StackTrace;

        UnityEngine.Debug.LogWarning($"[LayerChangeWatcher] '{gameObject.name}' layer {from} -> {to} | frame:{Time.frameCount} time:{Time.time:F3}\n{pvInfo}\nStackTrace:\n{stack}\nEnv.StackTrace:\n{env}");
    }

    private static string FormatInst(object[] inst)
    {
        if (inst == null) return "null";
        try
        {
            return string.Join(", ", Array.ConvertAll(inst, o => o?.ToString() ?? "null"));
        }
        catch
        {
            return "unprintable";
        }
    }

    // 보조 컴포넌트 - 자식의 레이어 변화도 감시
    private class ChildLayerMonitor : MonoBehaviour
    {
        private int last;
        private void Awake() => last = gameObject.layer;
        private void Update()
        {
            if (gameObject.layer != last)
            {
                UnityEngine.Debug.LogWarning($"[LayerChangeWatcher.Child] '{gameObject.name}' layer {last} -> {gameObject.layer} | frame:{Time.frameCount}\nStack:\n{new StackTrace(true)}");
                last = gameObject.layer;
            }
        }
    }
}