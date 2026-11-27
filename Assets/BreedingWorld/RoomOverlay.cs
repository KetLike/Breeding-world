using UnityEngine;

namespace BreedingWorld
{
    [DisallowMultipleComponent]
    internal sealed class RoomOverlay : MonoBehaviour
    {
        private void OnEnable() => GameMenu.SetRoomOverlayOpen(this, true);
        private void OnDisable() => GameMenu.SetRoomOverlayOpen(this, false);
    }
}
