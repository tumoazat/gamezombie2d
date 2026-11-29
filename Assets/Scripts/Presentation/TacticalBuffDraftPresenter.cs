using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameZombie.Domain.AI;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation component rendering the 3-card Tactical Buff/Debuff selection modal
    /// between campaign stages (Floors 1-1 through 3-3).
    /// Supports both keyboard hotkeys [1], [2], [3] and UI button clicks.
    /// </summary>
    public sealed class TacticalBuffDraftPresenter : MonoBehaviour
    {
        [SerializeField] private GameObject _draftOverlayPanel;
        [SerializeField] private Text _draftHeaderText;
        [SerializeField] private Text _draftMutatorText;
        [SerializeField] private Button[] _cardButtons = new Button[3];
        [SerializeField] private Text[] _cardTitleTexts = new Text[3];
        [SerializeField] private Text[] _cardBuffTexts = new Text[3];
        [SerializeField] private Text[] _cardDebuffTexts = new Text[3];

        private IReadOnlyList<TacticalBuffCard> _currentChoices;
        private Action<TacticalBuffCard> _onCardChosen;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        public void Configure(
            GameObject draftOverlayPanel,
            Text draftHeaderText,
            Text draftMutatorText,
            Button[] cardButtons,
            Text[] cardTitleTexts,
            Text[] cardBuffTexts,
            Text[] cardDebuffTexts)
        {
            _draftOverlayPanel = draftOverlayPanel;
            _draftHeaderText = draftHeaderText;
            _draftMutatorText = draftMutatorText;
            _cardButtons = cardButtons ?? Array.Empty<Button>();
            _cardTitleTexts = cardTitleTexts ?? Array.Empty<Text>();
            _cardBuffTexts = cardBuffTexts ?? Array.Empty<Text>();
            _cardDebuffTexts = cardDebuffTexts ?? Array.Empty<Text>();
            BindButtons();
        }

        private void Awake()
        {
            BindButtons();
            if (_draftOverlayPanel != null && !_isOpen)
            {
                _draftOverlayPanel.SetActive(false);
            }
        }

        private void BindButtons()
        {
            if (_cardButtons == null) return;
            for (int i = 0; i < _cardButtons.Length; i++)
            {
                int idx = i;
                Button btn = _cardButtons[i];
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => SelectCardIndex(idx));
                }
            }
        }

        public void ShowDraftForStage(TacticalStageDefinition stageDef, Action<TacticalBuffCard> onCardChosen)
        {
            if (stageDef == null) return;

            _currentChoices = TacticalCampaignCatalog.BuildDraftChoices(stageDef.FloorIndex, stageDef.GlobalStageIndex);
            _onCardChosen = onCardChosen;
            _isOpen = true;

            if (_draftHeaderText != null)
            {
                _draftHeaderText.text = $"CHON THE DOT BIEN — {stageDef.DisplayName}";
            }

            if (_draftMutatorText != null)
            {
                _draftMutatorText.text = stageDef.MutatorDescription;
            }

            for (int i = 0; i < 3; i++)
            {
                if (i >= _currentChoices.Count) continue;
                TacticalBuffCard card = _currentChoices[i];

                if (_cardTitleTexts != null && i < _cardTitleTexts.Length && _cardTitleTexts[i] != null)
                {
                    _cardTitleTexts[i].text = $"[{i + 1}] {card.Title}";
                }

                if (_cardBuffTexts != null && i < _cardBuffTexts.Length && _cardBuffTexts[i] != null)
                {
                    _cardBuffTexts[i].text = $"BUFF: {card.BuffDescription}";
                }

                if (_cardDebuffTexts != null && i < _cardDebuffTexts.Length && _cardDebuffTexts[i] != null)
                {
                    _cardDebuffTexts[i].text = $"DEBUFF: {card.DebuffDescription}";
                }
            }

            if (_draftOverlayPanel != null)
            {
                _draftOverlayPanel.SetActive(true);
            }

            Time.timeScale = 0f;
        }

        private void Update()
        {
            if (!_isOpen) return;

            try
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad1))
                {
                    SelectCardIndex(0);
                }
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad2))
                {
                    SelectCardIndex(1);
                }
                else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad3))
                {
                    SelectCardIndex(2);
                }
            }
            catch
            {
                // Ignore if legacy input unavailable
            }
        }

        public void SelectCardIndex(int index)
        {
            if (!_isOpen || _currentChoices == null || index < 0 || index >= _currentChoices.Count)
            {
                return;
            }

            TacticalBuffCard chosen = _currentChoices[index];
            _isOpen = false;

            if (_draftOverlayPanel != null)
            {
                _draftOverlayPanel.SetActive(false);
            }

            Time.timeScale = 1f;
            _onCardChosen?.Invoke(chosen);
        }

        private void OnDestroy()
        {
            if (_isOpen && Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }
        }
    }
}
