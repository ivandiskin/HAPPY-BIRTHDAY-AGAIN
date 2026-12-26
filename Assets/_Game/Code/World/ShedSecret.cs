using UnityEngine;

namespace HBA
{
    /// <summary>Locked shed; only a rare, localized knocking sound hints at its contents.</summary>
    public sealed class ShedSecret : Interactable
    {
        Game _game;
        float _knockIn;
        int _knocksLeft;
        bool _wasNight;

        public static void Create(Game g)
        {
            if (!g) return;
            var shed = GameObject.Find("GardenShed");
            if (!shed) return;
            foreach (var door in shed.GetComponentsInChildren<Transform>(true))
            {
                if (door.name != "Door") continue;
                if (!door.GetComponent<ShedSecret>())
                {
                    var secret = door.gameObject.AddComponent<ShedSecret>();
                    secret._game = g;
                    secret.ResetKnocks();
                }
                return;
            }
        }

        public override string Prompt => "Сарай закрыт";
        public override bool CanInteract => false;
        public override void Interact() { }

        void ResetKnocks()
        {
            _knocksLeft = 0;
            _knockIn = Random.Range(12f, 20f);
        }

        void Update()
        {
            // Do not reveal the shed through free loot or a door-opening interaction.
            // Existing scene geometry and colliders remain untouched.
            bool night = _game && _game.Phase == Phase.Night;
            if (!night)
            {
                if (_wasNight) ResetKnocks();
                _wasNight = false;
                return;
            }
            _wasNight = true;
            if (_game.Cinematic || !_game.sfx) return;
            _knockIn -= Time.deltaTime;
            if (_knockIn > 0f) return;

            if (_knocksLeft == 0) _knocksLeft = Random.Range(1, 4);
            Sfx.Play(_game.sfx.thud, transform.position + Vector3.up * 0.7f,
                Random.Range(0.27f, 0.36f), Random.Range(0.66f, 0.80f), 0.02f);
            _knocksLeft--;
            _knockIn = _knocksLeft > 0
                ? Random.Range(0.24f, 0.52f)
                : Random.Range(28f, 48f);
        }
    }
}
