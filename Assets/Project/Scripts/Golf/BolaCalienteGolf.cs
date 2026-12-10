using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gestiona el modo "Bola Caliente / Bola Fuerte" de Golf:
/// - Cambia la bola a naranja incandescente + TrailRenderer sutil.
/// - Ignora colisiones con muebles (TABLE/COUCH/BED/STORAGE/OTHER) sin ignorar nunca FLOOR ni el hoyo.
/// - Deja cráteres quemados 3D + chispas naranjas y sonido tanto al rebotar en paredes
///   (WALL_FACE / INNER_WALL_FACE, sin salirse de la sala) como al atravesar muebles (entrada y salida).
/// </summary>
public class BolaCalienteGolf : MonoBehaviour
{
    public RoomColliders roomColliders;
    public float velocidadMinimaCrater = 0.40f;
    public float enfriamientoCrater = 0.16f;

    const int MaxCrateres = 16;

    MeshRenderer _rendererBola;
    Collider _colliderBola;
    Material _materialOriginal;
    Material _materialCaliente;
    Material _materialTrail;
    Material _materialCraterCentro;
    Material _materialCraterBrasa;
    Material _materialParticulas;

    TrailRenderer _trail;
    GameObject _contenedorCrateres;
    GameObject[] _poolCrateres;
    int _indiceCrater;
    ParticleSystem _particulasImpacto;

    readonly HashSet<Collider> _mueblesDentro = new();
    Vector3 _posAnterior;
    bool _tienePosAnterior;
    bool _activa;
    float _proximoCraterPared;

    public bool Activa => _activa;

    public event Action<bool> OnEstadoCambiado;

    void Awake()
    {
        _rendererBola = GetComponent<MeshRenderer>();
        _colliderBola = GetComponent<Collider>();
        if (_rendererBola) _materialOriginal = _rendererBola.sharedMaterial;
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();

        AsegurarRecursos();
    }

    void OnDestroy()
    {
        EstablecerActiva(false, notificar: false);

        if (_contenedorCrateres) Destroy(_contenedorCrateres);
        if (_particulasImpacto) Destroy(_particulasImpacto.gameObject);
        if (_materialCaliente) Destroy(_materialCaliente);
        if (_materialTrail) Destroy(_materialTrail);
        if (_materialCraterCentro) Destroy(_materialCraterCentro);
        if (_materialCraterBrasa) Destroy(_materialCraterBrasa);
        if (_materialParticulas) Destroy(_materialParticulas);
    }

    public bool Alternar()
    {
        EstablecerActiva(!_activa);
        return _activa;
    }

    public void EstablecerActiva(bool activa, bool notificar = true)
    {
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        AsegurarRecursos();

        bool cambio = _activa != activa;
        _activa = activa;

        if (_rendererBola)
            _rendererBola.sharedMaterial = _activa ? _materialCaliente : _materialOriginal;

        if (_trail)
        {
            _trail.emitting = _activa;
            if (!_activa) _trail.Clear();
        }

        if (roomColliders && _colliderBola)
            roomColliders.IgnorarMueblesParaCollider(_colliderBola, _activa);

        _mueblesDentro.Clear();
        _posAnterior = transform.position;
        _tienePosAnterior = _activa;

        if (cambio && notificar)
            OnEstadoCambiado?.Invoke(_activa);
    }

    public void LimpiarTrail()
    {
        if (_trail) _trail.Clear();
        _mueblesDentro.Clear();
        _posAnterior = transform.position;
        _tienePosAnterior = false;
    }

    public void LimpiarMarcasPared()
    {
        _mueblesDentro.Clear();
        if (_poolCrateres == null) return;
        for (int i = 0; i < _poolCrateres.Length; i++)
        {
            if (_poolCrateres[i])
                _poolCrateres[i].SetActive(false);
        }
    }

    void FixedUpdate()
    {
        if (!_activa)
        {
            _tienePosAnterior = false;
            return;
        }

        Vector3 posActual = transform.position;
        if (!_tienePosAnterior)
        {
            _posAnterior = posActual;
            _tienePosAnterior = true;
            return;
        }

        Vector3 delta = posActual - _posAnterior;
        float dist = delta.magnitude;
        if (dist > 0.002f && dist < 2.0f)
        {
            DetectarPasoPorMuebles(_posAnterior, posActual, delta / dist, dist);
        }

        _posAnterior = posActual;
    }

    void DetectarPasoPorMuebles(Vector3 desde, Vector3 hasta, Vector3 dir, float dist)
    {
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        if (!roomColliders) return;

        var muebles = roomColliders.CollidersMuebles;
        if (muebles == null || muebles.Count == 0) return;

        const float radioBola = 0.05f;
        float velocidadAprox = dist / Mathf.Max(0.0001f, Time.fixedDeltaTime);
        if (velocidadAprox < velocidadMinimaCrater * 0.5f) return;

        for (int i = 0; i < muebles.Count; i++)
        {
            var mc = muebles[i];
            if (!mc || !mc.enabled || !mc.gameObject.activeInHierarchy) continue;

            bool estabaDentro = _mueblesDentro.Contains(mc);
            Vector3 masCercanoHasta = mc.ClosestPoint(hasta);
            bool ahoraDentro = (masCercanoHasta - hasta).sqrMagnitude <= 0.0004f; // centro dentro del volumen del mueble

            if (!estabaDentro)
            {
                // Detectar entrada en la cara del mueble
                Ray rayoEntrada = new Ray(desde - dir * radioBola, dir);
                if (mc.Raycast(rayoEntrada, out RaycastHit hitEntrada, dist + radioBola * 2f))
                {
                    RegistrarImpactoSuperficie(hitEntrada.point, hitEntrada.normal);
                    if (ahoraDentro)
                        _mueblesDentro.Add(mc);
                    else
                    {
                        // Si el mueble era muy fino y lo atravesó en un solo paso, marcar también la salida
                        Ray rayoSalidaFino = new Ray(hasta + dir * radioBola, -dir);
                        if (mc.Raycast(rayoSalidaFino, out RaycastHit hitSalidaFino, dist + radioBola * 2f) &&
                            (hitSalidaFino.point - hitEntrada.point).sqrMagnitude > 0.01f)
                        {
                            RegistrarImpactoSuperficie(hitSalidaFino.point, hitSalidaFino.normal);
                        }
                    }
                }
                else if (ahoraDentro)
                {
                    _mueblesDentro.Add(mc);
                }
            }
            else if (!ahoraDentro)
            {
                // Salió por la cara opuesta del mueble: marcar orificio de salida
                _mueblesDentro.Remove(mc);
                Ray rayoSalida = new Ray(hasta + dir * radioBola, -dir);
                if (mc.Raycast(rayoSalida, out RaycastHit hitSalida, dist + radioBola * 2.5f))
                {
                    RegistrarImpactoSuperficie(hitSalida.point, hitSalida.normal);
                }
            }
        }
    }

    void OnCollisionEnter(Collision colision)
    {
        if (!_activa || Time.time < _proximoCraterPared) return;
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        if (!roomColliders || !roomColliders.EsColliderPared(colision.collider)) return;
        if (colision.relativeVelocity.magnitude < velocidadMinimaCrater) return;

        _proximoCraterPared = Time.time + enfriamientoCrater;

        Vector3 punto = transform.position;
        Vector3 normal = -colision.relativeVelocity.normalized;
        if (colision.contactCount > 0)
        {
            var contacto = colision.GetContact(0);
            punto = contacto.point;
            if (contacto.normal.sqrMagnitude > 0.001f)
                normal = contacto.normal.normalized;
        }

        RegistrarImpactoSuperficie(punto, normal);
    }

    void RegistrarImpactoSuperficie(Vector3 punto, Vector3 normal)
    {
        if (normal.sqrMagnitude < 0.001f) normal = Vector3.up;
        normal.Normalize();

        ColocarCraterEnSuperficie(punto, normal);
        EmitirChispas(punto + normal * 0.02f);

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirRoturaPieza(punto);
    }

    void ColocarCraterEnSuperficie(Vector3 punto, Vector3 normal)
    {
        AsegurarPoolCrateres();
        if (_poolCrateres == null || _poolCrateres.Length == 0) return;

        var crater = _poolCrateres[_indiceCrater];
        _indiceCrater = (_indiceCrater + 1) % _poolCrateres.Length;
        if (!crater) return;

        Vector3 upRef = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
        Quaternion rot = Quaternion.LookRotation(normal, upRef) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));

        crater.transform.SetPositionAndRotation(punto + normal * 0.006f, rot);
        crater.SetActive(true);
    }

    void EmitirChispas(Vector3 pos)
    {
        AsegurarParticulas();
        if (!_particulasImpacto) return;
        _particulasImpacto.transform.position = pos;
        _particulasImpacto.Emit(18);
    }

    void AsegurarRecursos()
    {
        if (!_materialCaliente)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
            _materialCaliente = new Material(sh);
            Color naranja = new Color(1.0f, 0.36f, 0.02f, 1f);
            _materialCaliente.color = naranja;
            if (_materialCaliente.HasProperty("_BaseColor")) _materialCaliente.SetColor("_BaseColor", naranja);
            if (_materialCaliente.HasProperty("_Smoothness")) _materialCaliente.SetFloat("_Smoothness", 0.65f);
            _materialCaliente.EnableKeyword("_EMISSION");
            if (_materialCaliente.HasProperty("_EmissionColor"))
                _materialCaliente.SetColor("_EmissionColor", new Color(2.1f, 0.62f, 0.04f, 1f));
        }

        if (!_materialTrail)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!sh) sh = Shader.Find("Sprites/Default");
            _materialTrail = new Material(sh);
            if (_materialTrail.HasProperty("_BaseColor")) _materialTrail.SetColor("_BaseColor", Color.white);
            if (_materialTrail.HasProperty("_Color")) _materialTrail.SetColor("_Color", Color.white);
        }

        if (!_trail)
        {
            _trail = GetComponent<TrailRenderer>();
            if (!_trail) _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.36f;
            _trail.minVertexDistance = 0.02f;
            _trail.startWidth = 0.072f;
            _trail.endWidth = 0.006f;
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.sharedMaterial = _materialTrail;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.65f, 0.10f), 0f),
                    new GradientColorKey(new Color(1.0f, 0.28f, 0.02f), 0.55f),
                    new GradientColorKey(new Color(0.55f, 0.08f, 0.01f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(0.45f, 0.6f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            _trail.colorGradient = grad;
            _trail.emitting = false;
        }

        if (!_materialCraterCentro)
            _materialCraterCentro = CrearMaterialURP(new Color(0.07f, 0.05f, 0.05f, 1f), 0.15f, new Color(0.18f, 0.03f, 0.0f, 1f));
        if (!_materialCraterBrasa)
            _materialCraterBrasa = CrearMaterialURP(new Color(0.95f, 0.35f, 0.03f, 1f), 0.35f, new Color(1.4f, 0.38f, 0.02f, 1f));
        if (!_materialParticulas)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (!sh) sh = Shader.Find("Sprites/Default");
            _materialParticulas = new Material(sh);
            if (_materialParticulas.HasProperty("_BaseColor")) _materialParticulas.SetColor("_BaseColor", Color.white);
        }
    }

    void AsegurarPoolCrateres()
    {
        if (_poolCrateres != null) return;

        _contenedorCrateres = new GameObject("CrateresBolaCaliente");
        _poolCrateres = new GameObject[MaxCrateres];

        for (int i = 0; i < MaxCrateres; i++)
        {
            var raiz = new GameObject($"CraterPared_{i}");
            raiz.transform.SetParent(_contenedorCrateres.transform, false);

            // Anillo exterior quemado/incandescente
            CrearParteCrater(PrimitiveType.Cylinder, "BordeBrasa", new Vector3(0f, 0f, 0.002f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.28f, 0.005f, 0.28f), _materialCraterBrasa, raiz.transform);

            // Centro oscuro del impacto
            CrearParteCrater(PrimitiveType.Cylinder, "NucleoQuemado", new Vector3(0f, 0f, 0.006f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.20f, 0.006f, 0.20f), _materialCraterCentro, raiz.transform);

            // 5 grietas/escombros radiales para efecto 3D de muro destrozado
            for (int k = 0; k < 5; k++)
            {
                float ang = (k / 5f) * 360f + (k % 2) * 14f;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(rad) * 0.135f, Mathf.Sin(rad) * 0.135f, 0.006f);
                Quaternion r = Quaternion.Euler(0f, 0f, ang) * Quaternion.Euler(0f, 12f, 0f);
                CrearParteCrater(PrimitiveType.Cube, $"Grieta_{k}", p, r,
                    new Vector3(0.085f, 0.022f, 0.012f), k % 2 == 0 ? _materialCraterCentro : _materialCraterBrasa, raiz.transform);
            }

            raiz.SetActive(false);
            _poolCrateres[i] = raiz;
        }
    }

    static void CrearParteCrater(
        PrimitiveType tipo,
        string nombre,
        Vector3 pos,
        Quaternion rot,
        Vector3 escala,
        Material mat,
        Transform padre)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        var col = go.GetComponent<Collider>();
        if (col) Destroy(col);

        var mr = go.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sharedMaterial = mat;
    }

    void AsegurarParticulas()
    {
        if (_particulasImpacto) return;

        var go = new GameObject("ChispasBolaCaliente");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.45f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.50f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.042f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.12f, 1f), new Color(1f, 0.25f, 0.02f, 1f));
        main.gravityModifier = 0.65f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 48;

        var emission = ps.emission;
        emission.enabled = false;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.06f;

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
        psr.sharedMaterial = _materialParticulas;

        _particulasImpacto = ps;
    }

    static Material CrearMaterialURP(Color color, float smoothness, Color emision)
    {
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        if (!sh) sh = Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(sh);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emision.maxColorComponent > 0.005f)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emision);
        }
        mat.renderQueue = 2000;
        return mat;
    }
}
