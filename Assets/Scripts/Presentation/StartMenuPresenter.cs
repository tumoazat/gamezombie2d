using UnityEngine;
using UnityEngine.UI;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Controls the Start Menu overlay shown when entering Play Mode,
    /// pausing simulation until the player clicks Start or presses Enter/Space.
    /// </summary>
    public sealed class StartMenuPresenter : MonoBehaviour
    {
        [SerializeField] private GameObject _startMenuPanel;
        [SerializeField] private Button _startButton;
        [SerializeField] private Text _subtitleText;

        private bool _hasStarted;

        public void Configure(GameObject startMenuPanel, Button startButton, Text subtitleText = null)
        {
            _startMenuPanel = startMenuPanel;
            _startButton = startButton;
            _subtitleText = subtitleText;
        }

        private void Awake()
        {
            if (_startMenuPanel != null)
            {
                _startMenuPanel.SetActive(true);
                Time.timeScale = 0f;
            }
            else
            {
                _hasStarted = true;
            }

            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(StartGame);
                _startButton.onClick.AddListener(StartGame);
            }
        }

        private void Update()
        {
            if (_hasStarted) return;

            if (UnityEngine.Input.GetKeyDown(KeyCode.Return) ||
                UnityEngine.Input.GetKeyDown(KeyCode.KeypadEnter) ||
                UnityEngine.Input.GetKeyDown(KeyCode.Space))
            {
                StartGame();
            }
        }

        public void StartGame()
        {
            if (_hasStarted) return;
            _hasStarted = true;

            if (_startMenuPanel != null)
            {
                _startMenuPanel.SetActive(false);
            }

            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            if (Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }
        }
    }
}
