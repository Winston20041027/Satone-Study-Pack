# Unified settings integration evidence

Inspected iGPU.Savior.dll SHA-256 4d9bfa7b191ca5e482db36e9bfa65f600ba7980adbaab454df1ddb5f8adf5488 with REA managed inspection, 2026-11-28.

- ModShared.ModSettingsManager exposes Instance; _contentParent is the actual scroll content; _isBuildingUI guards asynchronous rebuilds.
- PotatoOptimization.UI.ModSettingsIntegration retains cachedSettingUI and modInteractableUI; SwitchToModTab accepts Bulbul.SettingUI.
- Bulbul.SettingUI exposes parameterless IsActive, Activate, Deactivate.
- ModSettingsStyle.PrepareRow (method token 0x060000cb in this build) establishes a fixed 1260-unit row; Content width is not the row width. The integration calls this helper and fits its inner margins to the scroll viewport.
- No original game or iGPU Savior DLL is modified. The new source uses reflection for optional integration and retains the previous F6 panel as fallback.

REA retained member evidence: ev_ac23cc80637a892d970884884643b7048a860b4c2f876c595b3d2aee8488d889; SettingUI evidence: ev_bd1a4492d2490c3365c910b94c8d1a54ec497e9c70418f576c3067349ad2d95f. Static inspection alone is not UI behavior validation.

Runtime verification: F6 opens/closes Settings > MOD; three companion pages render inside the existing scroll viewport; Tiny 2 first frame 1280x720 and embedded preview observed; closing/reopening exits preview; memory refresh returned existing entries and selecting one populated the editor without altering data. Final installed DLL matches payload SHA-256 47711884c34fdeb1f0ce056ff5b15cccac03d0f1bcc911d788f6794d68c27c41. No UI exceptions observed in the final run. Destructive memory actions were not exercised on personal data.

AIChat integration: AIChat.dll SHA-256 1af0c24d3d3b2af0b81fd262af345831df1621a0fc05b6f1d786e17a3da33696, REA managed member evidence ev_4b5685cdee7405f1bac698890f1a2c3236ac79b334cb2b834a5913094591d05b. TrySetConfigValue(string,string,out string) supports the 40 currently bound configuration keys and performs runtime update/validation; TrySaveConfig(out string) persists. The editor enumerates live ConfigEntryBase metadata and calls these methods rather than writing the configuration file directly. Secret values are never placed in visible inputs. Existing native window rows retain their callbacks and active states while being shown only on the window page.

Five-page runtime verification: AIChat subcategories and paging controls rendered; existing key shown only as configured with an empty replacement field; small-window native rows displayed on their page and hidden again when returning to AIChat. User resumed interaction, so further UI input was stopped; no config-save test was performed on this run.

Microphone selection: the available AIMod source assigns Microphone.devices[0] in StartRecording. A method-scoped Harmony transpiler replaces only that method's device enumeration with a selected-name-first copy; a missing selected name returns no devices. Runtime confirmed 5 replaced call sites. UI showed GSP 670 Communication Audio and local RMS values; corrected timeout handling for the circular clip position wrapping through zero. Test audio never enters AIChat recognition; explicit stop, page exit, chat recording start and 30-second timeout release the test clip.

