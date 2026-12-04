using System;
using System.Collections.Generic;
using FarBridge.Weywot;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace WalkaboutBetterLocomotion
{
    /// Settings > Movement page layout (from logs):
    ///   'MovementView' (VerticalLayoutGroup, ~1125 tall) holds rows of 2125x210:
    ///   AutoTeleport, LockBallPosition, AutoAlignDistanceToBall, Turning, [ARKit], Locomotion, [SpiderMode].
    ///   Each row = left-hand label (TMP on the row itself) + controls anchored at x=0.65 (toggle) / 0.88 (slider).
    /// We clone the 'Locomotion' row into a new "Movement Direction" row with a single toggle, then shrink all
    /// rows so everything fits in the panel.
    [HarmonyPatch]
    internal static class SettingsUiPatches
    {
        static SavableToggle _ours;
        static readonly HashSet<int> _scaledTexts = new();
        static readonly HashSet<System.IntPtr> _ourTips = new();

        // Shrink-to-fit: smaller than the other rows, and auto-shrinks further if it still doesn't fit.
        static void FitText(TMP_Text tx)
        {
            float size = tx.fontSize * Plugin.NewRowTextScale.Value;
            tx.enableWordWrapping = false;
            tx.enableAutoSizing = true;
            tx.fontSizeMax = size;
            tx.fontSizeMin = size * 0.4f;
            tx.fontSize = size;
            _scaledTexts.Add(tx.GetInstanceID()); // don't scale again in ScaleTexts
        }

        // ------------------------------------------------------------------ tooltip
        // Force our text into the shared tooltip box whenever one of our tooltips is the active one.
        [HarmonyPostfix, HarmonyPatch(typeof(Mighty.Tooltip), "OnHoverEnter")]
        static void Tooltip_OnHoverEnter_Postfix(Mighty.Tooltip __instance)
        {
            if (_ourTips.Contains(__instance.Pointer)) Plugin.Diag("[ui] hover on our toggle");
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Mighty.TooltipMessage), "Update")]
        static void TooltipMessage_Update_Postfix(Mighty.TooltipMessage __instance)
        {
            var last = __instance.lastActiveTooltip;
            if (last == null || !_ourTips.Contains(last.Pointer)) return;
            var text = __instance.tooltipText;
            if (text != null && text.text != Plugin.TooltipText.Value) text.text = Plugin.TooltipText.Value;
        }

        static bool IsOurs(SavableToggle t) => _ours != null && t != null && t.Pointer == _ours.Pointer;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(SettingsPanel), "OnEnable")]
        static void SettingsPanel_OnEnable_Postfix(SettingsPanel __instance)
        {
            try
            {
                if (_ours == null || _ours.WasCollected || _ours.gameObject == null)
                    _ours = CreateRow(__instance);
                ScaleTexts(__instance.transform);
                if (_ours != null) FitRows(_ours.transform.parent.parent);
                ExtendRotationSlider(__instance);
                RefreshToggleVisual();
            }
            catch (Exception e) { Plugin.Logger.LogError($"Settings UI setup failed: {e}"); }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(SavableToggle), "Toggle")]
        static bool SavableToggle_Toggle_Prefix(SavableToggle __instance)
        {
            if (!IsOurs(__instance)) return true;
            Plugin.SetSource(Plugin.Source.Value == DirectionSource.Head ? DirectionSource.Hand : DirectionSource.Head);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(SavableToggle), "UpdateDisplay")]
        static void SavableToggle_UpdateDisplay_Prefix(SavableToggle __instance, ref bool toggled, ref bool updateValue)
        {
            if (!IsOurs(__instance)) return;
            toggled = Plugin.Source.Value == DirectionSource.Head;
            updateValue = false;
        }

        internal static void RefreshToggleVisual()
        {
            if (_ours == null || _ours.WasCollected) return;
            bool on = Plugin.Source.Value == DirectionSource.Head;
            try { _ours.IsToggled = on; _ours.UpdateDisplay(on, false); }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"UpdateDisplay failed ({e.Message}); using UpdateActiveObjects");
                try { _ours.UpdateActiveObjects(on); } catch { }
            }
        }

        // ------------------------------------------------------------------ new row
        static SavableToggle CreateRow(SettingsPanel panel)
        {
            var srcToggle = panel.SmoothLocomotionToggle;
            if (srcToggle == null) { Plugin.Logger.LogWarning("SmoothLocomotionToggle not found"); return null; }

            Transform srcRow = srcToggle.transform.parent;   // 'Locomotion'
            Transform view = srcRow.parent;                  // 'MovementView'

            GameObject row = UnityEngine.Object.Instantiate(srcRow.gameObject, view, false);
            row.name = "HmdMovementRow";
            row.transform.SetSiblingIndex(srcRow.GetSiblingIndex() + 1);

            // Keep only the toggle (same child name as the original toggle).
            SavableToggle t = null;
            var kill = new List<GameObject>();
            for (int i = 0; i < row.transform.childCount; i++)
            {
                var c = row.transform.GetChild(i);
                var st = c.GetComponent<SavableToggle>();
                if (st != null && c.name == srcToggle.gameObject.name && t == null) t = st;
                else kill.Add(c.gameObject);
            }
            foreach (var g in kill) UnityEngine.Object.DestroyImmediate(g);
            if (t == null) { Plugin.Logger.LogWarning("cloned row has no toggle"); UnityEngine.Object.Destroy(row); return null; }
            t.gameObject.name = "HmdMovementToggle";

            // Cut every link to the real Smooth Locomotion setting.
            t.PlayerPrefsString = "Mod_HmdMovement";
            t.eventsWhenOn = new UnityEvent();
            t.eventsWhenToggled = new UnityEvent();
            t.dependentToggles = new Il2CppReferenceArray<SavableToggle>(0);
            t.disableOnlyIndependentToggles = new Il2CppReferenceArray<SavableToggle>(0);
            t.independentButtonEvents = new Il2CppReferenceArray<ButtonEvent>(0);
            t.independentImages = new Il2CppReferenceArray<Image>(0);
            t._savable = null;
            t._dataValueMap = default;
            t.newSaveSystemExclusiveSetting = false;
            t.activeWhenOn = KeepInside(t.activeWhenOn, t.transform);
            t.activeWhenOff = KeepInside(t.activeWhenOff, t.transform);
            t.objectsActiveWhenOn = KeepInsideGo(t.objectsActiveWhenOn, t.transform);
            t.objectsActiveWhenOff = KeepInsideGo(t.objectsActiveWhenOff, t.transform);

            // Texts: strip I2 localisation, set row label + toggle caption.
            foreach (var loc in row.GetComponentsInChildren<I2.Loc.Localize>(true))
                UnityEngine.Object.DestroyImmediate(loc);
            var rowLabel = row.GetComponent<TMP_Text>();
            if (rowLabel != null) { rowLabel.text = Plugin.RowLabel.Value; FitText(rowLabel); }
            var caption = t.GetComponentInChildren<TMP_Text>(true);
            if (caption != null) { caption.text = Plugin.ToggleLabel.Value; FitText(caption); }

            _ourTips.Clear();
            // Keep the game's own tooltip term (it's a localisation key the game formats); we only
            // swap the displayed text in TooltipMessage.Update below.
            foreach (var tip in row.GetComponentsInChildren<Mighty.Tooltip>(true))
            {
                _ourTips.Add(tip.Pointer);
                Plugin.Diag($"[ui] tooltip set on '{tip.gameObject.name}'");
            }

            Plugin.Logger.LogInfo("Added 'Movement Direction' row to settings");
            return t;
        }

        // Shrink every row in the view so all active rows fit in the view's height.
        // Scale the whole view uniformly so every row fits, keeping each row's internal layout intact
        // (shrinking row heights alone squashed captions into their checkboxes).
        // The view is enlarged by 1/k and scaled by k around its centre pivot, so on screen it occupies exactly
        // its original rect while holding k-smaller content.
        static readonly Dictionary<int, (Vector2 sd, Vector2 size)> _viewOrig = new();

        static void FitRows(Transform viewT)
        {
            // NB: C# 'as' casts don't work on IL2CPP interop objects; ask Unity for the component instead.
            var view = viewT != null ? viewT.GetComponent<RectTransform>() : null;
            if (view == null) { Plugin.Diag("[ui] FitRows: no RectTransform on view"); return; }

            int id = view.GetInstanceID();
            if (!_viewOrig.TryGetValue(id, out var orig))
            {
                orig = (view.sizeDelta, view.rect.size);
                _viewOrig[id] = orig;
            }

            var vlg = view.GetComponent<VerticalLayoutGroup>();
            float pad = vlg != null ? vlg.padding.top + vlg.padding.bottom : 0f;
            float spacing = vlg != null ? vlg.spacing : 0f;

            int count = 0; float needed = pad;
            for (int i = 0; i < view.childCount; i++)
            {
                var c = view.GetChild(i).GetComponent<RectTransform>();
                if (c == null || !c.gameObject.activeSelf) continue;
                var le = c.GetComponent<LayoutElement>();
                if (le != null && le.ignoreLayout) continue;
                needed += c.rect.height;
                count++;
            }
            if (count == 0) return;
            needed += spacing * (count - 1);

            float k = Mathf.Min(1f, orig.size.y / needed) * Plugin.MovementPageScale.Value;
            k = Mathf.Clamp(k, 0.3f, 1f);
            view.localScale = new Vector3(k, k, 1f);
            view.sizeDelta = orig.sd + new Vector2(orig.size.x / k - orig.size.x, orig.size.y / k - orig.size.y);
            LayoutRebuilder.ForceRebuildLayoutImmediate(view);
            Plugin.Diag($"[ui] movement page: {count} rows need {needed}, panel {orig.size.y} -> uniform scale {k:F3}");
        }

        // ------------------------------------------------------------------ rotation speed slider
        static void ExtendRotationSlider(SettingsPanel panel)
        {
            var picker = panel.RotationSpeedPicker;
            if (picker == null) return;
            float max = Plugin.RotationSpeedSliderMax.Value;
            if (max > picker.maxValue)
            {
                Plugin.Diag($"[ui] rotation speed slider {picker.minValue}..{picker.maxValue} -> max {max}");
                picker.maxValue = max;
            }
        }

        // ------------------------------------------------------------------ text size
        static void ScaleTexts(Transform root)
        {
            float s = Plugin.SettingsTextScale.Value;
            if (Mathf.Approximately(s, 1f)) return;
            int n = 0;
            foreach (var tx in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!_scaledTexts.Add(tx.GetInstanceID())) continue;
                tx.fontSize *= s;
                if (tx.enableAutoSizing) { tx.fontSizeMax *= s; tx.fontSizeMin *= s; }
                n++;
            }
            if (n > 0) Plugin.Diag($"[ui] scaled {n} settings texts by {s}");
        }

        static Il2CppReferenceArray<CanvasGroup> KeepInside(Il2CppReferenceArray<CanvasGroup> arr, Transform root)
        {
            var keep = new List<CanvasGroup>();
            if (arr != null) foreach (var c in arr) if (c != null && c.transform.IsChildOf(root)) keep.Add(c);
            return new Il2CppReferenceArray<CanvasGroup>(keep.ToArray());
        }

        static Il2CppReferenceArray<GameObject> KeepInsideGo(Il2CppReferenceArray<GameObject> arr, Transform root)
        {
            var keep = new List<GameObject>();
            if (arr != null) foreach (var g in arr) if (g != null && g.transform.IsChildOf(root)) keep.Add(g);
            return new Il2CppReferenceArray<GameObject>(keep.ToArray());
        }
    }
}
