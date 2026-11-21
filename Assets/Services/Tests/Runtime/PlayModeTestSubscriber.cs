using UnityEngine;

namespace AngryKoala.Services.Tests
{
    public sealed class PlayModeTestSubscriber : MonoBehaviour
    {
        private int _callCount;
        public int CallCount => _callCount;

        public void WaitForService()
        {
            ServiceLocator.WhenRegistered<IPlayModeTestService>(HandleServiceRegistered);
        }

        private void HandleServiceRegistered(IPlayModeTestService service)
        {
            _callCount++;
        }
    }
}
