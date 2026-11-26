using System;
using System.Collections.Generic;
using System.Linq;
using MCPForUnity.Editor.Helpers;
using MCPForUnity.Editor.Tools;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BreedingWorld.Editor
{
    [McpForUnityTool("breeding_world_ui", Description =
        "Inspect and click Breeding World's Game UI in Play Mode without moving the system cursor. "
        + "Call state to find button IDs, labels, positions, and which buttons are available.")]
    public static class BreedingWorldUiTool
    {
        public sealed class Parameters
        {
            [ToolParameter("Operation: state or click.")]
            public string action { get; set; }

            [ToolParameter("Button ID from state. For click, supply id or an x/y pair.", Required = false)]
            public string id { get; set; }

            [ToolParameter("Horizontal Game View coordinate from 0 (left) to 1 (right).", Required = false)]
            public double? x { get; set; }

            [ToolParameter("Vertical Game View coordinate from 0 (top) to 1 (bottom).", Required = false)]
            public double? y { get; set; }
        }

        public static object HandleCommand(JObject args)
        {
            string action = args?["action"]?.Value<string>();
            if (action != "state" && action != "click")
                return new ErrorResponse("Use action 'state' or 'click'.");

            if (!EditorApplication.isPlaying)
                return new ErrorResponse("Open the Laboratory or Greenhouse scene and enter Play Mode.");

            var prototype = UnityEngine.Object.FindFirstObjectByType<GreenhousePrototype>();
            if (prototype == null || prototype.gameObject.scene != SceneManager.GetActiveScene()
                || prototype.AutomationUiRoot == null)
                return new ErrorResponse("The active scene does not have a running Greenhouse UI.");

            var buttons = prototype.AutomationUiRoot.GetComponentsInChildren<Button>(includeInactive: true);
            if (prototype.AutomationLaboratory != null)
                buttons = buttons.Concat(prototype.AutomationLaboratory.GetComponentsInChildren<Button>(true)).ToArray();
            Canvas.ForceUpdateCanvases();

            if (action == "state")
                return new SuccessResponse("Read the nursery UI.", DescribeUi(prototype, buttons, null));

            if (EditorApplication.isPaused)
                return new ErrorResponse("Resume Play Mode before clicking.");

            string id = args["id"]?.Value<string>();
            bool hasId = !string.IsNullOrWhiteSpace(id);
            JToken xToken = args["x"];
            JToken yToken = args["y"];
            bool hasCoordinates = IsProvided(xToken) || IsProvided(yToken);
            if (hasId == hasCoordinates)
                return new ErrorResponse("Provide either a button id or both normalized coordinates x and y.");

            Button requested = null;
            Vector2 position;
            if (hasId)
            {
                requested = Array.Find(buttons, candidate => candidate.name == id);
                if (requested == null)
                    return new ErrorResponse($"Unknown button id '{id}'. Call state to list the buttons.");
                if (!IsClickable(requested))
                    return new ErrorResponse($"Button '{id}' is hidden or disabled in the current game state.");
                position = ButtonCenter(requested);
            }
            else
            {
                if (!TryReadCoordinate(xToken, out float x) || !TryReadCoordinate(yToken, out float y))
                    return new ErrorResponse("Both x and y must be numbers between 0 and 1.");
                position = new Vector2(x * (Screen.width - 1), (1 - y) * (Screen.height - 1));
            }

            var eventSystem = EventSystem.current;
            if (eventSystem == null)
                return new ErrorResponse("The Game UI has no active EventSystem.");

            var pointer = new PointerEventData(eventSystem)
            {
                button = PointerEventData.InputButton.Left,
                pointerId = -1,
                position = position,
                pressPosition = position,
                clickCount = 1,
                eligibleForClick = true
            };
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(pointer, hits);
            if (hits.Count == 0)
                return new ErrorResponse("No game button at that position.");

            var target = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            if (target == null || !target.TryGetComponent(out Button button)
                || (!buttons.Contains(button) && button != prototype.AutomationBackgroundButton)
                || !IsClickable(button) || (requested != null && requested != button))
                return new ErrorResponse("No available nursery button at that position.");

            pointer.pointerCurrentRaycast = pointer.pointerPressRaycast = hits[0];
            pointer.pointerPress = target;
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
            Canvas.ForceUpdateCanvases();

            return new SuccessResponse($"Clicked '{button.name}'.", DescribeUi(prototype, buttons, button.name));
        }

        private static object DescribeUi(GreenhousePrototype prototype, Button[] buttons, string clicked)
        {
            return new
            {
                clicked,
                paused = EditorApplication.isPaused,
                viewport = new { width = Screen.width, height = Screen.height },
                game = prototype.ReadAutomationState(),
                buttons = buttons.Select(DescribeButton).ToArray()
            };
        }

        private static object DescribeButton(Button button)
        {
            bool visible = button.gameObject.activeInHierarchy;
            var center = ButtonCenter(button);
            return new
            {
                id = button.name,
                label = button.GetComponentInChildren<Text>(true)?.text,
                visible,
                interactable = IsClickable(button),
                point = visible ? new
                {
                    x = center.x / Mathf.Max(1, Screen.width - 1),
                    y = 1 - center.y / Mathf.Max(1, Screen.height - 1)
                } : null
            };
        }

        private static bool IsClickable(Button button) => button.isActiveAndEnabled && button.IsInteractable();

        private static bool IsProvided(JToken token) => token != null && token.Type != JTokenType.Null;

        private static Vector2 ButtonCenter(Button button)
        {
            var rect = (RectTransform)button.transform;
            return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
        }

        private static bool TryReadCoordinate(JToken token, out float coordinate)
        {
            coordinate = 0;
            if (token?.Type is not (JTokenType.Integer or JTokenType.Float))
                return false;

            double value = token.Value<double>();
            if (!(value >= 0 && value <= 1))
                return false;

            coordinate = (float)value;
            return true;
        }
    }
}
