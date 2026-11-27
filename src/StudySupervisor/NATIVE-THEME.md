# Native UI theme integration

## Current HUD implementation (supersedes the vector-ring iterations below)

NativeHud.cs builds fresh buttons using the live IconSetting_Button image layers: t_ui_button_small and t_ui_button_small_active, and replaces only icon sprites with t_ui_talk_icon for chat and t_ui_buttonicon_active_exit for voice. The voice entry is therefore a native telephone receiver, not a microphone drawing. The loaded-sprite inventory did not find a microphone-named asset. Icons are resolved through loaded SpriteAtlas.GetSprite to use the packed texture coordinates. Returned sprite instances are disposed with the plugin; borrowed source assets remain untouched. No sprites are exported or redistributed.

A fresh Bulbul.InteractableUI is added while the new object is inactive. Its three image arrays are remapped to independent new Images; alpha and hover behaviour flags are copied from the source. It initializes its own tween arrays when activated. This directly uses the native pointer-entry/exit fade implementation, rather than approximating animation timing. Native click listeners, state callbacks and delegates are not copied; buttons invoke only the mod's existing actions. Pointer actions display the mod action names in the game's TMP font. Composer send/collapse glyphs remain custom; the native replacement covers the two main HUD entry buttons.

Craft evidence ev_f64a4f63ce6a540b5f10da5342d5d6a15c208b53d836fcb46c6130142a527bb9 documents InteractableUI.SetupCore creating its tween arrays and PointerEnter activating mouse-over images. Runtime inventory found base array empty and both hover/using arrays referencing BackActiveImage and IconActiveImage. Preserve the native draw order and assign all arrays before Awake.

Implemented 2026-11-28. The plugin references live game resources; no game artwork or font files are bundled.

Craft Anything Deep analysis of Assembly-CSharp.dll identified SettingUI's `_generalText` (TextMeshProUGUI), `_windowTpAlwaysActivateInteractableUI`, and InteractableUI's `_baseImage`, `_usingImage`, `_mouseOverImage` arrays and corresponding alpha fields. Evidence: `ev_42b4c5cb941afe050a8f6cad5d6f69a490c255a8b045b3068b08b583b6e180a5`. Static reader succeeded; ILSpy engine was unavailable and was not required.

NativeGameTheme borrows the localized TMP font/shared material and copies only Image visual properties into independent mod objects. Native behaviours and listeners are never cloned. NativeGameLabel mirrors existing legacy label values into TMP children. Editable fields retain Unity InputField and their existing IME handling. Borrowed font/material/sprite assets must not be destroyed or mutated.

The inspected game returned font `Base_JP`, zero base images, and one selected image. Empty base layers use the mod's translucent fill. Selected and hovered controls use native image layers. Inactive microphone rim is neutral; active call retains accent colours. Composer opacity is reduced, has a neutral border, and hides on every native settings tab. Saved composer geometry and chat behaviour remain unchanged.

Validation: Build.ps1 succeeded against the installed game including Unity.TextMeshPro.dll; installed DLL and payload hashes matched. Inspected focus, AI chat, and native general settings in-game, including selected toggle/tab styling, complete device names and composer hiding. No matching exception entries during verification. This pass did not send chat messages or retest ASR/TTS. Prior plugin backup is outside the package at ModIntegration/ui-native-theme-backup/StudySupervisor.dll.

Potential version boundary: private field names and serialized visual arrays may change with game updates. Bind failure preserves fallback visuals and is logged by settings integration. No GitHub release was published by this change.

HUD follow-up: chat, send and collapse controls now use geometric icons; microphone status and action names appear only while hovered. HudHoverHint hides its whole label object (including the TMP child) on pointer exit, parent disable or application focus loss. Hover labels do not intercept pointer events. Settings text and editable message content are unaffected.

Startup follow-up: HudSceneReady requires a bound settings UI, an inactive native LoadingScreen and a visible native settings launcher (including ancestor CanvasGroup opacity). Overlay creation, existing overlay visibility, legacy OnGUI and F6 are gated. No fixed startup timeout is used. Craft IL evidence `ev_d38b9a74bc68422e63bf74da84750d4aabfe3da7b5e84f38555835e07b1fee12` confirms LoadingScreen.Show/Hide toggle its GameObject. Settings panels hide the overlay as well. Main HUD icons use shared double-ring artwork with muted violet-grey ink, translucent fill, thicker strokes, 76-unit diameter and hover/active accent. These vector icons approximate native artwork; they are not extracted game sprites.
