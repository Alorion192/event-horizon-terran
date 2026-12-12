using Gui.Windows;
using System;
using Services.Gui;
using Services.Localization;
using Services.Messenger;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace Gui.Exploration
{
    [RequireComponent(typeof(AnimatedWindow))]
    public class ScanningPanel : MonoBehaviour
    {
        [SerializeField] private float _cooldown = 10;
        [SerializeField] private Image _progressImage;
        [SerializeField] private Text _statusLabel;

        [Inject] private readonly ILocalization _localization;

        [Inject]
        private void Initialize(IMessenger messenger)
        {
            messenger.AddListener<int>(EventType.PlayerShipUndocked, OnPlayerUndocked);
        }

        public void InitializeWindow(WindowArgs args)
        {
            _window = GetComponent<AnimatedWindow>();
            _elapsedTime = 0;
            _progressImage.fillAmount = 0;
            _hasTarget = args.TryGet(0, out _stationId);
            args.TryGet(2, out _isBlocked);
            _normalLabel = _localization.GetString(args.TryGet<string>(1, out var label) ? label : "$ExtractionLabel");
            _pausedLabel = _isBlocked != null ? _localization.GetString("$SulfurSamplingPaused") : string.Empty;
            _paused = _isBlocked?.Invoke() == true;
            UpdateLabel();
        }

        private void OnPlayerUndocked(int stationId)
        {
            if (isActiveAndEnabled && (!_hasTarget || _stationId == stationId))
                _window?.Close(WindowExitCode.Cancel);
        }

        private void Update()
        {
            if (_window == null || !_window.IsVisible)
                return;

            bool paused = _isBlocked?.Invoke() == true;
            if (paused != _paused)
            {
                _paused = paused;
                UpdateLabel();
            }
            if (paused)
                return;

            _elapsedTime += Time.deltaTime;
            _progressImage.fillAmount = Mathf.Clamp01(_elapsedTime / _cooldown);

            if (_elapsedTime < _cooldown)
                return;

            _window.Close(WindowExitCode.Ok);
        }

        private void UpdateLabel()
        {
            if (_statusLabel != null)
                _statusLabel.text = _paused ? _pausedLabel : _normalLabel;
        }

        private Func<bool> _isBlocked;
        private string _normalLabel;
        private string _pausedLabel;
        private int _stationId;
        private bool _hasTarget;
        private bool _paused;
        private float _elapsedTime;
        private AnimatedWindow _window;

    }
}
