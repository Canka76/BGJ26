using BGJ26.Audio;
using BGJ26.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BGJ26.UI
{
    /// <summary>
    /// Start menu: header art, Play, and Exit (behind the shared confirm prompt). Hand-placed
    /// in the Menu scene — this script only wires the buttons; the canvas, header, and buttons
    /// themselves are built and styled in the Editor.
    /// </summary>
    public sealed class StartMenuView : MonoBehaviour
    {
        [SerializeField] private Button _playButton;
        [SerializeField] private Button _exitButton;
        [SerializeField] private ConfirmDialog _confirm;

        private void Awake()
        {
            UnityEngine.Events.UnityAction playClick = () => ShopAudio.PlayEffect("GeneralButtonPress");
            _playButton.onClick.AddListener(playClick);
            _exitButton.onClick.AddListener(playClick);
            _playButton.onClick.AddListener(() => SceneManager.LoadScene(GameScenes.Game));
            _exitButton.onClick.AddListener(() => _confirm.Show("Oyundan çıkılsın mı?", "Çık", GameScenes.Quit));
        }
    }
}
