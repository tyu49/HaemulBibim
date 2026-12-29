using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class KHGLandingPreview
{
    // Test shortcut only. Uses the existing shop, prices, inventory and server validation.
    void TickShopTestShortcut()
    {
        if ((!Application.isEditor && !Debug.isDebugBuild) || !IsSpawned || !turns ||
            !turns.IsMyTurn || Keyboard.current == null || !Keyboard.current.tKey.wasPressedThisFrame) return;
        double now = NetworkManager.ServerTime.Time;
        if (!string.IsNullOrEmpty(decisionTitle) && now < decisionUntil ||
            !string.IsNullOrEmpty(facilityText) && now < facilityUntil ||
            overlay && overlay.activeSelf && now < hideAt) return;
        RequestTestShopRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void RequestTestShopRpc(RpcParams rpc = default)
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        ulong actor = rpc.Receive.SenderClientId;
        if (!CanUseItems(actor) || decisions.Count > 0) return;
        OpenShop(actor);
    }
}
