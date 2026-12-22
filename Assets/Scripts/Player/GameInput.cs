// Baku Quarantine - toxunma (TouchControlsUI), giroskop və PC (klaviatura/siçan) girişinin ümumi qatı.
// PC: WASD, Shift qaçış, Space tullanma, C çömel (saxla = uzan), V bıçaq, G qumbara (saxla = bişir), F sirena,
//     B Təbərzin (saxla = doldur), E istifadə, X avadanlıq (qoy/götür/qalxan; qalxanda saxla = yerə sanc), R doldur, Q/təkər silah dəyiş, sağ düymə nişan, sol düymə atəş.
using BakuQuarantine.Core;
using UnityEngine;

namespace BakuQuarantine.Player
{
    public static class GameInput
    {
        // ---- toxunma UI-dan yazılır
        public static Vector2 TouchMove;
        public static bool TouchFire, TouchAds, TouchInteract, TouchCrouch, TouchGrenade, TouchSprint, TouchAxe, TouchGadget;
        static Vector2 _touchLook;
        static bool _reload, _swap, _jump, _knife, _tactical, _prone, _mine, _gadget, _ping;
        /// <summary>Joystiki yuxarı itələyib kilidə buraxanda: avtomatik qaçış (Böyük Qayıdış / PUBG).</summary>
        public static bool AutoRun;

        public static void AddLook(Vector2 pixels) => _touchLook += pixels;
        public static void PressReload() => _reload = true;
        public static void PressSwap() => _swap = true;
        public static void PressJump() => _jump = true;
        public static void PressKnife() => _knife = true;
        public static void PressTactical() => _tactical = true;
        public static void PressMine() => _mine = true;
        public static void PressProne() => _prone = true;
        public static void PressGadget() => _gadget = true;
        /// <summary>Birlikdə oyun: baxılan yeri yoldaşlara göstər.</summary>
        public static void PressPing() => _ping = true;

        /// <summary>Redaktorda da telefon düymələri qurulsun (mağaza şəkilləri).</summary>
        public static bool ForceTouch;
        public static bool UsingTouch => ForceTouch || Input.touchSupported && Application.isMobilePlatform;
        public static bool AutoFire => GameSettings.AutoFire;
        static bool Locked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>Köhnə çağırışlar üçün (ayarlar artıq GameSettings-dədir).</summary>
        public static void LoadPrefs() { _ = GameSettings.LookSensitivity; }

        public static void ResetTouch()
        {
            TouchMove = Vector2.zero; _touchLook = Vector2.zero;
            TouchFire = TouchAds = TouchInteract = TouchCrouch = TouchGrenade = TouchSprint = TouchAxe = TouchGadget = false;
            _reload = _swap = _jump = _knife = _tactical = _prone = _mine = _gadget = _ping = false; AutoRun = false;
        }

        public static Vector2 Move
        {
            get
            {
                if (AutoRun) return Vector2.up;
                if (TouchMove.sqrMagnitude > 0.0001f)
                {
                    // ölü zona (yüngül toxunuş titrətməsin) + yenidən miqyas: 0.12..1 -> 0..1
                    float m = TouchMove.magnitude;
                    if (m < 0.12f) return Vector2.zero;
                    return TouchMove / m * Mathf.Clamp01((m - 0.12f) / 0.88f);
                }
                var v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>Bu kadrda baxış dəyişməsi (dərəcə): toxunma (piksel), giroskop, PC siçan.</summary>
        public static Vector2 ConsumeLook(bool ads)
        {
            if (GamePause.Paused) { _touchLook = Vector2.zero; return Vector2.zero; }
            float sens = GameSettings.LookSensitivity * (ads ? GameSettings.AdsSensitivity : 1f);
            float pxToDeg = 0.12f * sens * (1080f / Mathf.Max(400f, Screen.height));
            var v = TouchLookFilter(_touchLook) * pxToDeg;
            _touchLook = Vector2.zero;
            if (Locked)
                v += new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.2f * sens;
            v += GyroLook(ads);
            if (GameSettings.InvertY) v.y = -v.y;
            return v;
        }

        public static Vector2 ConsumeLook() => ConsumeLook(false);

        // ---- toxunma baxışı: yavaş sürüşdürmədə kadr titrəməsi hamarlanır (incə nişan), sürətli
        //      sürüşdürmədə qazanc artır (180° dönüş üçün ekranı dəfələrlə silmək lazım deyil) - CODM/BO2 mobil hissi
        static Vector2 _prevLook;
        static Vector2 TouchLookFilter(Vector2 px)
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1f / 240f);
            if (px == Vector2.zero) { _prevLook = Vector2.zero; return px; }
            float h = 1080f / Mathf.Max(400f, Screen.height);
            float speed = px.magnitude * h / dt;            // 1080p ekran pikseli / s
            // yavaş: əvvəlki kadrla yarı-yarıya qarışdır (sensor küyü), sürətli: xam
            float smooth = Mathf.InverseLerp(900f, 250f, speed) * 0.5f;
            var outPx = Vector2.Lerp(px, (px + _prevLook) * 0.5f, smooth * 2f);
            _prevLook = px;
            if (GameSettings.LookAccel)
                outPx *= 1f + 0.6f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1400f, 4200f, speed));
            return outPx;
        }

        static bool _gyroOn;
        static Vector2 GyroLook(bool ads)
        {
            var mode = GameSettings.Gyro;
            bool want = UsingTouch && SystemInfo.supportsGyroscope && (mode == GyroMode.Always || (mode == GyroMode.AdsOnly && ads));
            if (want != _gyroOn) { _gyroOn = want; if (SystemInfo.supportsGyroscope) Input.gyro.enabled = want; }
            if (!want) return Vector2.zero;
            // landşaft: ekranın "yuxarı" oxu cihazın X oxudur (LandscapeRight-da tərsi)
            var r = Input.gyro.rotationRateUnbiased * Mathf.Rad2Deg * Time.deltaTime * GameSettings.GyroSensitivity;
            float s = Screen.orientation == ScreenOrientation.LandscapeRight ? -1f : 1f;
            return new Vector2(-r.x * s, r.y * s);
        }

        public static bool Fire => TouchFire || (Locked && Input.GetMouseButton(0));
        public static bool Ads => TouchAds || (Locked && Input.GetMouseButton(1));
        public static bool Interact => TouchInteract || Input.GetKey(KeyCode.E);
        public static bool Sprint => AutoRun || TouchSprint || Input.GetKey(KeyCode.LeftShift) || TouchMove.magnitude > 0.96f;
        public static bool CrouchHeld => TouchCrouch || Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl);
        public static bool GrenadeHeld => TouchGrenade || Input.GetKey(KeyCode.G);
        /// <summary>Təbərzin: saxla = doldur, burax = at.</summary>
        public static bool AxeHeld => TouchAxe || Input.GetKey(KeyCode.B);
        /// <summary>Avadanlıq düyməsi basılı saxlanılır (qalxanı yerə sancmaq).</summary>
        public static bool GadgetHeld => TouchGadget || Input.GetKey(KeyCode.X);

        public static bool ConsumeReload() { bool r = _reload || Input.GetKeyDown(KeyCode.R); _reload = false; return r; }
        public static bool ConsumeJump() { bool r = _jump || Input.GetKeyDown(KeyCode.Space); _jump = false; return r; }
        public static bool ConsumeKnife() { bool r = _knife || Input.GetKeyDown(KeyCode.V) || (Locked && Input.GetMouseButtonDown(2)); _knife = false; return r; }
        public static bool ConsumeProne() { bool r = _prone || Input.GetKeyDown(KeyCode.Z); _prone = false; return r; }
        public static bool ConsumeTactical() { bool r = _tactical || Input.GetKeyDown(KeyCode.F); _tactical = false; return r; }
        public static bool ConsumeMine() { bool r = _mine || Input.GetKeyDown(KeyCode.Alpha4); _mine = false; return r; }

        public static bool ConsumeGadget() { bool r = _gadget || Input.GetKeyDown(KeyCode.X); _gadget = false; return r; }

        public static bool ConsumePing() { bool r = _ping || Input.GetKeyDown(KeyCode.T); _ping = false; return r; }

        public static bool ConsumeSwap()
        {
            bool s = _swap || Input.GetKeyDown(KeyCode.Q) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.1f;
            _swap = false;
            return s;
        }

        /// <summary>PC: kliklə kursoru kilidlə, Esc ilə burax (redaktorda test üçün).</summary>
        public static void UpdateCursor()
        {
            if (UsingTouch) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else if (Input.GetMouseButtonDown(0) && !Locked &&
                     (UnityEngine.EventSystems.EventSystem.current == null || !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }
    }
}
