using System;
using TetoPet.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace TetoPet.Game
{
    /// <summary>
    /// The screen UI: needs and health on top, the tool bar at the bottom, a hint line, the tracking banner,
    /// and the naming, death and settings panels. Reads the game state every frame; buttons call the game.
    /// Interactions are blocked while a panel is open or tracking is lost.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [SerializeField] PetController controller;
        [SerializeField] PetLifecycle lifecycle;
        [SerializeField] PetInteraction interaction;
        [SerializeField] HabitatPlacement placement;
        [SerializeField] AudioManager audioManager;
        [SerializeField] FloorGrid floorGrid;

        [Header("HUD")]
        [SerializeField] GameObject hud;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text ageText;
        [Tooltip("Hunger, energy, fun, cleanliness.")]
        [SerializeField] Image[] needFills = new Image[4];
        [SerializeField] Image healthFill;
        [SerializeField] RectTransform heart;

        [Header("Buttons")]
        [SerializeField] GameObject toolbar;
        [Tooltip("In Tool order: hand, baguette, sponge, pear.")]
        [SerializeField] Button[] toolButtons = new Button[4];
        [SerializeField] Button lampButton;
        [SerializeField] Image lampIcon;
        [SerializeField] Sprite sleepSprite;
        [SerializeField] Sprite wakeSprite;
        [SerializeField] Button moveButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Color toolColor = Color.white;
        [SerializeField] Color selectedToolColor = new Color(1f, 0.82f, 0.86f);

        [Header("Hints")]
        [SerializeField] GameObject hint;
        [SerializeField] TMP_Text hintText;
        [SerializeField] RectTransform scanIcon;

        [Header("Tracking")]
        [SerializeField] GameObject trackingBanner;
        [SerializeField] TMP_Text trackingText;

        [Header("Naming")]
        [SerializeField] GameObject namingPanel;
        [SerializeField] TMP_InputField nameInput;
        [SerializeField] Button hatchButton;

        [Header("Death")]
        [SerializeField] GameObject deathPanel;
        [SerializeField] TMP_Text deathTitle;
        [SerializeField] TMP_Text deathText;
        [SerializeField] Button adoptButton;
        [SerializeField] float deathPanelDelay = 2.5f;

        [Header("Settings")]
        [SerializeField] GameObject settingsPanel;
        [SerializeField] Button closeSettingsButton;
        [SerializeField] Slider musicSlider;
        [SerializeField] Slider sfxSlider;
        [SerializeField] Toggle gridToggle;
        [SerializeField] TMP_Text creditsText;
        [SerializeField] TextAsset credits;
        [SerializeField] Toggle fastTimeToggle;
        [SerializeField] Button skipHourButton;
        [SerializeField] Button needsLowButton;
        [SerializeField] Button killButton;
        [SerializeField] Button resetButton;

        float toolHintUntil;
        float deadSince = -1f;

        void Awake()
        {
            for (int i = 0; i < toolButtons.Length; i++)
            {
                var tool = (Tool)i;
                toolButtons[i].onClick.AddListener(() => { Click(); interaction.SelectTool(tool); toolHintUntil = Time.time + 4f; });
            }
            lampButton.onClick.AddListener(ToggleLamp);
            moveButton.onClick.AddListener(() => { Click(); placement.BeginPlacement(); });
            settingsButton.onClick.AddListener(() => { Click(); settingsPanel.SetActive(true); });
            closeSettingsButton.onClick.AddListener(() => { Click(); settingsPanel.SetActive(false); });
            hatchButton.onClick.AddListener(Hatch);
            nameInput.onSubmit.AddListener(_ => Hatch());
            adoptButton.onClick.AddListener(() => { Click(); lifecycle.AdoptNew(); });

            musicSlider.onValueChanged.AddListener(v => audioManager.MusicVolume = v);
            sfxSlider.onValueChanged.AddListener(v => audioManager.SfxVolume = v);
            gridToggle.onValueChanged.AddListener(on => { Click(); floorGrid.Visible = on; });
            fastTimeToggle.onValueChanged.AddListener(on => controller.timeScale = on ? 60f : 1f);
            skipHourButton.onClick.AddListener(() => { Click(); controller.SkipHours(1f); });
            needsLowButton.onClick.AddListener(() => { Click(); controller.SetNeedsLow(); });
            killButton.onClick.AddListener(() => { Click(); controller.Kill(); settingsPanel.SetActive(false); });
            resetButton.onClick.AddListener(() => { Click(); controller.StartOver(); settingsPanel.SetActive(false); });

            if (credits != null) creditsText.text = credits.text;
        }

        void Start()
        {
            musicSlider.SetValueWithoutNotify(audioManager.MusicVolume);
            sfxSlider.SetValueWithoutNotify(audioManager.SfxVolume);
            gridToggle.SetIsOnWithoutNotify(floorGrid.Visible);
            fastTimeToggle.SetIsOnWithoutNotify(controller.timeScale > 1f);
            settingsPanel.SetActive(false);
            namingPanel.SetActive(false);
            deathPanel.SetActive(false);
        }

        void Click() => audioManager.Click();

        void Hatch()
        {
            if (lifecycle.Phase != LifePhase.Naming) return;
            Click();
            lifecycle.Hatch(nameInput.text);
        }

        void ToggleLamp()
        {
            Click();
            var sim = controller.Sim;
            if (!sim.IsAlive) return;
            if (sim.IsAsleep) sim.Wake();
            else sim.Sleep();
        }

        void Update()
        {
            var sim = controller.Sim;
            var phase = lifecycle.Phase;
            bool placed = placement.IsPlaced;
            bool trackingLost = UpdateTracking();

            // Panels
            bool naming = placed && phase == LifePhase.Naming;
            if (naming && !namingPanel.activeSelf) nameInput.SetTextWithoutNotify(string.IsNullOrEmpty(nameInput.text) ? "Teto" : nameInput.text);
            namingPanel.SetActive(naming);
            if (phase == LifePhase.Dead) { if (deadSince < 0f) deadSince = Time.time; }
            else deadSince = -1f;
            bool showDeath = placed && phase == LifePhase.Dead && Time.time - deadSince >= deathPanelDelay;
            if (showDeath && !deathPanel.activeSelf) FillDeath(sim.State);
            deathPanel.SetActive(showDeath);

            interaction.Blocked = trackingLost || settingsPanel.activeSelf || naming;

            // HUD
            bool alive = phase == LifePhase.Alive && placed;
            hud.SetActive(alive || phase == LifePhase.Dead && placed);
            toolbar.SetActive(alive);
            moveButton.gameObject.SetActive(placed);
            if (hud.activeSelf) UpdateHud(sim);

            UpdateHint(sim, phase, placed);
        }

        bool UpdateTracking()
        {
            // Only while AR runs (not in the Editor without a device)
            if (ARSession.state < ARSessionState.SessionInitializing || ARSession.state == ARSessionState.SessionTracking)
            {
                trackingBanner.SetActive(false);
                return false;
            }
            trackingBanner.SetActive(true);
            trackingText.text = ARSession.notTrackingReason switch
            {
                NotTrackingReason.Initializing => "Starting the camera...",
                NotTrackingReason.Relocalizing => "Finding the room again...",
                NotTrackingReason.InsufficientLight => "It's too dark here. Turn on a light?",
                NotTrackingReason.InsufficientFeatures => "Point the camera at something with more detail",
                NotTrackingReason.ExcessiveMotion => "Slow down a little!",
                NotTrackingReason.CameraUnavailable => "The camera is busy with another app",
                _ => "Looking around...",
            };
            return true;
        }

        void UpdateHud(PetSimulation sim)
        {
            var s = sim.State;
            nameText.text = s.name;
            ageText.text = FormatAge(s.ageSeconds);
            var needs = sim.Needs;
            for (int i = 0; i < needFills.Length && i < needs.Length; i++)
            {
                needFills[i].fillAmount = Mathf.MoveTowards(needFills[i].fillAmount, needs[i].Value / 100f, Time.deltaTime * 0.5f);
                // a low bar blinks
                float a = needs[i].Value < controller.Config.lowNeedThreshold && sim.IsAlive ? 0.6f + 0.4f * Mathf.Sin(Time.time * 6f) : 1f;
                var c = needFills[i].color;
                c.a = a;
                needFills[i].color = c;
            }
            healthFill.fillAmount = s.health / 100f;
            float beat = sim.IsAlive && sim.IsLosingHealth ? 1f + 0.12f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 5f)), 8f) : 1f;
            heart.localScale = Vector3.one * beat;

            for (int i = 0; i < toolButtons.Length; i++)
                toolButtons[i].image.color = i == (int)interaction.CurrentTool ? selectedToolColor : toolColor;
            lampIcon.sprite = sim.IsAsleep ? wakeSprite : sleepSprite;
        }

        void UpdateHint(PetSimulation sim, LifePhase phase, bool placed)
        {
            string text = null;
            bool scanning = false;
            if (!placed)
            {
                scanning = !placement.HasTarget;
                text = placement.HasTarget ? "Tap to place the rug here" : "Move your phone slowly to find the floor or a table";
            }
            else if (phase == LifePhase.Unborn) text = "A delivery for you! Tap the box";
            else if (phase == LifePhase.Alive)
            {
                if (Time.time < toolHintUntil)
                {
                    text = interaction.CurrentTool switch
                    {
                        Tool.Hand => "Tap Teto to pet her",
                        Tool.Baguette => "Bring the baguette to her mouth",
                        Tool.Sponge => "Rub Teto or the crumbs with the sponge",
                        _ => "Swipe to throw the pear",
                    };
                }
                else if (sim.IsAsleep) text = sim.State.passedOut ? "She passed out from exhaustion..." : "Shh... she's sleeping";
                else
                {
                    text = sim.Mood switch
                    {
                        PetMood.Hungry => "She's hungry!",
                        PetMood.Tired => "She's sleepy: turn off the lamp",
                        PetMood.Bored => "She's bored: throw her the pear",
                        PetMood.Dirty => "She needs a wash",
                        PetMood.Sick => "She's not feeling well...",
                        _ => null,
                    };
                }
            }
            hint.SetActive(text != null);
            if (text != null) hintText.text = text;
            scanIcon.gameObject.SetActive(scanning);
            if (scanning) scanIcon.localRotation = Quaternion.Euler(0f, 0f, 15f * Mathf.Sin(Time.time * 2.5f));
        }

        void FillDeath(PetState s)
        {
            deathTitle.text = $"{s.name} has passed away";
            string cause = s.deathCause switch
            {
                DeathCause.Starved => "She was too hungry.",
                DeathCause.Lonely => "She was too lonely.",
                DeathCause.Dirty => "She got too dirty and fell ill.",
                _ => "",
            };
            deathText.text = $"She lived {FormatAge(s.ageSeconds)}.\n{cause}";
        }

        static string FormatAge(double seconds)
        {
            var t = TimeSpan.FromSeconds(seconds);
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays} d {t.Hours} h";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours} h {t.Minutes} min";
            return $"{Math.Max(0, t.Minutes)} min";
        }
    }
}
