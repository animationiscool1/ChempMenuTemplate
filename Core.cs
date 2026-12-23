using System;
using System.Collections.Generic;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(ChempMenu.Core), "ChempMenu", "1.0.0", "AnAnimator", null)]
[assembly: MelonGame("XORWIRE Games", "Chemp Physics")]

// Rewrite of the menu from ii's Stupid Template (Apache 2.0) for MelonLoader / Chemp Physics.
namespace ChempMenu
{
    // ───────────────────────── SETTINGS ─────────────────────────
    internal static class Settings
    {
        public const string Title = "Chemp Menu";
        public static bool RightHanded = false;      // false = menu on LeftHandPhysics
        public static bool Notifications = true;
        public static bool FpsCounter = true;
        public const int ButtonsPerPage = 8;

        // Change these if the menu sits or faces wrong on your hand.
        public static readonly Vector3 LeftMenuOffset = new Vector3(0.08f, 0f, 0.03f);
        public static readonly Vector3 RightMenuOffset = new Vector3(-0.08f, 0f, 0.03f);
        public static Quaternion LeftMenuRotation => Quaternion.LookRotation(Vector3.left, Vector3.forward);
        public static Quaternion RightMenuRotation => Quaternion.LookRotation(Vector3.right, Vector3.forward);

        // The small ball on your other hand that presses buttons.
        public static readonly Vector3 PointerOffset = new Vector3(0f, 0f, 0.1f);
    }

    internal class Button
    {
        public string Text;
        public Func<string> Label;    // optional changing label
        public bool Toggle = true;
        public bool Enabled;
        public Action Method;         // every frame while enabled (or once if not a toggle)
        public Action OnEnable;
        public Action OnDisable;
    }

    public class Core : MelonMod
    {
        public override void OnInitializeMelon()
        {
            Input.Init();
            Menu.BuildButtons();
            LoggerInstance.Msg("Initialized. Y (or B) / hold Q opens the menu.");
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName) => Menu.Reset();

        public override void OnUpdate()
        {
            if (!Rig.Find()) return;
            Menu.RunMods();
        }

        // LateUpdate so the menu follows where the hands ended up this frame.
        public override void OnLateUpdate()
        {
            if (!Rig.Find()) return;
            Rig.TrackVelocity();
            Menu.Update();
            Notify.Update();
        }
    }

    // ───────────────────────── INPUT ─────────────────────────
    internal static class Input
    {
        private static InputAction lMenu, rMenu, rFly, lGrip, rGrip, rTrigger;

        public static void Init()
        {
            lMenu = Make("LeftHand", "secondaryButton");
            rMenu = Make("RightHand", "secondaryButton");
            rFly = Make("RightHand", "primaryButton");
            lGrip = Make("LeftHand", "grip");
            rGrip = Make("RightHand", "grip");
            rTrigger = Make("RightHand", "trigger");
        }

        private static InputAction Make(string hand, string control)
        {
            var action = new InputAction(hand + control, InputActionType.Value,
                "<XRController>{" + hand + "}/" + control, null, null, null);
            action.Enable();
            return action;
        }

        private static bool Down(InputAction a) => a.ReadValue<float>() > 0.5f;

        public static bool MenuButton => Down(Settings.RightHanded ? rMenu : lMenu);
        public static bool Fly => Down(rFly);
        public static bool LeftGrip => Down(lGrip);
        public static bool RightGrip => Down(rGrip);
        public static bool RightTrigger => Down(rTrigger);
        public static bool Keyboard => UnityEngine.InputSystem.Keyboard.current != null
                                       && UnityEngine.InputSystem.Keyboard.current.qKey.isPressed;
    }

    // ───────────────────────── GAME OBJECTS ─────────────────────────
    internal static class Rig
    {
        public static Transform Root, LeftHand, RightHand;
        public static Vector3 LeftVelocity, RightVelocity;
        private static Vector3 lastLeft, lastRight;
        private static Camera camera;

        public static bool Find()
        {
            if (Root != null && LeftHand != null && RightHand != null) return true;

            var root = GameObject.Find("PhysRig");
            if (root == null) root = GameObject.Find("Rig");
            if (root == null) return false;   // loading screen

            Root = root.transform;
            LeftHand = Root.Find("PhysStuff/LeftHandPhysics");
            RightHand = Root.Find("PhysStuff/RightHandPhysics");
            if (LeftHand == null || RightHand == null) return false;

            lastLeft = LeftHand.position;
            lastRight = RightHand.position;
            return true;
        }

        public static Camera Head
        {
            get
            {
                if (camera == null || !camera.isActiveAndEnabled)
                {
                    camera = Camera.main;
                    if (camera == null && Root != null) camera = Root.GetComponentInChildren<Camera>();
                }
                return camera;
            }
        }

        public static void TrackVelocity()
        {
            if (Time.deltaTime <= 0f) return;
            LeftVelocity = Vector3.Lerp(LeftVelocity, (LeftHand.position - lastLeft) / Time.deltaTime, 0.3f);
            RightVelocity = Vector3.Lerp(RightVelocity, (RightHand.position - lastRight) / Time.deltaTime, 0.3f);
            lastLeft = LeftHand.position;
            lastRight = RightHand.position;
        }

        // Moves the whole physics rig (body and hands) and stops its momentum.
        public static void Move(Vector3 delta)
        {
            Root.position += delta;
            foreach (var body in Root.GetComponentsInChildren<Rigidbody>())
            {
                body.position = body.transform.position;
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
        }
    }

    // ───────────────────────── LOOKS ─────────────────────────
    internal static class Draw
    {
        private static Material background, off, on;

        public static Material Background => background != null ? background : (background = NewMaterial(Color.magenta));
        public static Material Off => off != null ? off : (off = NewMaterial(Color.black));
        public static Material On => on != null ? on : (on = NewMaterial(Color.magenta));

        public static void Animate()
        {
            Color rainbow = Color.HSVToRGB((Time.time * 0.5f) % 1f, 1f, 0.8f);
            Background.color = rainbow;
            On.color = rainbow;
        }

        public static Material NewMaterial(Color color)
        {
            // The default primitive material can show up pink, so pick a shader that exists.
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var material = new Material(shader);
            material.color = color;
            material.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return material;
        }

        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale,
                                       Material material, bool keepCollider = false)
        {
            var obj = GameObject.CreatePrimitive(type);
            if (!keepCollider) UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
            if (parent != null) obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            return obj;
        }

        public static TextMeshPro Text(Transform parent, string value, Vector3 position, Vector2 size)
        {
            var obj = new GameObject("Text");
            obj.transform.SetParent(parent, false);
            var text = obj.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = size;
            text.rectTransform.localPosition = position;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.01f;
            text.fontSizeMax = 2f;
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = FontStyles.Italic;
            text.color = Color.white;
            text.text = value;
            return text;
        }
    }

    // ───────────────────────── MENU ─────────────────────────
    internal static class Menu
    {
        private class Pressable
        {
            public string Id;
            public Transform Box;
            public Action Press;
        }

        private static Button[][] buttons;
        private static readonly List<Pressable> pressables = new List<Pressable>();
        private static GameObject menu, pointer;
        private static TextMeshPro fps;
        private static int category, page;
        private static string touching;
        private static float cooldown;

        // ── ADD YOUR BUTTONS HERE ──
        public static void BuildButtons()
        {
            Button Go(string text, int target) =>
                new Button { Text = text, Toggle = false, Method = () => { category = target; page = 0; } };

            buttons = new[]
            {
                new[] // 0: main
                {
                    Go("Settings", 1),
                    Go("Movement Mods", 2),
                },
                new[] // 1: settings
                {
                    Go("Return to Main", 0),
                    new Button { Text = "Right Hand", OnEnable = () => Settings.RightHanded = true,
                                 OnDisable = () => Settings.RightHanded = false },
                    new Button { Text = "Notifications", Enabled = true, OnEnable = () => Settings.Notifications = true,
                                 OnDisable = () => Settings.Notifications = false },
                    new Button { Text = "FPS Counter", Enabled = true, OnEnable = () => Settings.FpsCounter = true,
                                 OnDisable = () => Settings.FpsCounter = false },
                    new Button { Text = "Fly Speed", Toggle = false, Method = Mods.ChangeFlySpeed,
                                 Label = () => "Fly Speed [" + Mods.FlySpeedName + "]" },
                },
                new[] // 2: movement
                {
                    Go("Return to Main", 0),
                    new Button { Text = "Platforms", Method = Mods.Platforms, OnDisable = Mods.RemovePlatforms },
                    new Button { Text = "Fly", Method = Mods.Fly },
                    new Button { Text = "Teleport Gun", Method = Mods.TeleportGun, OnDisable = Mods.HideGun },
                },
            };
        }

        public static void Reset()
        {
            Close(false);
            Mods.RemovePlatforms();
            Mods.HideGun();
            Notify.Clear();
        }

        public static void RunMods()
        {
            foreach (var list in buttons)
                foreach (var button in list)
                    if (button.Toggle && button.Enabled && button.Method != null)
                        Safe(button.Method, button.Text);
        }

        private static void Safe(Action action, string name)
        {
            try { action?.Invoke(); }
            catch (Exception e) { MelonLogger.Error(name + ": " + e); }
        }

        public static void Update()
        {
            bool keyboard = Input.Keyboard;
            if (!keyboard && !Input.MenuButton)
            {
                if (menu != null) Close(true);
                return;
            }

            if (menu == null) Create();
            Draw.Animate();
            Place(keyboard);
            if (fps != null) fps.text = "FPS: " + Mathf.CeilToInt(1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f));

            if (keyboard) MouseClick();
            else TouchPress();
        }

        private static void Place(bool keyboard)
        {
            if (keyboard && Rig.Head != null)
            {
                Transform head = Rig.Head.transform;
                menu.transform.SetPositionAndRotation(head.position + head.forward * 0.55f, head.rotation);
                pointer.SetActive(false);
                return;
            }

            bool right = Settings.RightHanded;
            Transform hand = right ? Rig.RightHand : Rig.LeftHand;
            Transform other = right ? Rig.LeftHand : Rig.RightHand;

            menu.transform.SetPositionAndRotation(
                hand.position + hand.rotation * (right ? Settings.RightMenuOffset : Settings.LeftMenuOffset),
                hand.rotation * (right ? Settings.RightMenuRotation : Settings.LeftMenuRotation));

            pointer.SetActive(true);
            pointer.transform.position = other.position + other.rotation * Settings.PointerOffset;
        }

        private static void Create()
        {
            menu = new GameObject("ChempMenu");
            pressables.Clear();
            Transform root = menu.transform;

            Draw.Shape(PrimitiveType.Cube, root, Vector3.zero, new Vector3(0.3f, 0.3825f, 0.01f), Draw.Background);
            Draw.Text(root, Settings.Title + " [" + (page + 1) + "]", new Vector3(0f, 0.165f, -0.011f),
                      new Vector2(0.28f, 0.035f));
            fps = Settings.FpsCounter
                ? Draw.Text(root, "FPS", new Vector3(0f, 0.135f, -0.011f), new Vector2(0.28f, 0.022f))
                : null;

            Add("prev", "<", new Vector3(-0.195f, 0f, 0f), new Vector2(0.06f, 0.344f), false, () => ChangePage(-1));
            Add("next", ">", new Vector3(0.195f, 0f, 0f), new Vector2(0.06f, 0.344f), false, () => ChangePage(1));

            var list = buttons[category];
            for (int i = 0; i < Settings.ButtonsPerPage; i++)
            {
                int index = page * Settings.ButtonsPerPage + i;
                if (index >= list.Length) break;

                Button button = list[index];
                Add(category + ":" + index, button.Label != null ? button.Label() : button.Text,
                    new Vector3(0f, 0.107f - i * 0.03825f, 0f), new Vector2(0.27f, 0.0306f),
                    button.Enabled, () => Press(button));
            }

            pointer = Draw.Shape(PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * 0.015f, Draw.Background);
        }

        private static void Add(string id, string label, Vector3 position, Vector2 size, bool enabled, Action press)
        {
            position.z = -0.008f;
            var box = Draw.Shape(PrimitiveType.Cube, menu.transform, position, new Vector3(size.x, size.y, 0.006f),
                                 enabled ? Draw.On : Draw.Off);
            position.z = -0.012f;
            Draw.Text(menu.transform, label, position, new Vector2(size.x * 0.95f, Mathf.Min(size.y * 0.85f, 0.05f)));
            pressables.Add(new Pressable { Id = id, Box = box.transform, Press = press });
        }

        // Pointer ball poking a button. It has to leave before the same button can fire again.
        private static void TouchPress()
        {
            Vector3 point = pointer.transform.position;
            foreach (var p in pressables)
            {
                Vector3 local = p.Box.InverseTransformPoint(point);
                if (Mathf.Abs(local.x) > 0.5f || Mathf.Abs(local.y) > 0.5f || Mathf.Abs(local.z) > 1.5f) continue;

                if (touching != p.Id && Time.time > cooldown)
                {
                    touching = p.Id;
                    cooldown = Time.time + 0.2f;
                    p.Press();
                }
                return;
            }
            touching = null;
        }

        private static void MouseClick()
        {
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame || Rig.Head == null) return;

            Ray ray = Rig.Head.ScreenPointToRay(Mouse.current.position.ReadValue());
            foreach (var p in pressables)
            {
                // Intersect the mouse ray with the button's front plane.
                Vector3 origin = p.Box.InverseTransformPoint(ray.origin);
                Vector3 direction = p.Box.InverseTransformPoint(ray.origin + ray.direction) - origin;
                if (Mathf.Abs(direction.z) < 0.0001f) continue;

                Vector3 hit = origin + direction * ((-0.5f - origin.z) / direction.z);
                if (Mathf.Abs(hit.x) > 0.5f || Mathf.Abs(hit.y) > 0.5f) continue;

                p.Press();
                return;
            }
        }

        private static void ChangePage(int step)
        {
            int pages = Mathf.Max(1, (buttons[category].Length + Settings.ButtonsPerPage - 1) / Settings.ButtonsPerPage);
            page = (page + step + pages) % pages;
            Rebuild();
        }

        private static void Press(Button button)
        {
            if (button.Toggle)
            {
                button.Enabled = !button.Enabled;
                Safe(button.Enabled ? button.OnEnable : button.OnDisable, button.Text);
                Notify.Send((button.Enabled ? "<color=green>ENABLED</color> " : "<color=red>DISABLED</color> ") + button.Text);
            }
            else Safe(button.Method, button.Text);

            Rebuild();
        }

        // Callers return right after this, because it replaces the pressables list.
        private static void Rebuild()
        {
            bool keyboard = Input.Keyboard;
            Close(false);
            Create();
            Place(keyboard);
        }

        private static void Close(bool drop)
        {
            if (pointer != null) UnityEngine.Object.Destroy(pointer);
            pointer = null;
            if (menu == null) return;

            if (drop && Rig.LeftHand != null)
            {
                var body = menu.AddComponent<Rigidbody>();
                body.linearVelocity = Settings.RightHanded ? Rig.RightVelocity : Rig.LeftVelocity;
                UnityEngine.Object.Destroy(menu, 2f);
            }
            else UnityEngine.Object.Destroy(menu);

            menu = null;
            fps = null;
            pressables.Clear();
        }
    }

    // ───────────────────────── MODS ─────────────────────────
    internal static class Mods
    {
        private static readonly float[] speeds = { 2f, 4f, 7f, 12f, 20f };
        private static readonly string[] speedNames = { "Very Slow", "Slow", "Normal", "Fast", "Very Fast" };
        private static int speed = 2;
        public static string FlySpeedName => speedNames[speed];
        public static void ChangeFlySpeed() => speed = (speed + 1) % speeds.Length;

        public static void Fly()
        {
            if (Input.Fly && Rig.Head != null)
                Rig.Move(Rig.Head.transform.forward * speeds[speed] * Time.deltaTime);
        }

        private static GameObject leftPlatform, rightPlatform;

        public static void Platforms()
        {
            Platform(ref leftPlatform, Input.LeftGrip, Rig.LeftHand);
            Platform(ref rightPlatform, Input.RightGrip, Rig.RightHand);
            Draw.Animate();
        }

        private static void Platform(ref GameObject platform, bool held, Transform hand)
        {
            if (held && platform == null)
            {
                platform = Draw.Shape(PrimitiveType.Cube, null, hand.position + Vector3.down * 0.08f,
                                      new Vector3(0.3f, 0.025f, 0.4f), Draw.Background, true);
                platform.transform.rotation = Quaternion.Euler(0f, hand.eulerAngles.y, 0f);
            }
            else if (!held && platform != null)
            {
                UnityEngine.Object.Destroy(platform);
                platform = null;
            }
        }

        public static void RemovePlatforms()
        {
            if (leftPlatform != null) UnityEngine.Object.Destroy(leftPlatform);
            if (rightPlatform != null) UnityEngine.Object.Destroy(rightPlatform);
            leftPlatform = rightPlatform = null;
        }

        private static GameObject target;
        private static LineRenderer line;
        private static bool triggerWasDown;

        public static void TeleportGun()
        {
            bool trigger = Input.RightTrigger;
            bool fired = trigger && !triggerWasDown;
            triggerWasDown = trigger;

            if (!Input.RightGrip) { HideGun(); return; }

            Vector3 start = Rig.RightHand.position;
            Vector3 direction = Rig.RightHand.forward;
            bool found = Raycast(start, direction, out Vector3 end);

            if (target == null)
            {
                target = Draw.Shape(PrimitiveType.Sphere, null, end, Vector3.one * 0.15f, Draw.Background);
                line = new GameObject("ChempMenuGunLine").AddComponent<LineRenderer>();
                line.sharedMaterial = Draw.Background;
                line.startWidth = line.endWidth = 0.015f;
                line.positionCount = 2;
            }

            Draw.Animate();
            target.transform.position = end;
            line.SetPosition(0, start);
            line.SetPosition(1, end);

            if (fired && found && Rig.Head != null)
            {
                // Put the head about 1.6 m above the point you aimed at.
                Rig.Move(end + Vector3.up * 1.6f - Rig.Head.transform.position);
            }
        }

        // Raycast that skips your own body and hands.
        private static bool Raycast(Vector3 start, Vector3 direction, out Vector3 point)
        {
            Vector3 origin = start;
            for (int i = 0; i < 10; i++)
            {
                if (!Physics.Raycast(origin, direction, out RaycastHit hit, 500f)) break;
                if (hit.transform != null && !hit.transform.IsChildOf(Rig.Root))
                {
                    point = hit.point;
                    return true;
                }
                origin = hit.point + direction * 0.05f;
            }
            point = start + direction * 50f;
            return false;
        }

        public static void HideGun()
        {
            if (target != null) UnityEngine.Object.Destroy(target);
            if (line != null) UnityEngine.Object.Destroy(line.gameObject);
            target = null;
            line = null;
        }
    }

    // ───────────────────────── NOTIFICATIONS ─────────────────────────
    internal static class Notify
    {
        private static TextMeshPro text;
        private static float hideAt;

        public static void Send(string message)
        {
            if (!Settings.Notifications) return;
            if (text == null) text = Draw.Text(null, "", Vector3.zero, new Vector2(0.5f, 0.05f));
            text.text = message;
            hideAt = Time.time + 2.5f;
        }

        public static void Update()
        {
            if (text == null) return;
            if (Time.time > hideAt || Rig.Head == null) { Clear(); return; }

            Transform head = Rig.Head.transform;
            text.transform.SetPositionAndRotation(
                head.position + head.forward * 0.8f - head.up * 0.25f, head.rotation);
        }

        public static void Clear()
        {
            if (text != null) UnityEngine.Object.Destroy(text.gameObject);
            text = null;
        }
    }
}
