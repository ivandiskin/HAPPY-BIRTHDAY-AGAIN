using UnityEngine;
using UnityEngine.InputSystem;

namespace HBA
{
    /// <summary>F1 — админ-режим для проверки визуала: фаза дня/ночи, конфеты, желания, перезапуск.</summary>
    public class AdminMenu : MonoBehaviour
    {
        bool _open;
        float _light;
        Vector2 _scroll;
        Game _g;
        GUIStyle _box;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!FindFirstObjectByType<AdminMenu>())
                new GameObject("AdminMenu").AddComponent<AdminMenu>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame)
            {
                _open = !_open;
                if (_open) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
                else if (Game.I && Game.I.Phase is Phase.Day or Phase.Morning or Phase.Night) PlayerMotor.LockCursor(true);
            }
        }

        void OnGUI()
        {
            if (!_open) return;
            _g = Game.I;
            if (!_g) return;
            if (_box == null) { _box = new GUIStyle(GUI.skin.box); _box.normal.background = Texture2D.grayTexture; }
            float s = Mathf.Max(1f, Screen.height / 720f);
            GUIUtility.ScaleAroundPivot(new Vector2(s, s), Vector2.zero);
            GUILayout.BeginArea(new Rect(10, 10, 330, Screen.height / s - 20), _box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label($"АДМИН (F1)   фаза: {_g.Phase}   день {Progress.D.day}   конфет {Progress.D.candy}");

            GUILayout.Space(6);
            GUILayout.Label("Свет: день ← → ночь");
            float l = GUILayout.HorizontalSlider(_light, 0f, 1f);
            if (!Mathf.Approximately(l, _light)) { _light = l; if (_g.atmosphere) _g.atmosphere.Set(_light); }

            GUILayout.Space(6);
            if (GUILayout.Button("Закончить день (свечи сгорели → ночь)")) _g.AdminEndDay();
            if (GUILayout.Button("Лечь спать сейчас (ночь → желания)")) _g.AdminSleepNow();
            if (GUILayout.Button("Перезапустить игру с нуля")) { _open = false; _g.AdminRestart(); }

            GUILayout.Space(6);
            if (GUILayout.Button("+100 конфет")) Progress.AddCandy(100);
            if (GUILayout.Button("+1000 конфет")) Progress.AddCandy(1000);
            if (GUILayout.Button("Следующая стадия рук/героя (бахрома)")) { Progress.D.wishNights = Progress.FringeStage switch { 0 => 1, 1 => 3, 2 => 5, _ => 0 }; if (_g.fists) _g.fists.SetFringe(Progress.FringeStage); }
            if (GUILayout.Button("Маска для сна вкл/выкл")) { _g.ToggleMaskForce(); }

            GUILayout.Space(6);
            GUILayout.Label("Уровни желаний (на следующее утро):");
            foreach (WishKind k in System.Enum.GetValues(typeof(WishKind)))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{k}: {Progress.Level(k)}", GUILayout.Width(140));
                if (GUILayout.Button("-", GUILayout.Width(40))) Progress.D.wish[(int)k] = Mathf.Max(0, Progress.D.wish[(int)k] - 1);
                if (GUILayout.Button("+", GUILayout.Width(40))) Progress.D.wish[(int)k]++;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
