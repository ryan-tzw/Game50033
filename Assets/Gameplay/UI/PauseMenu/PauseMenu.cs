
namespace Game50033
{
    using UnityEngine;
    using UnityEngine.EventSystems;

    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject _resume;
        [SerializeField] private GameObject _restart;
        [SerializeField] private GameObject _quit;
        private void OnEnable()
        {
            EventSystem.current.SetSelectedGameObject(_resume);
        }
    }
}