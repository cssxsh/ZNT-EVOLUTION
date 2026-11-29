using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BepInEx.Logging;
using DG.Tweening;
using HarmonyLib;
using UIWidgets;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using ZNT.Evolution.Core.Asset;
using ZNT.Evolution.Core.Editor;
using ZNT.Evolution.Core.Mod;
using ZNT.LevelEditor;
using BepInExLogger = BepInEx.Logging.Logger;

// ReSharper disable InconsistentNaming
// ReSharper disable Unity.PerformanceCriticalCodeInvocation
namespace ZNT.Evolution.Core;

internal static class SceneLoaderPatch
{
    private static readonly ManualLogSource Logger = BepInExLogger.CreateLogSource(nameof(SceneLoader));

    private static bool HasModChanged;

    private static IEnumerator ToCoroutine<T>(this T task, System.Action<T> @finally = null) where T : Task
    {
        while (!task.IsCompleted) yield return null;
        if (task.Exception is not null) Logger.LogError(task.Exception.GetBaseException());
        @finally?.Invoke(task);
    }

    private static void ToggleActivation(this RectTransform transform)
    {
        transform.gameObject.SetActive(!transform.gameObject.activeSelf);
    }

    private static void OnClick(this Button button, UnityAction call)
    {
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(call);
    }

    private static void OnValueChanged(this Toggle toggle, UnityAction<bool> call)
    {
        toggle.onValueChanged = new Toggle.ToggleEvent();
        toggle.onValueChanged.AddListener(call);
    }

    private static void OnEndEdit(this InputField input, UnityAction<string> call)
    {
        input.onEndEdit = new InputField.SubmitEvent();
        input.onEndEdit.AddListener(call);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SceneLoader), "LoadNextScene")]
    public static void LoadNextScene(string sceneName)
    {
        Logger.LogInfo($"LoadNextScene: {sceneName}");
    }

    #region LanguageSource

    private static I2.Loc.LanguageSourceData _localization;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(I2.Loc.LocalizationManager), "UpdateSources")]
    public static void UpdateSources()
    {
        if (_localization is not null) return;
        var localization = new I2.Loc.LanguageSourceData
        {
            GoogleUpdateFrequency = I2.Loc.LanguageSourceData.eGoogleUpdateFrequency.Never,
            GoogleInEditorCheckFrequency = I2.Loc.LanguageSourceData.eGoogleUpdateFrequency.Never
        };
        try
        {
            using var fs = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("Evolution.csv") ?? throw new FileNotFoundException("Evolution.csv");
            using var reader = new StreamReader(fs);
            localization.Import_CSV(Category: "Evolution", CSVstring: reader.ReadToEnd());
        }
        catch (FileNotFoundException e)
        {
            Logger.LogError(e);
        }

        I2.Loc.LocalizationManager.Sources.Add(_localization = localization);
        Logger.LogInfo("Evolution LanguageSource Loaded.");
    }

    private static I2.Loc.TermData GetTermData(this ModContext context)
    {
        var term = _localization.AddTerm($"Evolution/{context.Metadata.Id}");
        term.SetTranslation(0, context.Title);
        return term;
    }

    #endregion

    #region MainMenuScene

    [HarmonyPostfix]
    [HarmonyPatch(typeof(MainMenu), "Start")]
    public static void MainMenuScene(MainMenu __instance)
    {
        Logger.LogInfo("Update MainMenuScene");
        var stats = (RectTransform)__instance.transform.Find("Canvas/Stats Button");
        var mod = Object.Instantiate(original: stats, parent: stats.parent);
        mod.name = "Mod Button";
        mod.localPosition = new Vector3(-77.0f, -208.0f, 0.0f);
        var image = mod.GetComponent<Image>();
        image.enabled = false;
        var tooltip = mod.GetComponent<TooltipReceiver>();
        tooltip.Term = "Evolution/Mod_Folder";
        var button = mod.GetComponent<Button>();
        button.OnClick(() => System.Diagnostics.Process.Start(ModManager.ModsPath));
    }

    #endregion

    #region SettingsScene

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SettingsMenu), "OnCreate")]
    public static void SettingsScene(SettingsMenu __instance)
    {
        Logger.LogInfo("Update SettingsScene");
        foreach (var reset in
                 from i in Enumerable.Range(1, 3)
                 let panel = __instance.transform.Find("Option Panels").GetChild(i)
                 select (RectTransform)panel.Find("Reset Entry")) reset.sizeDelta = new Vector2(-30, 80);
        __instance.AddModPanel();
        __instance.AddPluginPanel();
    }

    extension(SettingsMenu menu)
    {
        private GameObject[] SettingsContainer
        {
            get => Traverse.Create(menu).Field<GameObject[]>("settingsContainer").Value;
            set => Traverse.Create(menu).Field<GameObject[]>("settingsContainer").Value = value;
        }

        private void AddModPanel()
        {
            var panel = menu.AddPanel("Mod");
            var reset = panel.Find("Reset Entry/Container/ResetButton").GetComponent<Button>();
            reset.OnClick(() =>
            {
                Logger.LogInfo("Reloading Mods Folder");
                HasModChanged = true;
                reset.interactable = false;
                reset.StartCoroutine(ModManager.ReloadAll().ToCoroutine(_ =>
                {
                    reset.interactable = true;
                    menu.FlushModPanel();
                }));
            });

            menu.FlushModPanel();
        }

        private void FlushModPanel()
        {
            var fullscreen = (RectTransform)menu.transform
                .Find("Option Panels/Video/Scroll Area/ScrollView/Content/FullScreen Entry");
            var content = (RectTransform)menu.transform
                .Find("Option Panels/Mod/Scroll Area/ScrollView/Content");
            content.DestroyChildren();
            foreach (var context in ModContext.Allocated())
            {
                var item = Object.Instantiate(original: fullscreen, parent: content);
                item.name = $"{context.Metadata.Name} Entry";
                item.gameObject.SetActive(false);
                var localize = item.Find("Text").GetComponent<I2.Loc.Localize>();
                localize.Term = context.GetTermData().Term;
                localize.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    switch (context.Metadata.Link)
                    {
                        case null or "":
                            break;
                        case not null when context.Metadata.Link.StartsWith("steam://"):
                            Steamworks.SteamFriends.ActivateGameOverlayToWebPage(context.Metadata.Link);
                            break;
                        default:
                            Application.OpenURL(context.Metadata.Link);
                            break;
                    }
                });
                var toggle = item.Find("Toggle").GetComponent<Toggle>();
                toggle.SetIsOnWithoutNotify(context.State is ModState.Loaded);
                toggle.OnValueChanged(value =>
                {
                    switch (value)
                    {
                        case true when context.IsLoadReady():
                            HasModChanged = true;
                            toggle.interactable = false;
                            toggle.StartCoroutine(context.Load().ToCoroutine(_ =>
                            {
                                toggle.interactable = true;
                                toggle.SetIsOnWithoutNotify(context.State is ModState.Loaded);
                            }));
                            break;
                        case false when context.IsUnloadReady():
                            HasModChanged = true;
                            toggle.interactable = false;
                            toggle.StartCoroutine(context.Unload().ToCoroutine(_ =>
                            {
                                toggle.interactable = true;
                                toggle.SetIsOnWithoutNotify(context.State is ModState.Loaded);
                            }));
                            break;
                        default:
                            toggle.SetIsOnWithoutNotify(context.State is ModState.Loaded);
                            break;
                    }
                });
                item.gameObject.SetActive(true);
            }
        }

        private void AddPluginPanel()
        {
            var panel = menu.AddPanel("Plugin");
            var reset = (RectTransform)panel.Find("Reset Entry/Container/ResetButton");
            reset.GetComponent<Button>().OnClick(menu.ResetPluginPanel);

            var content = (RectTransform)menu.transform
                .Find("Option Panels/Plugin/Scroll Area/ScrollView/Content");
            var fullscreen = (RectTransform)menu.transform
                .Find("Option Panels/Video/Scroll Area/ScrollView/Content/FullScreen Entry");
            var fps = (RectTransform)menu.transform
                .Find("Option Panels/Video/Scroll Area/ScrollView/Content/Max FPS Entry");
            var display = (RectTransform)menu.transform
                .Find("Option Panels/Video/Scroll Area/ScrollView/Content/Display Entry/");
            foreach (var (_, info) in BepInEx.Bootstrap.Chainloader.PluginInfos)
            {
                if (!info.Metadata.GUID.Contains("znt")) continue;
                foreach (var (_, entry) in info.Instance.Config)
                {
                    var term = _localization.AddTerm($"{info.Metadata.Name}/{entry.Definition}");
                    term.SetTranslation(0, $"[{info.Metadata.Name}] {entry.Description.Description}");
                    switch (entry.BoxedValue)
                    {
                        case bool value:
                        {
                            var item = Object.Instantiate(original: fullscreen, parent: content);
                            item.name = $"{info.Metadata.Name} {entry.Definition} Entry";
                            item.gameObject.SetActive(false);
                            var localize = item.Find("Text").GetComponent<I2.Loc.Localize>();
                            localize.Term = term.Term;
                            var toggle = item.Find("Toggle").GetComponent<Toggle>();
                            toggle.OnValueChanged(v => entry.BoxedValue = v);
                            toggle.SetIsOnWithoutNotify(value);
                            item.gameObject.SetActive(true);
                        }
                            break;
                        case int value:
                        {
                            var item = Object.Instantiate(original: fps, parent: content);
                            item.name = $"{info.Metadata.Name} {entry.Definition} Entry";
                            item.gameObject.SetActive(false);
                            var localize = item.Find("Text").GetComponent<I2.Loc.Localize>();
                            localize.Term = term.Term;
                            var canvas = item.Find("Container").GetComponent<CanvasGroup>();
                            var toggle = item.Find("Container/Toggle").GetComponent<Toggle>();
                            var input = item.Find("Container/InputField").GetComponent<InputField>();
                            canvas.interactable = true;
                            toggle.OnValueChanged(v =>
                            {
                                entry.BoxedValue = (v ? 0 : int.MinValue) | (value & int.MaxValue);
                                input.interactable = v;
                            });
                            toggle.SetIsOnWithoutNotify(value >= 0);
                            input.OnEndEdit(v =>
                            {
                                if (v is null or "") entry.BoxedValue = entry.DefaultValue;
                                else entry.SetSerializedValue(v);
                            });
                            input.SetTextWithoutNotify((value & int.MaxValue).ToString());
                            input.interactable = toggle.isOn;
                            item.gameObject.SetActive(true);
                        }
                            break;
                        case System.Enum value:
                        {
                            var names = System.Enum.GetNames(entry.SettingType);
                            var values = System.Enum.GetValues(entry.SettingType);
                            var item = Object.Instantiate(original: display, parent: content);
                            item.name = $"{info.Metadata.Name} {entry.Definition} Entry";
                            item.gameObject.SetActive(false);
                            var localize = item.Find("Text").GetComponent<I2.Loc.Localize>();
                            localize.Term = term.Term;
                            var dropdown = item.Find("Container/Dropdown").GetComponent<TMPro.TMP_Dropdown>();
                            dropdown.onValueChanged = new TMPro.TMP_Dropdown.DropdownEvent();
                            dropdown.options.Clear();
                            dropdown.options.AddRange(names.Select(name => new TMPro.TMP_Dropdown.OptionData(name)));
                            dropdown.value = System.Array.IndexOf(values, value);
                            dropdown.RefreshShownValue();
                            dropdown.onValueChanged.AddListener(index =>
                            {
                                entry.BoxedValue = values.GetValue(index);
                            });
                            item.gameObject.SetActive(true);
                        }
                            break;
                    }
                }
            }
        }

        private void ResetPluginPanel()
        {
            var content = (RectTransform)menu.transform
                .Find("Option Panels/Plugin/Scroll Area/ScrollView/Content");
            foreach (var (_, info) in BepInEx.Bootstrap.Chainloader.PluginInfos)
            {
                if (!info.Metadata.GUID.Contains("znt")) continue;
                foreach (var (definition, entry) in info.Instance.Config)
                {
                    entry.BoxedValue = entry.DefaultValue;
                    var item = content.Find($"{info.Metadata.Name} {definition} Entry");
                    switch (entry.BoxedValue)
                    {
                        case bool value:
                        {
                            var toggle = item.Find("Toggle").GetComponent<Toggle>();
                            toggle.SetIsOnWithoutNotify(value);
                        }
                            break;
                        case int value:
                        {
                            var toggle = item.Find("Container/Toggle").GetComponent<Toggle>();
                            toggle.SetIsOnWithoutNotify(value >= 0);
                            var input = item.Find("Container/InputField").GetComponent<InputField>();
                            input.SetTextWithoutNotify((value & int.MaxValue).ToString());
                            input.interactable = toggle.isOn;
                        }
                            break;
                        case System.Enum value:
                        {
                            var values = System.Enum.GetValues(entry.SettingType);
                            var dropdown = item.Find("Container/Dropdown").GetComponent<TMPro.TMP_Dropdown>();
                            dropdown.value = System.Array.IndexOf(values, value);
                        }
                            break;
                    }
                }
            }
        }

        private RectTransform AddPanel(string name)
        {
            var panels = (RectTransform)menu.transform.Find("Option Panels");
            var panel = (RectTransform)Object.Instantiate(original: panels.GetChild(0), parent: panels);
            panel.name = name;
            panel.gameObject.SetActive(false);
            panel.Find("Scroll Area/ScrollView/Content").DestroyChildren();

            var index = menu.SettingsContainer.Length;
            menu.SettingsContainer = menu.SettingsContainer.AddToArray(panel.gameObject);

            var tabs = (RectTransform)menu.transform.Find("Option Menu/Tabs");
            var tab = (RectTransform)Object.Instantiate(original: tabs.GetChild(0), parent: tabs);
            tab.name = name;
            tab.GetComponent<Toggle>().OnValueChanged(value => menu.ShowSettings(value ? index : -1));
            tab.Find("Label").GetComponent<I2.Loc.Localize>().Term = $"Evolution/{name}_Tab";

            var reset = (RectTransform)panel.Find("Reset Entry/Container/ResetButton");
            reset.GetComponent<Button>().OnClick(() => Logger.LogWarning($"{name} reset no define"));
            reset.Find("Text Hilight").GetComponent<I2.Loc.Localize>().Term = $"Evolution/{name}_Reset";
            reset.Find("Text Pressed").GetComponent<I2.Loc.Localize>().Term = $"Evolution/{name}_Reset";
            reset.Find("Text Default").GetComponent<I2.Loc.Localize>().Term = $"Evolution/{name}_Reset";

            return panel;
        }
    }

    #endregion

    #region EditorStartScene

    [HarmonyPostfix]
    [HarmonyPatch(typeof(StartMenu), "OnAwake")]
    public static void OnAwake(StartMenu __instance)
    {
        var folder = (RectTransform)__instance.transform.Find("Panel/Layout/Folder Button");
        if (folder) return;
        var publish = (RectTransform)__instance.transform.Find("Panel/Layout/Publish Button");
        folder = Object.Instantiate(publish, publish.parent);
        folder.name = "Folder Button";
        folder.SetSiblingIndex(4);
        folder.Find("Text").GetComponent<Text>().text = "FOLDER";
        folder.Find("Icon").GetComponent<Image>().sprite =
            CustomAssetUtility.DeserializeObject<Sprite>("icon_SaveAs : UnityEngine.Sprite");
        folder.GetComponent<Button>().OnClick(() =>
        {
            var path = $"{Application.persistentDataPath}/Users/{UserManager.UserId}/Custom Levels/Editor";
            System.Diagnostics.Process.Start(path);
        });
        DOVirtual.DelayedCall(1, () =>
        {
            folder.Find("Icon").GetComponent<Image>().sprite =
                CustomAssetUtility.DeserializeObject<Sprite>("icon_SaveAs : UnityEngine.Sprite");
        });
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PublishChapterMenu), "SelectDestination")]
    public static void SelectDestination(PublishChapterMenu __instance, int value)
    {
        __instance
            .transform.Find("Background/Container/Container/Right/Visible")
            .gameObject.SetActive(value is 0);
    }

    #endregion

    #region EditorMainScene

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SelectionMenu), "OnAwake")]
    public static void EditorMainScene(SelectionMenu __instance)
    {
        Logger.LogInfo("Update EditorMainScene");
        __instance.FixBinder();
        __instance.AddCopy();
        __instance.AddEmpty();
    }

    extension(SelectionMenu menu)
    {
        private List<IEditorUpdate> ComponentsUpdate =>
            Traverse.Create(menu).Field<List<IEditorUpdate>>("componentsUpdate").Value;

        private void AddCopy()
        {
            var move = menu.MoveButton;
            var plus = menu.DecorPlusButton;
            var icon = plus.transform.Find("Icon").GetComponent<Image>().sprite;
            var copy = Object.Instantiate(original: move, parent: move.transform.parent);
            copy.name = "Copy Button";
            copy.transform.SetSiblingIndex(3);
            copy.transform.Find("Icon").GetComponent<Image>().sprite = icon;
            // copy.transform.Find("Selected").GetComponent<Image>().sprite = icon;
            copy.OnValueChanged(menu.CopyObject);
        }

        private void AddEmpty()
        {
            if (menu.transform.Find("Empty")) return;
            var container = menu.MainContainer;
            var empty = Object.Instantiate(original: container, parent: menu.transform);
            empty.name = "Empty";
            empty.gameObject.SetActive(false);
        }

        private void FixBinder()
        {
            {
                var prefab = menu.TypePrefabs[EditorComponent.SupportedType.Vector4];
                prefab.UiComponents = [.. prefab.GetComponentsInChildren<InputField>()];
            }
            {
                var prefab = menu.TypePrefabs[EditorComponent.SupportedType.LocalizableString];
                var components = prefab.UiComponents;
                var localizable = (LocalizableStringMenu)components[0];
                localizable.Placeholder.text = "Enter text...";
            }
            {
                var prefab = menu.TypePrefabs[EditorComponent.SupportedType.TutorialPageList];
                var components = prefab.UiComponents;
                var tutorial = (TutorialPageMenu)components[0];
                tutorial.TitleMenu.Placeholder.text = "Enter title...";
                tutorial.TextMenu.Placeholder.text = "Enter text...";
            }
        }

        private void CopyObject(bool active)
        {
            var target = menu.SerializeGameObject;
            target?.ObjectSettings.Activate(active, active ? ObjectSettings.Control.Copy : ObjectSettings.Control.None);
        }

        private void OnObjectMoved(GameObject go, bool isBrush)
        {
            var copy = menu.CopyButton;
            copy.isOn = false;
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SelectionMenu), "SelectObject")]
    public static void SelectObject(SelectionMenu __instance)
    {
        var target = __instance.SerializeGameObject;
        target?.ObjectSettings.OnCopy -= __instance.OnObjectMoved;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SelectionMenu), "UpdateCommonMenu")]
    public static void UpdateCommonMenu(SelectionMenu __instance)
    {
        var target = __instance.SerializeGameObject;
        target?.ObjectSettings.OnCopy += __instance.OnObjectMoved;
        var copy = __instance.CopyButton;
        copy.isOn = false;
    }

    private static readonly HashSet<string> Activated = [];

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SelectionMenu), "UpdateComponentMenu")]
    public static bool UpdateComponentMenu(SelectionMenu __instance)
    {
        var container = __instance.MainContainer;
        var target = __instance.SerializeGameObject;
        var updaters = __instance.ComponentsUpdate;
        var scroll = __instance.ScrollRect;
        var empty = __instance.transform.Find("Empty") as RectTransform;

        foreach (var transform in container.Cast<RectTransform>())
        {
            _ = transform.gameObject.activeSelf ? Activated.Add(transform.name) : Activated.Remove(transform.name);
            Object.Destroy(transform.gameObject);
        }

        container.anchoredPosition = Vector2.zero;
        updaters.Clear();
        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var component in target.Components)
        {
            if (component?.Data is null or ObjectSettings) continue;
            if (component.Data is IEditorUpdate updater) updaters.Add(updater);
            var overrider = component.Data as IEditorOverride;

            var header = __instance.SetComponentHeader(component);
            header.name = $"{component.Name} Header";
            var panel = Object.Instantiate(original: empty, parent: container);
            panel.name = $"{component.Name} Panel";
            __instance.MainContainer = panel;
            try
            {
                foreach (var (member, _) in component.Fields)
                {
                    if (overrider is not null && overrider.OverrideMemberUi(__instance, component, member)) continue;
                    __instance.SetDefaultUi(component, member);
                }
            }
            catch (System.Exception e)
            {
                Logger.LogWarning(e);
            }
            finally
            {
                __instance.MainContainer = container;
            }

            var hasUI = panel.childCount is not 0;
            header.gameObject.SetActive(hasUI);
            header.gameObject.AddComponent<Button>().onClick.AddListener(panel.ToggleActivation);
            panel.gameObject.SetActive(hasUI && Activated.Contains(panel.name));
        }

        scroll.Rebuild(CanvasUpdate.PostLayout);
        foreach (var updater in updaters) updater.OnEditorOpen();

        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(EditorComponent), "FromComponent")]
    [HarmonyPatch(typeof(SerializableComponent), "FromComponent")]
    public static void FromComponent(BaseComponent component, object __result)
    {
        switch (__result, component)
        {
            case (EditorComponent editor, Patroller patroller):
            {
                var editing = typeof(Patroller).GetTypeInfo().GetDeclaredField("editing");
                editor.Fields.Remove(editing);
                editor.Fields[typeof(Patroller).GetField(nameof(Patroller.Voice))] = patroller.Voice;
                editor.Fields[editing] = editing.GetValue(patroller);
            }
                break;
            case (SerializableComponent serializable, Patroller patroller):
            {
                serializable.Fields[nameof(Patroller.Voice)] = patroller.Voice;
            }
                break;
            case (EditorComponent editor, HumanBehaviour human):
            {
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.ResistScream))] = human.ResistScream;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.AllowMultipleAttackers))] = human.AllowMultipleAttackers;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.GrabbedOnAttacked))] = human.GrabbedOnAttacked;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.IgnoreDamages))] = human.IgnoreDamages;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.InvincibleOnAttack))] = human.InvincibleOnAttack;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.FleeBeforeZombieExplode))] = human.FleeBeforeZombieExplode;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.MoveTowardStaticTargets))] = human.MoveTowardStaticTargets;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.VisionFollowTarget))] = human.VisionFollowTarget;
                editor.Fields[typeof(HumanBehaviour)
                    .GetField(nameof(HumanBehaviour.Attitude))] = human.Attitude;
            }
                break;
            case (SerializableComponent serializable, HumanBehaviour human):
            {
                serializable.Fields[nameof(HumanBehaviour.ResistScream)] = human.ResistScream;
                serializable.Fields[nameof(HumanBehaviour.AllowMultipleAttackers)] = human.AllowMultipleAttackers;
                serializable.Fields[nameof(HumanBehaviour.GrabbedOnAttacked)] = human.GrabbedOnAttacked;
                serializable.Fields[nameof(HumanBehaviour.IgnoreDamages)] = human.IgnoreDamages;
                serializable.Fields[nameof(HumanBehaviour.InvincibleOnAttack)] = human.InvincibleOnAttack;
                serializable.Fields[nameof(HumanBehaviour.FleeBeforeZombieExplode)] = human.FleeBeforeZombieExplode;
                serializable.Fields[nameof(HumanBehaviour.MoveTowardStaticTargets)] = human.MoveTowardStaticTargets;
                serializable.Fields[nameof(HumanBehaviour.VisionFollowTarget)] = human.VisionFollowTarget;
                serializable.Fields[nameof(HumanBehaviour.Attitude)] = human.Attitude;
            }
                break;
            case (EditorComponent editor, TrapEffect trap):
            {
                editor.Fields.Clear();
                editor.Fields[typeof(TrapEffect).GetField(nameof(TrapEffect.Mode))] = trap.Mode;
                editor.Fields[typeof(TrapEffect).GetField(nameof(TrapEffect.KillDelay))] = trap.KillDelay;
                editor.Fields[typeof(TrapEffect).GetField(nameof(TrapEffect.Damage))] = trap.Damage;
                editor.Fields[typeof(TrapEffect).GetField(nameof(TrapEffect.DamageRate))] = trap.DamageRate;
                editor.Fields[typeof(TrapEffect).GetField(nameof(TrapEffect.DamageType))] = trap.DamageType;
            }
                break;
            case (SerializableComponent serializable, TrapEffect trap):
            {
                serializable.Fields[nameof(TrapEffect.Mode)] = trap.Mode;
                serializable.Fields[nameof(TrapEffect.KillDelay)] = trap.KillDelay;
                serializable.Fields[nameof(TrapEffect.Damage)] = trap.Damage;
                serializable.Fields[nameof(TrapEffect.DamageRate)] = trap.DamageRate;
                serializable.Fields[nameof(TrapEffect.DamageType)] = trap.DamageType;
            }
                break;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SelectionMenu), "LateUpdate")]
    public static void LateUpdate(SelectionMenu __instance)
    {
        if (Input.GetKey(KeyCode.Escape))
        {
            var panel = __instance.MoveButton.transform.parent;
            foreach (var trigger in panel.GetComponentsInChildren<Toggle>()) trigger.isOn = false;
        }
        else if (Input.GetKey(KeyCode.Delete))
        {
            var delete = __instance.DeleteButton;
            delete.onClick.Invoke();
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SelectionMenu), "SetDefaultUi")]
    public static bool SetDefaultUi(SelectionMenu __instance, EditorComponent component, MemberInfo member)
    {
        // ReSharper disable once InvertIf
        if (member.DeclaringType == typeof(MovingObjectBehaviour) &&
            member.Name is nameof(MovingObjectBehaviour.Orientation))
        {
            // Hide for ObjectOrientation.Orientation
            if (component.Data.GetComponent<ObjectOrientation>()) return false;
            __instance.DirectionBinder().BindDirection(component, member);
            return false;
        }

        // ReSharper disable once InvertIf
        if (member.DeclaringType == typeof(ObjectOrientation) &&
            member.Name is "orientation")
        {
            __instance.DirectionBinder().BindDirection(component, member);
            return false;
        }

        // ReSharper disable once InvertIf
        if (member.GetMemberType() == typeof(Color))
        {
            // HexColorField
            __instance.TextBinder().BindString(component, member);
            return false;
        }

        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SupportedTypeBinder), "SetName")]
    public static bool SetName(this SupportedTypeBinder __instance, MemberInfo member)
    {
        var attribute = member.GetCustomAttribute<SerializeInEditorAttribute>();
        var name = attribute?.Name switch
        {
            null or "" => member.Name.SplitCamelCase(),
            "Loop Patrol" => member.Name is "loopMode" ? "Loop Mode" : attribute.Name,
            _ => attribute.Name
        };
        var text = __instance.Text;
        text.text = name;
        text.transform.parent.name = $"{name} Input";
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SupportedTypeBinder), "BindString")]
    public static bool BindString(SupportedTypeBinder __instance, EditorComponent component, MemberInfo member)
    {
        if (member.GetMemberType() != typeof(Color)) return true;
        __instance.SetName(member);
        var components = __instance.UiComponents;
        var input = (InputField)components[0];
        var normal = input.colors.normalColor;
        input.onEndEdit.RemoveAllListeners();
        input.onEndEdit.AddListener(text =>
        {
            if (ColorUtility.TryParseHtmlString(text, out var color))
            {
                input.colors = input.colors with { normalColor = normal };
                input.text = "#" + ColorUtility.ToHtmlStringRGBA(color);
                member.SetMemberValue(component.Data, color);
            }
            else
            {
                input.colors = input.colors with { normalColor = Color.red };
            }
        });
        var color = member.GetMemberValue<Color>(component.Data);
        input.text = "#" + ColorUtility.ToHtmlStringRGBA(color);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SupportedTypeBinder), "BindLocalizableString")]
    public static void BindLocalizable(SupportedTypeBinder __instance, EditorComponent component, MemberInfo member)
    {
        var components = __instance.UiComponents;
        var value = member.GetMemberValue<LocalizableString>(component.Data);
        var localizable = (LocalizableStringMenu)components[0];
        if (member.DeclaringType == typeof(TutorialSettings)) value.Category ??= "Tutorials";
        if (value.Category is null or "")
        {
            localizable.ToggleGroup.interactable = false;
        }
        else
        {
            localizable.UseStringCategory = false;
            localizable.Category = value.Category;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SupportedTypeBinder), "BindVector4Field")]
    public static void BindVector4Field(SupportedTypeBinder __instance, EditorComponent component, MemberInfo member)
    {
        var value = member.GetMemberValue<Vector4>(component.Data);
        var components = __instance.UiComponents;
        ((InputField)components[2]).text = $"{value.z}";
        ((InputField)components[3]).text = $"{value.w}";
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SupportedTypeBinder), "BindVector3Field")]
    public static void BindVector3Field(SupportedTypeBinder __instance, EditorComponent component, MemberInfo member)
    {
        // ReSharper disable once InvertIf
        if (member.DeclaringType == typeof(RayConeDetection) &&
            member.Name is nameof(RayConeDetection.GeneralDirection))
        {
            var input = __instance.Text.transform.parent;
            // Hide UnityEngine.Vector3.z
            input.Find("Container/Z Text").gameObject.SetActive(false);
            input.Find("Container/Z Input").gameObject.SetActive(false);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SupportedTypeBinder), "BindDirection")]
    public static bool BindDirection(SupportedTypeBinder __instance, EditorComponent component, MemberInfo member)
    {
        if (member.GetMemberType() == typeof(Vector3)) return true;
        __instance.SetName(member);
        var components = __instance.UiComponents;
        var l = (Toggle)components[0];
        var r = (Toggle)components[1];
        l.onValueChanged.RemoveAllListeners();
        r.onValueChanged.RemoveAllListeners();
        var a = Vector3.left as object;
        var b = Vector3.right as object;

        if (member.GetMemberType() == typeof(Vector2))
        {
            a = Vector2.left;
            b = Vector2.right;
        }
        else if (member.GetMemberType() == typeof(ObjectOrientation.Orientation))
        {
            a = ObjectOrientation.Orientation.Left;
            b = ObjectOrientation.Orientation.Right;
        }

        l.onValueChanged.AddListener(value => member.SetMemberValue(component.Data, value ? a : b));
        (member.GetMemberValue<object>(component.Data).Equals(a) ? l : r).isOn = true;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(SupportedTypeBinder), "BindEnumField")]
    public static bool BindEnumField(SupportedTypeBinder __instance, EditorComponent component, MemberInfo member)
    {
        if (member.GetMemberType() != typeof(Voice)) return true;
        __instance.SetName(member);
        var dropdown = (Dropdown)__instance.UiComponents[0];
        dropdown.onValueChanged.RemoveAllListeners();
        dropdown.onValueChanged.AddListener(value => member.SetMemberValue(component.Data, (Voice)value));

        foreach (var text in System.Enum.GetNames(typeof(Voice)))
        {
            dropdown.options.Add(new Dropdown.OptionData(text));
        }

        foreach (var (index, asset) in VoiceAsset.Elements)
        {
            while (index >= dropdown.options.Count)
            {
                dropdown.options.Add(new Dropdown.OptionData(index.ToString()));
            }

            dropdown.options[index].text = asset.name;
        }

        dropdown.value = (int)member.GetMemberValue<Voice>(component.Data);
        dropdown.RefreshShownValue();
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SignalReceiverLinker), "Start")]
    public static void Start(SignalReceiverLinker __instance)
    {
        switch (__instance.GetComponentInParent<BaseBehaviour>())
        {
            case MovingObjectBehaviour moving:
                __instance.AddReceiver(new ReceiverLink
                {
                    GameObject = moving.gameObject,
                    Component = moving,
                    Name = nameof(MovingObjectBehaviour.OnHitCharacter),
                    Title = "Hit"
                });
                break;
            case SentryGunBehaviour sentry:
                __instance.AddReceiver(new ReceiverLink
                {
                    GameObject = sentry.gameObject,
                    Component = sentry,
                    Name = nameof(SentryGunBehaviour.OnDamage),
                    Title = "Hit"
                });
                __instance.AddReceiver(new ReceiverLink
                {
                    GameObject = __instance.gameObject,
                    Component = sentry,
                    Name = nameof(SentryGunBehaviour.OnDie),
                    Title = "Break"
                });
                break;
            case CharacterBehaviour { Character: { } character }:
                __instance.AddReceiver(new ReceiverLink
                {
                    GameObject = __instance.gameObject,
                    Component = character,
                    Name = nameof(Character.OnDamage),
                    Title = "Hit"
                });
                __instance.AddReceiver(new ReceiverLink
                {
                    GameObject = __instance.gameObject,
                    Component = character,
                    Name = nameof(Character.OnDie),
                    Title = "Kill"
                });
                break;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(SignalSenderLinker), "Start")]
    public static void Start(SignalSenderLinker __instance)
    {
        // ReSharper disable once InvertIf
        // ReSharper disable once RedundantBoolCompare
        if (__instance.GetComponentInChildren<Health>() is { } health &&
            __instance.ExcludedGameObjects.Contains(health.gameObject) is false)
        {
            __instance.AddSender(new SenderLink
            {
                GameObject = health.gameObject,
                Component = health,
                SignalSender = health.OnDamage,
                Name = nameof(health.OnDamage),
                Title = nameof(health.OnDamage)
            });
            __instance.AddSender(new SenderLink
            {
                GameObject = health.gameObject,
                Component = health,
                SignalSender = health.OnDie,
                Name = nameof(health.OnDie),
                Title = nameof(health.OnDie)
            });
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PaintMenu), "FilterOnFirstLoad")]
    public static bool FilterOnFirstLoad(PaintMenu __instance)
    {
        if (!HasModChanged ||
            !__instance.gameObject.activeInHierarchy ||
            !ComponentSingleton<LevelEditorUi>.Instance.LevelEditor) return true;
        var input = __instance.transform.Find("Filter").GetComponent<InputField>();
        __instance.FlushAccordion();
        __instance.FilterList(input.text);
        __instance.FirstLoad = false;
        HasModChanged = false;
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PaintMenu), "FilterList", typeof(KeyValuePair<int, ListViewIcons>), typeof(string))]
    public static IEnumerator FilterList(
        IEnumerator __result,
        PaintMenu __instance,
        KeyValuePair<int, ListViewIcons> listView,
        string formattedFilter)
    {
        var descriptions = __instance.Elements[listView.Key];
        var item = __instance.AccordionItems[listView.Key];
        var opened = false;
        var list = listView.Value;
        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var description in descriptions)
        {
            // ReSharper disable once InvertIf
            if (description.Name.IndexOf(formattedFilter, System.StringComparison.InvariantCultureIgnoreCase) >= 0)
            {
                list.Add(description);
                item.SetActive(true);
                opened |= __instance.AccordionItems.Values.Any(i => i.Open);
                if (!opened || item.Id is "Gameplay") __instance.BrushList.Open(item);
                opened = true;
                yield return null;
            }
        }
    }

    extension(PaintMenu menu)
    {
        private Accordion BrushList =>
            Traverse.Create(menu).Field<Accordion>("brushList").Value;

        private bool FirstLoad
        {
            set => Traverse.Create(menu).Field<bool>("firstLoad").Value = value;
        }

        private Dictionary<int, List<ListViewIconsItemDescription>> Elements =>
            Traverse.Create(menu).Field<Dictionary<int, List<ListViewIconsItemDescription>>>("elements").Value;

        private Dictionary<int, AccordionItem> AccordionItems =>
            Traverse.Create(menu).Field<Dictionary<int, AccordionItem>>("accordionItems").Value;

        private void FlushAccordion()
        {
            menu.StopAllCoroutines();
            menu.Elements.Clear();
            Traverse.Create(menu).Method("FillAccordion").GetValue();
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LevelLoaderManager), "ResetLevelStates")]
    public static void ResetLevelStates(LevelLoaderManager __instance)
    {
        EvolutionSettings.Instance.Reset();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LevelSettingsMenu), "OnAwake")]
    public static void OnAwake(LevelSettingsMenu __instance)
    {
        var accordion = (RectTransform)__instance.transform.Find("Background/Container/Container/Accordion ");
        var Challenge_Header = (RectTransform)accordion.transform.Find("Challenge Header");
        var Challenge_Content = (RectTransform)accordion.transform.Find("Challenge Content");
        var Camera_Max_Zoom = (RectTransform)accordion.transform.Find("Camera Content/Max Zoom/");
        var Camera_Placement = (RectTransform)accordion.transform.Find("Camera Content/Camera placement/");
        var Evolution_Header = Object.Instantiate(original: Challenge_Header, parent: accordion);
        Evolution_Header.name = "Evolution Header";
        Evolution_Header.Find("Text").GetComponent<Text>().text = "Evolution";
        var Evolution_Content = Object.Instantiate(original: Challenge_Content, parent: accordion);
        Evolution_Content.name = "Evolution Content";
        Evolution_Content.DestroyChildren();
        var Explosion_Proof = Object.Instantiate(original: Camera_Max_Zoom, parent: Evolution_Content);
        Explosion_Proof.name = "Explosion Proof";
        Explosion_Proof.Find("Text").GetComponent<Text>().text = "Explosion Proof";
        EvolutionSettings.ExplosionProofSpinner =
            Explosion_Proof.Find("Spinner/SpinnerInput").GetComponent<SpinnerFloat>();
        var Asset_Override = Object.Instantiate(original: Camera_Placement, parent: Evolution_Content);
        Asset_Override.name = "Asset Override";
        Asset_Override.Find("Text").GetComponent<Text>().text = "Asset Override";
        Asset_Override.Find("Container/Place Camera").name = "Import";
        Asset_Override.Find("Container/Import/Text").GetComponent<Text>().text = "Import";
        Asset_Override.Find("Container/Bounds/").name = "Export";
        Asset_Override.Find("Container/Export/Text").GetComponent<Text>().text = "Export";
        EvolutionSettings.AssetOverrideImport =
            Asset_Override.Find("Container/Import").GetComponent<Button>();
        EvolutionSettings.AssetOverrideExport =
            Asset_Override.Find("Container/Export").GetComponent<Button>();
        accordion.GetComponent<Accordion>().DataSource.Add(new AccordionItem
        {
            Id = nameof(EvolutionSettings),
            ToggleObject = Evolution_Header.gameObject,
            ContentObject = Evolution_Content.gameObject,
            ContentObjectRect = Evolution_Content,
            ContentLayoutElement = Evolution_Content.GetComponent<LayoutElement>()
        });
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LevelSettingsMenu), "Start")]
    public static void Start(LevelSettingsMenu __instance)
    {
        EvolutionSettings.Instance.Bind();
    }

    extension(LevelSettingsMenu menu)
    {
        private Spinner MaxZombieSpinner => Traverse.Create(menu).Field<Spinner>("maxZombieSpinner").Value;

        private Spinner MaxEnemySpinner => Traverse.Create(menu).Field<Spinner>("maxEnemySpinner").Value;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LevelSettingsMenu), "InitGeneralSettings")]
    public static void InitGeneralSettings(LevelSettingsMenu __instance)
    {
        __instance.MaxZombieSpinner.Max = short.MaxValue;
        __instance.MaxEnemySpinner.Max = short.MaxValue;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(LevelSettingsMenu), "InitCameraSettings")]
    public static IEnumerable<CodeInstruction> InitCameraSettings(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            if (instruction.OperandIs(GameConf.MinZoom))
            {
                yield return instruction.Clone(0.5f);
            }
            else if (instruction.OperandIs(GameConf.MaxZoom))
            {
                yield return instruction.Clone(200f);
            }
            else
            {
                yield return instruction;
            }
        }
    }

    #endregion
}