using UnityEngine;

namespace AngryKoala.Services.Tests
{
    public sealed class UnmanagedPlayModeTestService : MonoBehaviour, IPlayModeTestService
    {
        public void Register()
        {
            ServiceLocator.Register<IPlayModeTestService>(this);
        }

        public void Deregister()
        {
            ServiceLocator.Deregister<IPlayModeTestService>(this);
        }
    }
}
