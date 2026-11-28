using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace BreedingWorld
{
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed partial class GameMenu : MonoBehaviour
    {
        private const string TitleScene = "MainMenu";
        private const double AutosaveInterval = 10 * 60;

        private enum Page { Gameplay, Title, Pause, NewSlots, LoadSlots, ConfirmNew, StarterPairs, ConfirmReturn }

        private static GameMenu instance;
        private static int gameplayEscapeFrame = -1;

        private GameSaveStore saves;
        private FizzNurseryState state;
        private Page page;
        private int currentSlot = -1;
        private int selectedSlot;
        private GameSaveStore.SlotStatus selectedSlotStatus;
        private StarterFizzPair[] starterPairs;
        private readonly List<int> selectedStarterPairs = new();
        private double nextAutosave;
        private double nextSimulationUpdate;
        private bool switchingScene;
        private bool paused;
        private float previousTimeScale;
        private GameObject previousSelection;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            gameplayEscapeFrame = -1;
            openRoomOverlays.Clear();
        }

        internal static bool AllowsGameplayInput =>
            instance == null || instance.page == Page.Gameplay && !instance.switchingScene;

        internal static bool SaveActiveGame() =>
            instance == null || instance.currentSlot < 0 || instance.state == null || instance.SaveCurrent();

        internal static bool UseGameplayEscape()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true ||
                gameplayEscapeFrame == Time.frameCount ||
                !AllowsGameplayInput)
                return false;

            gameplayEscapeFrame = Time.frameCount;
            return true;
        }

        private void Awake()
        {
            if (instance != null)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            saves = new GameSaveStore(Path.Combine(Application.persistentDataPath, "Saves"));
            BuildCanvas();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void Start()
        {
            if (instance == this && pageRoot == null)
                OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void OnDestroy()
        {
            if (instance != this)
                return;

            SceneManager.sceneLoaded -= OnSceneLoaded;
            ResumeTime();
            ReleaseCanvas();
            instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
                return;

            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            switchingScene = false;
            previousSelection = null;
            ResumeTime();
            Show(scene.name == TitleScene ? Page.Title : Page.Gameplay);
        }

        private void Update()
        {
            if (switchingScene)
                return;

            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true && gameplayEscapeFrame != Time.frameCount)
            {
                if (page == Page.Gameplay)
                    OpenPause();
                else
                    Back();
            }

            if (page == Page.Gameplay && state != null && (state.RobotCount > 0 || state.HasBuyerListings) &&
                Time.timeAsDouble >= nextSimulationUpdate)
            {
                nextSimulationUpdate = Time.timeAsDouble + .25;
                state.Synchronize();
            }

            if (page == Page.Gameplay && state != null && Time.timeAsDouble >= nextAutosave)
            {
                nextAutosave += AutosaveInterval;
                if (nextAutosave <= Time.timeAsDouble)
                    nextAutosave = Time.timeAsDouble + AutosaveInterval;
                SaveCurrent();
            }
        }

        private void OpenPause()
        {
            previousSelection = EventSystem.current?.currentSelectedGameObject;
            previousTimeScale = Time.timeScale;
            paused = true;
            Time.timeScale = 0;
            Show(Page.Pause);
        }

        private void ResumeTime()
        {
            if (!paused)
                return;

            paused = false;
            Time.timeScale = previousTimeScale;
        }

        private void Back()
        {
            switch (page)
            {
                case Page.Pause:
                    ResumeTime();
                    Show(Page.Gameplay);
                    if (previousSelection != null && previousSelection.activeInHierarchy)
                        EventSystem.current?.SetSelectedGameObject(previousSelection);
                    previousSelection = null;
                    break;
                case Page.NewSlots:
                    Show(Page.Title);
                    break;
                case Page.LoadSlots:
                    Show(currentSlot < 0 ? Page.Title : Page.Pause);
                    break;
                case Page.ConfirmNew:
                    Show(Page.NewSlots);
                    break;
                case Page.StarterPairs:
                    Show(Page.ConfirmNew);
                    break;
                case Page.ConfirmReturn:
                    Show(Page.Pause);
                    break;
            }
        }

        private void SelectNewSlot(int slot, GameSaveStore.SlotStatus slotStatus)
        {
            selectedSlot = slot;
            selectedSlotStatus = slotStatus;
            Show(Page.ConfirmNew);
        }

        private void OpenStarterSelection()
        {
            starterPairs = StarterFizzPair.CreateChoices();
            selectedStarterPairs.Clear();
            Show(Page.StarterPairs);
        }

        private void StartNewGame()
        {
            if (switchingScene || page != Page.StarterPairs || selectedStarterPairs.Count != StarterFizzPair.SelectionCount)
                return;

            FizzNurseryState fresh = FizzNurseryState.CreateNew(starterPairs[selectedStarterPairs[0]],
                starterPairs[selectedStarterPairs[1]]);
            if (!saves.Write(selectedSlot, GameSaveStore.FirstRoom, fresh))
            {
                SetNotice("Не удалось записать сохранение.", error: true);
                return;
            }

            EnterGame(selectedSlot, GameSaveStore.FirstRoom, fresh);
        }

        private void ContinueLatest()
        {
            int slot = saves.ReadLatest(out GameSaveStore.Save saved);
            if (slot < 0)
            {
                Show(Page.Title);
                SetNotice("Сохранение недоступно.", error: true);
                return;
            }

            LoadSave(slot, saved);
        }

        private void LoadSlot(int slot)
        {
            if (saves.Read(slot, out GameSaveStore.Save saved) != GameSaveStore.SlotStatus.Saved)
            {
                Show(Page.LoadSlots);
                SetNotice("Сохранение недоступно.", error: true);
                return;
            }

            LoadSave(slot, saved);
        }

        private void LoadSave(int slot, GameSaveStore.Save saved)
        {
            FizzNurseryState loaded;
            try
            {
                loaded = FizzNurseryState.Restore(saved.progress);
            }
            catch (InvalidDataException error)
            {
                Debug.LogWarning($"Failed to restore save slot {slot + 1}: {error.Message}");
                SetNotice("Не удалось загрузить сохранение.", error: true);
                return;
            }
            EnterGame(slot, saved.scene, loaded);
        }

        private void EnterGame(int slot, string scene, FizzNurseryState progress)
        {
            currentSlot = slot;
            state = progress;
            FizzNurseryState.UseSession(progress);
            nextAutosave = Time.timeAsDouble + AutosaveInterval;
            ChangeScene(scene);
        }

        private bool SaveCurrent() => saves.Write(currentSlot, SceneManager.GetActiveScene().name, state);

        private void SaveManually()
        {
            bool saved = SaveCurrent();
            SetNotice(saved ? "Прогресс сохранён." : "Не удалось сохранить прогресс.", error: !saved);
        }

        private void ReturnToTitle()
        {
            if (!SaveCurrent())
            {
                SetNotice("Не удалось сохранить прогресс.", error: true);
                return;
            }

            currentSlot = -1;
            state = null;
            FizzNurseryState.UseSession(null);
            ChangeScene(TitleScene);
        }

        private void ChangeScene(string scene)
        {
            switchingScene = true;
            LockPage();
            SceneManager.LoadScene(scene);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
