using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzNursery
    {
        private const float RobotSpriteHeight = 140;
        private static readonly (RobotTask Task, string Title)[] RobotActions =
        {
            (RobotTask.Water, "Наполнять поилки"),
            (RobotTask.Food, "Наполнять кормушки"),
            (RobotTask.Pet, "Гладить Физзов")
        };

        [SerializeField] private Sprite basicRobotArt, advancedRobotArt;

        private readonly Image[] robotHotspots = new Image[FizzNurseryState.MaxRobotCount];
        private readonly (Button Button, Text Label)[] robotActionButtons = new (Button, Text)[RobotActions.Length];
        private RectTransform robotMenu;
        private Text robotTitle, robotRent, robotTaskLimit, robotPetEffect;
        private Button returnRobot;
        private HelperRobot selectedRobot;

        private void BuildRobotHotspots(Transform tips)
        {
            for (int i = 0; i < robotHotspots.Length; i++)
            {
                int slot = i;
                float x = 1022 + i * 153;
                var robot = SpriteImage(room, $"nursery.robot.{i + 1}",
                    new Rect(x, 778, RobotSpriteHeight, RobotSpriteHeight), basicRobotArt);
                robotHotspots[i] = robot;
                BindHotspot(robot, tips, $"Робот {i + 1}", "Открыть меню задач.", new Vector2(Mathf.Min(x + 70, 1350), 680),
                    () => OpenRobot(slot));
            }
        }

        private void RefreshRobotHotspots()
        {
            for (int i = 0; i < robotHotspots.Length; i++)
            {
                var robot = state.RobotAt(i);
                var hotspot = robotHotspots[i];
                if (robot != null)
                {
                    var art = robot.Level == 1 ? basicRobotArt : advancedRobotArt;
                    hotspot.sprite = art;
                    if (art != null)
                    {
                        // Unity's alpha hit test uses the full texture aspect when preserveAspect is enabled.
                        // Fit the rectangle to the sliced sprite so drawing and hit testing use the same bounds.
                        float width = RobotSpriteHeight * art.rect.width / art.rect.height;
                        hotspot.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                    }
                }
                hotspot.gameObject.SetActive(robot != null);
            }
        }

        private void BuildRobotMenu()
        {
            robotMenu = CreateView(room.parent, "Меню робота");
            var panel = EggUi.Panel(ui, robotMenu, "Задачи робота", new Rect(328, 239, 880, 546));
            robotTitle = ui.Label(panel, "", new Rect(30, 18, 620, 54), 32, Wood, bold: true);
            EggUi.Action(ui, panel, "nursery.robot.close", new Rect(685, 22, 157, 46), "Готово", CloseRobot);
            robotRent = ui.Label(panel, "", new Rect(30, 82, 580, 51), 21, Sage);
            robotTaskLimit = ui.Label(panel, "", new Rect(595, 82, 247, 51), 21, Sage, TextAnchor.MiddleRight);

            for (int i = 0; i < RobotActions.Length; i++)
            {
                var (task, title) = RobotActions[i];
                var row = ui.Block(panel, title, new Rect(30, 144 + i * 99, 812, 88), Linen).rectTransform;
                ui.Label(row, title, new Rect(15, 5, 600, 37), 24, Wood, bold: true);
                string description = task == RobotTask.Water ? "Пополняет поилки при остатке воды до 10%."
                    : task == RobotTask.Food ? "При остатке до 10%. Расходует одну пачку корма." : "";
                var label = ui.Label(row, description, new Rect(15, 42, 590, 40), 19, Sage);
                if (task == RobotTask.Pet)
                    robotPetEffect = label;

                var button = EggUi.Action(ui, row, $"nursery.robot.task.{task.ToString().ToLowerInvariant()}",
                    new Rect(624, 20, 173, 48), "Назначить", () => ToggleRobotTask(task), 19);
                // Apply the tint in the same frame as the background and label when the task limit changes.
                var colors = button.colors;
                colors.fadeDuration = 0;
                button.colors = colors;
                robotActionButtons[i] = (button, button.GetComponentInChildren<Text>());
            }

            returnRobot = EggUi.Action(ui, panel, "nursery.robot.return", new Rect(30, 469, 272, 46),
                "Вернуть из аренды", ReturnRobot, 20);
            robotMenu.gameObject.SetActive(false);
            robotMenu.gameObject.AddComponent<RoomOverlay>();
        }

        private void OpenRobot(int slot)
        {
            state.Synchronize();
            selectedRobot = state.RobotAt(slot);
            if (selectedRobot == null)
                return;

            EventSystem.current?.SetSelectedGameObject(null);
            inventory.SetAvailable(false);
            robotMenu.gameObject.SetActive(true);
            RefreshRobotMenu();
        }

        private void CloseRobot()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            robotMenu.gameObject.SetActive(false);
            inventory.SetAvailable(true);
            selectedRobot = null;
        }

        private void ToggleRobotTask(RobotTask task)
        {
            if (selectedRobot != null)
                state.TrySetRobotTasks(selectedRobot, selectedRobot.Tasks ^ task);
            RefreshRobotMenu();
        }

        private void ReturnRobot()
        {
            if (state.TryReturnRobot(selectedRobot))
                RefreshRobotHotspots();
            CloseRobot();
        }

        private void RefreshRobotMenu()
        {
            if (selectedRobot == null)
                return;
            if (state.RobotAt(selectedRobot.Slot) != selectedRobot)
            {
                CloseRobot();
                return;
            }

            int assigned = FizzNurseryState.RobotTaskCount(selectedRobot.Tasks);
            robotTitle.text = $"Робот {selectedRobot.Slot + 1} · Уровень {selectedRobot.Level}";
            robotRent.text = selectedRobot.Rented
                ? $"Аренда · следующее списание через {EggUi.Timer(state.SecondsUntil(selectedRobot.NextRentAt))}"
                : "В собственности";
            robotTaskLimit.text = $"Задач · {assigned} / {selectedRobot.Level}";
            robotPetEffect.text = $"Самому несчастному Физзу +{selectedRobot.Level * 5}% счастья раз в 2 мин.";
            returnRobot.gameObject.SetActive(selectedRobot.Rented);
            for (int i = 0; i < RobotActions.Length; i++)
            {
                bool active = (selectedRobot.Tasks & RobotActions[i].Task) != 0;
                var action = robotActionButtons[i];
                action.Button.interactable = active || assigned < selectedRobot.Level;
                action.Button.image.color = active ? Wood : action.Button.interactable ? Sage : PaleSage;
                action.Label.color = action.Button.interactable ? Paper : Wood;
                action.Label.text = active ? "✓ Назначено" : "Назначить";
            }
        }
    }
}
