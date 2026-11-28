using UnityEngine;
using UnityEngine.UI;
using static BreedingWorld.EggUi;
using static BreedingWorld.NurseryUI;

namespace BreedingWorld
{
    public sealed partial class FizzShopView
    {
        private const int AwardStandSlots = FizzNurseryState.AwardStandSlots;
        private const int StandWidth = 128, StandHeight = 96;
        private readonly Button[] awardStandSlots = new Button[AwardStandSlots];
        private readonly (Button Button, Text Team)[] awardStandChoices =
            new (Button, Text)[TeamExhibition.Classes.Count];
        private Texture2D awardStandArt;
        private Texture2D[] awardCupArt;
        private RawImage[] roomCups, menuCups;
        private RectTransform roomAwardStand, awardStandPage;
        private Text awardStandSlotLabel, awardStandEmpty, awardStandNotice;
        private Button hideAwardCup;
        private int awardStandSlot;
        private bool awardStandSaveFailed;

        private void BuildAwardStand()
        {
            awardStandArt = MakeAwardStandArt();
            awardCupArt = new[]
            {
                MakeAwardCup("Городской кубок", 0x673a26, 0xffd3a0, 0xbc763d, 0x8f4c30),
                MakeAwardCup("Региональный кубок", 0x414941, 0xe7edd7, 0x9fae9d, 0x49695a),
                MakeAwardCup("Кубок чемпионата", 0x65421f, 0xffe58b, 0xdfa640, 0xa05d22)
            };

            roomAwardStand = CanvasView(reception, "Стенд наград в приёмной", 3);
            var mount = ui.Button(roomAwardStand, "reception.award-stand", new Rect(369, 292, 250, 211),
                Color.clear, OpenAwardStand);
            roomCups = BuildAwardStandDisplay(mount.transform, new Rect(0, 0, 250, 187.5f), false);
            var plaque = ui.Block(mount.transform, "Табличка", new Rect(65, 180, 120, 25), Wood, false);
            plaque.raycastTarget = true;
            mount.targetGraphic = plaque;
            ui.Label(plaque.transform, "Награды", new Rect(0, 0, 120, 25), 16, Paper, TextAnchor.MiddleCenter, true);

            awardStandPage = Place(view, "Стенд наград", ViewBounds);
            var panel = Panel(ui, awardStandPage, "Стенд наград", new Rect(195, 163, 1146, 712));
            ui.Label(panel, "Стенд наград", new Rect(30, 14, 800, 60), 35, Wood, bold: true);
            Action(ui, panel, "award-stand.close", new Rect(959, 21, 149, 48), "Готово", CloseAwardStand);

            ui.Label(panel, "Места для сертификатов", new Rect(32, 79, 576, 30), 19, Sage, TextAnchor.MiddleCenter);
            menuCups = BuildAwardStandDisplay(panel, new Rect(32, 110, 576, 432), true);
            ui.Label(panel, "Крючки для медалей", new Rect(32, 537, 576, 34), 19, Sage, TextAnchor.MiddleCenter);
            ui.Label(panel, "Выберите место на полке, затем кубок из списка.",
                new Rect(32, 585, 576, 63), 20, Wood, TextAnchor.MiddleCenter);

            awardStandSlotLabel = ui.Label(panel, "", new Rect(638, 83, 470, 48), 24, Wood, bold: true);
            awardStandEmpty = ui.Label(panel, "Кубок можно выставить после первой победы в классе.",
                new Rect(638, 151, 454, 62), 20, Sage, TextAnchor.UpperLeft);
            for (int i = 0; i < awardStandChoices.Length; i++)
            {
                int cup = i;
                var choice = ui.Button(panel, $"award-stand.cup.{i}", new Rect(638, 142 + i * 92, 470, 81),
                    Linen, () => ChangeDisplayedCup(cup));
                ui.Picture(choice.transform, "Кубок", new Rect(10, 9, 61, 61), awardCupArt[i]);
                ui.Label(choice.transform, awardCupArt[i].name, new Rect(80, 4, 377, 35), 22, Wood, bold: true);
                var team = ui.Label(choice.transform, "", new Rect(80, 39, 377, 35), 18, Sage);
                team.resizeTextForBestFit = true;
                team.resizeTextMinSize = 12;
                team.resizeTextMaxSize = 18;
                awardStandChoices[i] = (choice, team);
            }
            hideAwardCup = Action(ui, panel, "award-stand.hide", new Rect(638, 431, 470, 46),
                "Оставить место пустым", () => ChangeDisplayedCup(-1), 20);
            awardStandNotice = ui.Label(panel, "", new Rect(638, 578, 470, 65), 19, Wood);
            RefreshAwardStand();
        }

        private RawImage[] BuildAwardStandDisplay(Transform parent, Rect bounds, bool interactive)
        {
            var picture = ui.Picture(parent, "Полка с рамками и крючками", bounds, awardStandArt);
            picture.raycastTarget = !interactive;
            var board = picture.rectTransform;
            var cups = new RawImage[AwardStandSlots];
            float scale = bounds.width / StandWidth;
            for (int i = 0; i < cups.Length; i++)
            {
                int slot = i;
                float center = AwardSlotCenter(slot);
                if (interactive)
                {
                    awardStandSlots[i] = ui.Button(board, $"award-stand.slot.{i}",
                        new Rect((center - 17) * scale, 41 * scale, 34 * scale, 33 * scale), Paper,
                        () => SelectAwardStandSlot(slot));
                }
                cups[i] = ui.Picture(board, "Кубок на полке", new Rect((center - 14) * scale, 44 * scale,
                    28 * scale, 28 * scale));
                if (interactive)
                {
                    ui.Label(awardStandSlots[i].transform, (i + 1).ToString(), new Rect(1, 1, 22, 22),
                        16, Wood, TextAnchor.MiddleCenter, true);
                }
            }
            return cups;
        }

        private void OpenAwardStand()
        {
            ShowComputerPage(ComputerPage.AwardStand);
            inventory.SetAvailable(false);
            view.gameObject.SetActive(true);
            RefreshAwardStand();
        }

        private void SelectAwardStandSlot(int slot)
        {
            awardStandSlot = slot;
            RefreshAwardStand();
        }

        private void ChangeDisplayedCup(int cup)
        {
            if (!state.TrySetDisplayedExhibitionCup(awardStandSlot, cup))
                return;

            awardStandSaveFailed = !GameMenu.SaveActiveGame();
            RefreshAwardStand();
        }

        private void CloseAwardStand()
        {
            if (awardStandSaveFailed)
            {
                awardStandSaveFailed = !GameMenu.SaveActiveGame();
                RefreshAwardStand();
                if (awardStandSaveFailed)
                    return;
            }
            Close();
        }

        private void RefreshAwardStand()
        {
            for (int i = 0; i < AwardStandSlots; i++)
            {
                int cup = state.DisplayedExhibitionCup(i);
                Texture2D picture = cup >= 0 ? awardCupArt[cup] : null;
                SetPicture(roomCups[i], picture);
                SetPicture(menuCups[i], picture);
                awardStandSlots[i].image.color = i == awardStandSlot
                    ? new Color(.98f, .84f, .54f, .52f) : new Color(.98f, .84f, .54f, .11f);
            }

            int displayed = state.DisplayedExhibitionCup(awardStandSlot);
            awardStandSlotLabel.text = $"Место {awardStandSlot + 1} · " +
                (displayed < 0 ? "пусто" : awardCupArt[displayed].name);
            awardStandEmpty.gameObject.SetActive(!state.HasExhibitionCup(0));
            hideAwardCup.gameObject.SetActive(displayed >= 0);
            int earnedCups = 0;
            for (int i = 0; i < awardStandChoices.Length; i++)
            {
                var choice = awardStandChoices[i];
                bool awarded = state.HasExhibitionCup(i);
                choice.Button.gameObject.SetActive(awarded);
                choice.Button.image.color = i == displayed ? Chosen : Linen;
                if (awarded)
                {
                    earnedCups++;
                    choice.Team.text = string.Join(", ", state.ExhibitionCupTeam(i));
                }
            }
            ((RectTransform)hideAwardCup.transform).anchoredPosition = new Vector2(638, -(150 + earnedCups * 92));

            awardStandNotice.text = awardStandSaveFailed
                ? "Не удалось сохранить расстановку. Попробуем снова при закрытии." : "";
        }

        private static int AwardSlotCenter(int slot) => 25 + slot * 39;

        private static Texture2D MakeAwardStandArt()
        {
            var pixels = new Color32[StandWidth * StandHeight];
            Color dark = Hex(0x68482f), wood = Hex(0x996b42), light = Hex(0xbd8957), brass = Hex(0xe0b477);
            Fill(4, 6, 121, 87, new Color32(88, 53, 25, 70));
            Fill(3, 4, 122, 86, dark);
            Fill(5, 6, 118, 82, wood);
            Fill(6, 6, 116, 2, light);
            Fill(8, 9, 112, 63, Hex(0xb68759));
            Fill(8, 10, 112, 1, Hex(0xc99a66));
            Fill(8, 39, 112, 2, wood);
            Fill(9, 45, 110, 1, Hex(0xc29463));
            Fill(9, 60, 110, 1, Hex(0xad7c50));
            Fill(1, 72, 126, 9, dark);
            Fill(2, 73, 124, 3, light);
            Fill(2, 76, 124, 3, wood);
            for (int i = 0; i < AwardStandSlots; i++)
            {
                int center = AwardSlotCenter(i);
                Fill(center - 14, 13, 28, 23, dark);
                Fill(center - 13, 14, 26, 21, light);
                Fill(center - 11, 16, 22, 17, Hex(0x966e49));
                Fill(center - 3, 14, 6, 3, brass);
                Fill(center - 11, 70, 22, 2, Hex(0x8e623c));
                Fill(center - 2, 81, 5, 9, dark);
                Fill(center - 1, 82, 2, 7, brass);
                Fill(center, 89, 5, 2, brass);
                Fill(center + 3, 86, 2, 4, brass);
            }

            var texture = new Texture2D(StandWidth, StandHeight, TextureFormat.RGBA32, false)
            {
                name = "Стенд наград", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;

            void Fill(int x, int y, int width, int height, Color32 color)
            {
                for (int row = y; row < y + height; row++)
                for (int column = x; column < x + width; column++)
                    pixels[(StandHeight - 1 - row) * StandWidth + column] = color;
            }
        }

        private static Texture2D MakeAwardCup(string title, int outline, int highlight, int bowl, int emblem) =>
            MakePixelIcon(title, new[]
            {
                "...ggggggg...", ".gghhhhhhhgg.", ".g.gyyyyyg.g.", ".g.gyhyyyg.g.", "..ggyyeyygg..",
                "....gyyyg....", ".....gyg.....", "......g......", "......g......", ".....ggg.....",
                "....ghhhg....", "....ggggg...."
            }, ".ghye", new[] { Color.clear, Hex(outline), Hex(highlight), Hex(bowl), Hex(emblem) });

        private void ReleaseAwardStand()
        {
            if (roomAwardStand != null)
                Destroy(roomAwardStand.parent.gameObject);
            Destroy(awardStandArt);
            if (awardCupArt != null)
            {
                foreach (Texture2D cup in awardCupArt)
                    Destroy(cup);
            }
        }
    }
}
