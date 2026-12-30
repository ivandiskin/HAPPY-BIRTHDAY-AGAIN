using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HBA
{
    /// <summary>Праздничная мебель и игрушки: от ударов дрожит, потом разлетается на детали и рассыпает конфеты.
    /// Утром всё снова целое: праздник повторяется.</summary>
    public class Breakable : MonoBehaviour, IHittable
    {
        [Tooltip("Сколько ударов кулаком выдерживает. Бита считается за два.")]
        public int hits = 3;
        public int candy = 4;
        public int maxPieces = 18;
        [Tooltip("Дерево и металл гремят, иначе звук мягкий.")]
        public bool hard = true;
        [Tooltip("Предмет, который стоит на этом и ломается вместе с ним.")]
        public Breakable[] carries;
        [Tooltip("Шарик: хлопает и качается сам.")]
        public bool pops;

        int _left;
        bool _broken;
        Vector3 _pos, _tilt, _tiltVel;
        Quaternion _rot;
        float _squash, _squashVel;
        Vector3 _scale;
        bool _init;
        Renderer[] _renderers;
        Collider[] _colliders;
        readonly List<GameObject> _pieces = new();

        void Init()
        {
            if (_init) return;
            _init = true;
            _pos = transform.localPosition;
            _rot = transform.localRotation;
            _scale = transform.localScale;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            _left = hits;
        }

        void Awake() => Init();

        public void Restore()
        {
            Init();
            StopAllCoroutines();
            foreach (var p in _pieces) if (p) Destroy(p);
            _pieces.Clear();
            _broken = false;
            _left = hits;
            _tilt = _tiltVel = Vector3.zero;
            _squash = _squashVel = 0f;
            transform.localPosition = _pos;
            transform.localRotation = _rot;
            transform.localScale = _scale;
            Show(true);
        }

        void Show(bool on)
        {
            foreach (var r in _renderers) if (r) r.enabled = on;
            foreach (var c in _colliders) if (c) c.enabled = on;
        }

        public void OnBatHit(BatHit hit)
        {
            var g = Game.I;
            if (!g || _broken) return;
            Init();
            g.OnSceneryHit();
            float power = hit.heavy || hit.bat ? 1f : 0.7f;
            _left -= hit.bat ? 2 : 1;
            Fx.Impact(hit.point, hit.direction, power, hit.bat);
            Sfx.Play(hit.bat ? g.sfx.hitBat : g.sfx.hit, hit.point, 0.6f, hard ? 1.1f : 1.25f);
            if (hard) Sfx.Play(g.sfx.rattle, hit.point, 0.35f, 1.1f);
            else Sfx.Play(g.sfx.squeak, hit.point, 0.35f, 1.1f);
            CameraShake.Add(0.14f * power);
            HitStop.Do(g.balance.hitStop * 0.7f * power);
            Vector3 axis = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(hit.direction, Vector3.up).normalized);
            _tiltVel += transform.parent ? transform.parent.InverseTransformDirection(axis) * 130f * power : axis * 130f * power;
            _squashVel -= 3.2f * power;
            if (_left <= 0) Shatter(g, hit.point, hit.direction, power);
        }

        void Shatter(Game g, Vector3 from, Vector3 dir, float power)
        {
            if (_broken) return;
            _broken = true;
            transform.localRotation = _rot;
            transform.localScale = _scale;
            Bounds all = new(transform.position, Vector3.zero);
            bool any = false;
            Vector3 push = Vector3.ProjectOnPlane(dir, Vector3.up).normalized;
            var cc = g.player ? g.player.GetComponent<CharacterController>() : null;
            foreach (var r in _renderers)
            {
                if (!(r is MeshRenderer) || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; }
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                // Лопнувшая оболочка не улетает целой: от шарика остаются клочья и верёвочка.
                if (pops && r.name.Contains("Body"))
                {
                    Fx.Scraps(r.bounds.center, Vector3.up, 9);
                    continue;
                }
                var mats = r.sharedMaterials;
                foreach (var p in MeshPieces.Split(mesh, maxPieces))
                {
                    var go = new GameObject("Piece") { layer = 2 };
                    var t = go.transform;
                    t.SetPositionAndRotation(r.transform.TransformPoint(p.center), r.transform.rotation);
                    t.localScale = r.transform.lossyScale;
                    go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                    var use = new Material[p.materials.Length];
                    for (int i = 0; i < use.Length; i++) use[i] = mats[Mathf.Min(p.materials[i], mats.Length - 1)];
                    go.AddComponent<MeshRenderer>().sharedMaterials = use;
                    var col = go.AddComponent<BoxCollider>();
                    col.center = p.mesh.bounds.center;
                    col.size = p.mesh.bounds.size * 0.85f;
                    if (cc) Physics.IgnoreCollision(cc, col);
                    var rb = go.AddComponent<Rigidbody>();
                    rb.mass = 0.5f;
                    rb.angularDamping = 0.4f;
                    Vector3 away = t.position - from;
                    float near = 1f / (1f + away.magnitude);
                    rb.linearVelocity = (push * 1.6f + away.normalized * 1.8f + Vector3.up * Random.Range(1.6f, 3.4f)) * (0.55f + near * power);
                    rb.angularVelocity = Random.insideUnitSphere * 9f;
                    rb.maxDepenetrationVelocity = 2f;
                    _pieces.Add(go);
                }
            }
            Show(false);
            Vector3 c = any ? all.center : transform.position;
            Fx.Burst(c, dir, pops ? 0.5f : 0.7f);
            Fx.Dust(c, 5, 0.9f);
            if (pops) Sfx.Play(g.sfx.pop, c, 0.8f, 1f);
            else Sfx.Play(g.sfx.breakBurst, c, 0.75f, 1.05f);
            if (hard) Sfx.Play(g.sfx.rattle, c, 0.7f, 0.85f);
            Sfx.PlayDelayed(g.sfx.candySpill, c, 0.06f, 0.6f);
            HitStop.Do(g.balance.hitStop * 1.4f, 0.6f, 0.25f);
            CameraShake.Add(0.35f);
            g.candy.Burst(c, g.ScaleCandy(candy), Mathf.Min(8, candy), 3.2f, -push * 0.4f);
            if (carries != null) foreach (var b in carries) if (b) b.Shatter(g, from, dir, power);
            StartCoroutine(Clean());
        }

        IEnumerator Clean()
        {
            yield return new WaitForSeconds(2.8f);
            var full = new Vector3[_pieces.Count];
            for (int i = 0; i < full.Length; i++) full[i] = _pieces[i] ? _pieces[i].transform.localScale : Vector3.one;
            for (float k = 0; k < 1f; k += Time.deltaTime / 0.45f)
            {
                float s = Mathf.Max(0.001f, 1f - Ease.InCubic(k));
                for (int i = 0; i < full.Length; i++) if (_pieces[i]) _pieces[i].transform.localScale = full[i] * s;
                yield return null;
            }
            foreach (var p in _pieces) if (p) Destroy(p);
            _pieces.Clear();
        }

        void Update()
        {
            if (pops && !_broken && _tilt == Vector3.zero)
            {
                float t = Time.time + _pos.x * 2.3f;
                transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 4f, 0, Mathf.Sin(t * 0.8f + 1f) * 4f) * _rot;
            }
            if (_broken || (_tilt == Vector3.zero && _tiltVel == Vector3.zero && _squash == 0f && _squashVel == 0f)) return;
            float dt = Mathf.Min(Time.deltaTime, 0.04f);
            if (dt <= 0f) return;
            _tiltVel += (-420f * _tilt - 13f * _tiltVel) * dt;
            _tilt += _tiltVel * dt;
            _squashVel += (-500f * _squash - 14f * _squashVel) * dt;
            _squash += _squashVel * dt;
            transform.localRotation = Quaternion.AngleAxis(Mathf.Min(12f, _tilt.magnitude), _tilt) * _rot;
            transform.localScale = Vector3.Scale(_scale, new Vector3(1f - _squash * 0.5f, 1f + _squash, 1f - _squash * 0.5f));
            if (_tilt.sqrMagnitude < 1e-3f && _tiltVel.sqrMagnitude < 1e-2f && Mathf.Abs(_squash) < 1e-3f && Mathf.Abs(_squashVel) < 1e-2f)
            {
                _tilt = _tiltVel = Vector3.zero;
                _squash = _squashVel = 0f;
                transform.localRotation = _rot;
                transform.localScale = _scale;
            }
        }
    }
}
