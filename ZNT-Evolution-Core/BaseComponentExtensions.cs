using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using JetBrains.Annotations;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ZNT.Evolution.Core.Editor;
using ZNT.LevelEditor;

namespace ZNT.Evolution.Core;

public static class BaseComponentExtensions
{
    extension(BaseComponent component)
    {
        [UsedImplicitly]
        public void SetVisible(bool value)
        {
            typeof(Visibility).GetTypeInfo()
                .GetDeclaredField("visible")
                .SetValueDirect(__makeref(component.EditorVisibility), value);
        }

        [UsedImplicitly]
        public void SetDevOnly(bool value)
        {
            typeof(Visibility).GetTypeInfo()
                .GetDeclaredField("devOnly")
                .SetValueDirect(__makeref(component.EditorVisibility), value);
        }

        [UsedImplicitly]
        public void SetIgnoreSerialization(bool value)
        {
            typeof(Visibility).GetTypeInfo()
                .GetDeclaredField("ignoreSerialization")
                .SetValueDirect(__makeref(component.EditorVisibility), value);
        }

        [UsedImplicitly]
        public T Delegate<T>(string method) where T : System.Delegate
        {
            return System.Delegate.CreateDelegate(typeof(T), component, method) as T;
        }

        [UsedImplicitly]
        public T Event<T>(string name) where T : UnityEventBase
        {
            return Traverse.Create(component).Field("events").Field<T>(name).Value;
        }
    }

    extension(SerialIdentifier identifier)
    {
        [UsedImplicitly]
        public void SetSerialize(bool value)
        {
            Traverse.Create(identifier).Field<bool>("serialize").Value = value;
        }
    }

    extension(TooltipReceiver tooltip)
    {
        [UsedImplicitly]
        public string Term
        {
            get => Traverse.Create(tooltip).Field<string>("text").Value;
            set => Traverse.Create(tooltip).Field<string>("text").Value = value;
        }

        [UsedImplicitly]
        public Vector2 Offset
        {
            get => Traverse.Create(tooltip).Field<Vector2>("offset").Value;
            set => Traverse.Create(tooltip).Field<Vector2>("offset").Value = value;
        }
    }

    extension(Dialogue dialogue)
    {
        [UsedImplicitly]
        public TMPro.TextMeshProUGUI Text =>
            Traverse.Create(dialogue).Field<TMPro.TextMeshProUGUI>("text").Value;
    }

    extension(Trigger trigger)
    {
        [UsedImplicitly]
        public TriggerType Type
        {
            get => Traverse.Create(trigger).Field<TriggerType>("Type").Value;
            set => Traverse.Create(trigger).Field<TriggerType>("Type").Value = value;
        }

        [UsedImplicitly]
        public T GetEffect<T>() where T : TriggerEffect
        {
            var effect = trigger.gameObject.GetComponentSafe<T>();
            Traverse.Create(trigger).Field<TriggerEffect[]>("effects").Value = null;
            _ = trigger.Effects;
            return effect;
        }
    }

    extension(RayConeDetection vision)
    {
        [UsedImplicitly]
        public bool NeedUpdate => Traverse.Create(vision).Field<bool>("needUpdate").Value;

        [UsedImplicitly]
        public Vector3 PreviousForward => Traverse.Create(vision).Field<Vector3>("previousFoward").Value;

        [UsedImplicitly]
        public Vector2[] Rays => Traverse.Create(vision).Field<Vector2[]>("rays").Value;

        [UsedImplicitly]
        public int Inverted => Traverse.Create(vision).Field<int>("inverted").Value;
    }

    extension(LaserAttachment attachment)
    {
        [UsedImplicitly]
        public LayerMask ObstacleLayers
        {
            get => Traverse.Create(attachment).Field<LayerMask>("obstacleLayers").Value;
            set => Traverse.Create(attachment).Field<LayerMask>("obstacleLayers").Value = value;
        }
    }

    extension(SpawnPoint spawn)
    {
        [UsedImplicitly]
        public Parameters SendParams => Traverse.Create(spawn).Field<Parameters>("sendParams").Value;

        [UsedImplicitly]
        public int RandomSeed
        {
            get => Traverse.Create(spawn).Field<int>("randomSeed").Value;
            set => Traverse.Create(spawn).Field<int>("randomSeed").Value = value;
        }

        [UsedImplicitly]
        public string SpawnType => spawn switch
        {
            CharacterSpawnPoint => Traverse.Create(spawn).Field<System.Enum>("spawnType").Value.ToString(),
            { SpawnableObjects.Count: 0 } => null,
            not null when spawn.SpawnableObjects.All(asset => asset is HumanAsset) => "Human",
            not null when spawn.SpawnableObjects.All(asset => asset is ZombieAsset) => "Zombie",
            not null when spawn.SpawnableObjects.All(asset => asset is MovingObjectAsset) => "Movement",
            _ => null
        };

        [UsedImplicitly]
        public void ShowDirection(bool value)
        {
            Traverse.Create(spawn).Field("levelEditorOptions").Field<bool>("ShowDirection").Value = value;
        }

        [UsedImplicitly]
        public void ShowSpeed(bool value)
        {
            Traverse.Create(spawn).Field("levelEditorOptions").Field<bool>("ShowSpeed").Value = value;
        }

        [UsedImplicitly]
        public void ShowDuration(bool value)
        {
            Traverse.Create(spawn).Field("levelEditorOptions").Field<bool>("ShowDuration").Value = value;
        }

        [UsedImplicitly]
        public void ShowMoveOnStart(bool value)
        {
            Traverse.Create(spawn).Field("levelEditorOptions").Field<bool>("ShowMoveOnStart").Value = value;
        }

        [UsedImplicitly]
        public void ShowDamages(bool value)
        {
            Traverse.Create(spawn).Field("levelEditorOptions").Field<bool>("ShowDamages").Value = value;
        }
    }

    extension(Health health)
    {
        [UsedImplicitly]
        public bool IsProxy
        {
            get => Traverse.Create(health).Field<bool>("isProxy").Value;
            set => Traverse.Create(health).Field<bool>("isProxy").Value = value;
        }

        [UsedImplicitly]
        public string ProxyId
        {
            get => Traverse.Create(health).Field<string>("proxyId").Value;
            set => Traverse.Create(health).Field<string>("proxyId").Value = value;
        }
    }

    extension(Weapon weapon)
    {
        [UsedImplicitly]
        public void SetMagazine(int size)
        {
            weapon.DefaultMag = new Magazine(size);
            weapon.Initialize();
        }
    }

    extension(Stopper stopper)
    {
        [UsedImplicitly]
        public BoxDetection Detector => Traverse.Create(stopper).Field<BoxDetection>("detector").Value;

        [UsedImplicitly]
        public int MaxOpponents => Traverse.Create(stopper).Field<int>("MaxOpponents").Value;

        [UsedImplicitly]
        public bool BlockOpponents => Traverse.Create(stopper).Field<bool>("blockOpponents").Value;
    }

    extension(Rage rage)
    {
        [UsedImplicitly]
        public bool RegisterHit()
        {
            var timer = Traverse.Create(rage).Field<Timer>("refillTimer").Value;
            var hits = Traverse.Create(rage).Field<int>("currentHitCount").Value;
            try
            {
                timer.Start();
                if (--hits > 0) return false;
                hits = rage.RefillOnEnraged ? rage.TargetHitCount : 0;
                timer.Stop();
                return true;
            }
            finally
            {
                Traverse.Create(rage).Field<Timer>("refillTimer").Value = timer;
                Traverse.Create(rage).Field<int>("currentHitCount").Value = hits;
            }
        }

        [UsedImplicitly]
        public GameObject Repulse
        {
            get => Traverse.Create(rage).Field<GameObject>("repulse").Value;
            set => Traverse.Create(rage).Field<GameObject>("repulse").Value = value;
        }
    }

    extension(Moveable mover)
    {
        [UsedImplicitly]
        public float WalkSpeed
        {
            get => Traverse.Create(mover).Field<float>("walkSpeed").Value;
            set => Traverse.Create(mover).Field<float>("walkSpeed").Value = value;
        }

        [UsedImplicitly]
        public float RunSpeed
        {
            get => Traverse.Create(mover).Field<float>("runSpeed").Value;
            set => Traverse.Create(mover).Field<float>("runSpeed").Value = value;
        }

        [UsedImplicitly]
        public float SprintSpeed
        {
            get => Traverse.Create(mover).Field<float>("sprintSpeed").Value;
            set => Traverse.Create(mover).Field<float>("sprintSpeed").Value = value;
        }

        [UsedImplicitly]
        public void SetGroundLayers(LayerMask value)
        {
            Traverse.Create(mover).Field<LayerMask>("groundLayers").Value = value;
        }

        [UsedImplicitly]
        public void HitGround(float velocity)
        {
            Traverse.Create(mover).Method("HitGround", [typeof(float)], [velocity]).GetValue();
        }

        [UsedImplicitly]
        public bool MatchOneWay(Collider2D collider, Vector2 direction)
        {
            return OneWayEditor.TryGetOneWay(collider, out var wall)
                ? wall.Direction == direction && wall.BlockLayer(mover.Body.gameObject.layer)
                : LayerMask.LayerToName(collider.gameObject.layer) is "Stairs" or "Stairs Top";
        }
    }

    extension(PropMoveable mover)
    {
        [UsedImplicitly]
        public void SetCurrentSpeed(float value)
        {
            Traverse.Create(mover).Field<float>("currentSpeed").Value = value;
        }
    }

    extension(Breakable breakable)
    {
        [UsedImplicitly]
        public bool IsOpenToAttack
        {
            get => Traverse.Create(breakable).Property<bool>("isOpenToAttack").Value;
            set => Traverse.Create(breakable).Property<bool>("isOpenToAttack").Value = value;
        }
    }

    extension(BaseAnimationController controller)
    {
        [UsedImplicitly]
        public void SetAnimator(SpriteAnimator value)
        {
            Traverse.Create(controller).Field<SpriteAnimator>("animator").Value = value;
        }
    }

    extension<T>(BehaviourAnimationController<T> controller) where T : BaseBehaviour
    {
        [UsedImplicitly]
        public T Behaviour => Traverse.Create(controller).Field<T>("Behaviour").Value;
    }

    extension<T>(PatrolActionUi<T> ui) where T : PatrolAction
    {
        [UsedImplicitly]
        public T Action => Traverse.Create(ui).Field<T>("Action").Value;
    }

    extension(CharacterBehaviour behaviour)
    {
        [UsedImplicitly]
        public bool IsTalking()
        {
            return Traverse.Create(typeof(Dialogue))
                .Field<Dictionary<Transform, Dialogue>>("Talking").Value
                .ContainsKey(behaviour.transform);
        }

        [UsedImplicitly]
        public void Dialogue(LocalizableString text, float duration, Voice voice)
        {
            var dialogue = ComponentSingleton<GamePoolManager>.Instance
                .Spawn(nameof(Dialogue)).GetComponent<Dialogue>();
            var patroller = behaviour.Character.Components.Patroller;
            dialogue.SetText(text, duration);
            dialogue.Show(patroller, patroller.DialogueOffset, voice);
        }
    }

    extension(HumanBehaviour behaviour)
    {
        [UsedImplicitly]
        public void MoveToTarget(Transform target)
        {
            Traverse.Create(behaviour).Method("MoveToTarget", [typeof(Transform)], [target]).GetValue();
        }

        [UsedImplicitly]
        public void SetTarget(Transform target)
        {
            Traverse.Create(behaviour).Method("SetTarget", [typeof(Transform)], [target]).GetValue();
        }
    }

    extension(MovingObjectBehaviour behaviour)
    {
        [UsedImplicitly]
        public Trigger DamageTrigger => Traverse.Create(behaviour).Field<Trigger>("damageTrigger").Value;

        [UsedImplicitly]
        public void SetOrientation(ObjectOrientation.Orientation value)
        {
            Traverse.Create(behaviour).Field<Vector3>("orientation").Value =
                value is ObjectOrientation.Orientation.Right ? Vector3.forward : Vector3.back;
        }
    }

    extension(PhysicObjectBehaviour behaviour)
    {
        [UsedImplicitly]
        public bool Exploded
        {
            get => Traverse.Create(behaviour).Field<bool>("exploded").Value;
            set => Traverse.Create(behaviour).Field<bool>("exploded").Value = value;
        }

        [UsedImplicitly]
        public void SendTargetDamage(GameObject target)
        {
            Traverse.Create(behaviour).Method("SendTargetDamage", [typeof(GameObject)], [target]).GetValue();
        }
    }

    extension(MineBehaviour behaviour)
    {
        [UsedImplicitly]
        public float Delay
        {
            get => Traverse.Create(behaviour).Field<float>("Delay").Value;
            set
            {
                Traverse.Create(behaviour).Field<float>("Delay").Value = value;
                Traverse.Create(behaviour).Field<WaitForSeconds>("waitForDelay").Value = new WaitForSeconds(value);
            }
        }

        [UsedImplicitly]
        public ExplosionAsset Explosion => Traverse.Create(behaviour).Field<ExplosionAsset>("explosion").Value;

        [UsedImplicitly]
        public Transform ExplosionPrefab
        {
            get => Traverse.Create(behaviour).Field<Transform>("explosionPrefab").Value;
            set => Traverse.Create(behaviour).Field<Transform>("explosionPrefab").Value = value;
        }

        [UsedImplicitly]
        public Trigger Trigger => Traverse.Create(behaviour).Field<Trigger>("trigger").Value;

        [UsedImplicitly]
        public MineAnimationController Animation =>
            Traverse.Create(behaviour).Field<MineAnimationController>("animation").Value;
    }

    extension(CorpseBehaviour behaviour)
    {
        [UsedImplicitly]
        public static Queue<CorpseBehaviour> AliveCorpses =>
            Traverse.Create<CorpseBehaviour>().Field<Queue<CorpseBehaviour>>("aliveCorpses").Value;

        [UsedImplicitly]
        public BoxCollider2D BoxCollider => Traverse.Create(behaviour).Field<BoxCollider2D>("boxCollider").Value;

        [UsedImplicitly]
        public CorpseParameter Parameters => Traverse.Create(behaviour).Field<CorpseParameter>("parameters").Value;
    }

    extension(SceneVisualEffect behaviour)
    {
        private DecorAsset Asset => behaviour.GetComponent<AssetComponent>()?.Asset as DecorAsset;

        [UsedImplicitly]
        public void PlayActivate() => behaviour.Tk2dAnimator.Play(behaviour.Asset?.ActivateAnimation);

        [UsedImplicitly]
        public void PlayDeactivate() => behaviour.Tk2dAnimator.Play(behaviour.Asset?.DeactivateAnimation);
    }

    extension(OneWayCollider wall)
    {
        [UsedImplicitly]
        public Orientation Orientation
        {
            get => Traverse.Create(wall).Field<Orientation>("orientation").Value;
            set => Traverse.Create(wall).Field<Orientation>("orientation").Value = value;
        }

        [UsedImplicitly]
        public BoxCollider2D Collider => Traverse.Create(wall).Field<BoxCollider2D>("collider").Value;

        [UsedImplicitly]
        public PlatformEffector2D Effector => Traverse.Create(wall).Field<PlatformEffector2D>("effector").Value;

        [UsedImplicitly]
        public void SetDirection(Vector2 value)
        {
            Traverse.Create(wall).Field<Vector2>("direction").Value = value;
        }

        [UsedImplicitly]
        public WallType Type
        {
            get => Traverse.Create(wall).Property<WallType>("Type").Value;
            set => Traverse.Create(wall).Property<WallType>("Type").Value = value;
        }
    }

    extension(SelectionMenu menu)
    {
        [UsedImplicitly]
        public EditorGameObject SerializeGameObject =>
            Traverse.Create(menu).Field<EditorGameObject>("serializeGameObject").Value;

        [UsedImplicitly]
        public SupportedTypePrefabs TypePrefabs =>
            Traverse.Create(menu).Field<SupportedTypePrefabs>("typePrefabs").Value;

        [UsedImplicitly]
        public SupportedTypePrefabs CustomDrawerPrefabs =>
            Traverse.Create(menu).Field<SupportedTypePrefabs>("customDrawerPrefabs").Value;

        [UsedImplicitly]
        public RectTransform MainContainer
        {
            get => Traverse.Create(menu).Field<RectTransform>("mainContainer").Value;
            set => Traverse.Create(menu).Field<RectTransform>("mainContainer").Value = value;
        }

        [UsedImplicitly]
        public ScrollRect ScrollRect =>
            Traverse.Create(menu).Field<ScrollRect>("scrollRect").Value;

        [UsedImplicitly]
        public InputField IdInputField =>
            Traverse.Create(menu).Field<InputField>("idInputField").Value;

        [UsedImplicitly]
        public Button ResetButton =>
            Traverse.Create(menu).Field<Button>("resetButton").Value;

        [UsedImplicitly]
        public Toggle MoveButton =>
            Traverse.Create(menu).Field<Toggle>("moveButton").Value;

        [UsedImplicitly]
        public Toggle CopyButton =>
            menu.MoveButton.transform.parent.Find("Copy Button")?.GetComponent<Toggle>();

        [UsedImplicitly]
        public Button DeleteButton =>
            Traverse.Create(menu).Field<Button>("deleteButton").Value;

        [UsedImplicitly]
        public Button DecorToBackButton =>
            Traverse.Create(menu).Field<Button>("decorToBackButton").Value;

        [UsedImplicitly]
        public InputField DecorIndexInputField =>
            Traverse.Create(menu).Field<InputField>("decorIndexInputField").Value;

        [UsedImplicitly]
        public Button DecorMinusButton =>
            Traverse.Create(menu).Field<Button>("decorMinusButton").Value;

        [UsedImplicitly]
        public Button DecorPlusButton =>
            Traverse.Create(menu).Field<Button>("decorPlusButton").Value;

        [UsedImplicitly]
        public Button DecorToFrontButton =>
            Traverse.Create(menu).Field<Button>("decorToFrontButton").Value;

        [UsedImplicitly]
        public SupportedTypeBinder TextBinder()
        {
            var prefab = menu.TypePrefabs[EditorComponent.SupportedType.String];
            return menu.InstantiateCustomBinder(prefab);
        }

        [UsedImplicitly]
        public SupportedTypeBinder ListBinder()
        {
            return menu.InstantiateCustomBinder(menu.CustomBinders.IntStringList);
        }

        [UsedImplicitly]
        public SupportedTypeBinder DirectionBinder()
        {
            var prefab = menu.CustomDrawerPrefabs[EditorComponent.SupportedType.Vector3];
            return menu.InstantiateCustomBinder(prefab);
        }
    }

    extension(SupportedTypeBinder binder)
    {
        [UsedImplicitly]
        public UIBehaviour[] UiComponents
        {
            get => Traverse.Create(binder).Field<UIBehaviour[]>("uiComponents").Value;
            set => Traverse.Create(binder).Field<UIBehaviour[]>("uiComponents").Value = value;
        }

        [UsedImplicitly]
        public Text Text => Traverse.Create(binder).Field<Text>("text").Value;
    }

    extension(LocalizableStringMenu localizable)
    {
        [UsedImplicitly]
        public bool UseStringCategory
        {
            get => Traverse.Create(localizable).Field<bool>("useStringCategory").Value;
            set => Traverse.Create(localizable).Field<bool>("useStringCategory").Value = value;
        }

        [UsedImplicitly]
        public string Category
        {
            get => Traverse.Create(localizable).Field<string>("category").Value;
            set => Traverse.Create(localizable).Field<string>("category").Value = value;
        }

        [UsedImplicitly]
        public CanvasGroup ToggleGroup => Traverse.Create(localizable).Field<CanvasGroup>("toggleGroup").Value;

        [UsedImplicitly]
        public Toggle LocalizeToggle => Traverse.Create(localizable).Field<Toggle>("localizeToggle").Value;

        [UsedImplicitly]
        public InputField ContentField => Traverse.Create(localizable).Field<InputField>("contentField").Value;

        [UsedImplicitly]
        public Text Placeholder => (Text)localizable.ContentField.placeholder;
    }

    extension(TutorialPageMenu page)
    {
        [UsedImplicitly]
        public LocalizableStringMenu TitleMenu =>
            Traverse.Create(page).Field<LocalizableStringMenu>("titleMenu").Value;

        [UsedImplicitly]
        public LocalizableStringMenu TextMenu =>
            Traverse.Create(page).Field<LocalizableStringMenu>("textMenu").Value;
    }

    extension(ZNT.LevelEditor.MainMenu menu)
    {
        [UsedImplicitly]
        public Text LevelName => Traverse.Create(menu).Field<Text>("levelName").Value;
    }

    extension(EditChapterMenu menu)
    {
        [UsedImplicitly]
        public Dropdown SourceDropdown => Traverse.Create(menu).Field<Dropdown>("sourceDropdown").Value;
    }

    extension(LoadLevelMenu menu)
    {
        [UsedImplicitly]
        public Dropdown SourceDropdown => Traverse.Create(menu).Field<Dropdown>("sourceDropdown").Value;
    }

    extension(NewLevelMenu menu)
    {
        [UsedImplicitly]
        public Dropdown LevelSource => Traverse.Create(menu).Field<Dropdown>("levelSource").Value;
    }

    extension(SignalReceiverLinker linker)
    {
        [UsedImplicitly]
        public void AddReceiver(ReceiverLink link)
        {
            Traverse.Create(linker).Method("AddReceiver", link.Component, link).GetValue();
        }
    }

    extension(SignalSenderLinker linker)
    {
        [UsedImplicitly]
        public void AddSender(SenderLink link)
        {
            Traverse.Create(linker).Method("AddSender", link.Component, link).GetValue();
        }
    }

    extension(WeatherRain weather)
    {
        [UsedImplicitly]
        public float Intensity
        {
            get => Traverse.Create(weather).Field<float>("intensity").Value;
            set => Traverse.Create(weather).Field<float>("intensity").Value = value;
        }

        [UsedImplicitly]
        public float Angle
        {
            get => Traverse.Create(weather).Field<float>("angle").Value;
            set => Traverse.Create(weather).Field<float>("angle").Value = value;
        }

        [UsedImplicitly]
        public Vector2 Speed
        {
            get => Traverse.Create(weather).Field<Vector2>("speed").Value;
            set => Traverse.Create(weather).Field<Vector2>("speed").Value = value;
        }

        [UsedImplicitly]
        public Vector4 Density
        {
            get => Traverse.Create(weather).Field<Vector4>("density").Value;
            set => Traverse.Create(weather).Field<Vector4>("density").Value = value;
        }

        [UsedImplicitly]
        public float Length
        {
            get => Traverse.Create(weather).Field<float>("length").Value;
            set => Traverse.Create(weather).Field<float>("length").Value = value;
        }

        [UsedImplicitly]
        public RainEffect RainEffect
        {
            get => Traverse.Create(weather).Field<RainEffect>("rainEffect").Value;
            set => Traverse.Create(weather).Field<RainEffect>("rainEffect").Value = value;
        }
    }

    extension(TutorialScreen screen)
    {
        [UsedImplicitly]
        public int NewsCount =>
            Traverse.Create(screen).Field<int>("newsCount").Value;

        [UsedImplicitly]
        public RectTransform NewsContainer =>
            Traverse.Create(screen).Field<RectTransform>("newsContainer").Value;

        [UsedImplicitly]
        public RectTransform NewsPrefab =>
            Traverse.Create(screen).Field<RectTransform>("newsPrefab").Value;

        [UsedImplicitly]
        public TutorialSettings TutorialSettings =>
            Traverse.Create(screen).Field<TutorialSettings>("tutorialSettings").Value;

        [UsedImplicitly]
        public Dictionary<string, TMPro.TextMeshProUGUI> CurrentNews =>
            Traverse.Create(screen).Field<Dictionary<string, TMPro.TextMeshProUGUI>>("currentNews").Value;

        [UsedImplicitly]
        public void AddScrollRecycler(RectTransform target)
        {
            Traverse.Create(screen).Method("AddScrollRecycler", [typeof(RectTransform)], [target]).GetValue();
        }
    }

    extension(ObjectSettings settings)
    {
        [UsedImplicitly]
        public LevelElement Element =>
            Traverse.Create(settings).Field<LevelElement>("element").Value;

        [UsedImplicitly]
        public LevelLoaderManager LevelManager =>
            Traverse.Create(settings).Field<LevelLoaderManager>("levelManager").Value;

        [UsedImplicitly]
        public Rotorz.Tile.TileSystem TileSystem =>
            Traverse.Create(settings).Field<Rotorz.Tile.TileSystem>("tileSystem").Value;
    }
}