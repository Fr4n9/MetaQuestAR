using System;
using System.Collections.Generic;
using UnityEngine;

public class BoloBolera : MonoBehaviour
{
    public enum TipoBolo
    {
        Normal,
        Magnetico,
        Bonus
    }

    public const float AlturaBolo = 0.28f;

    public float anguloCaida = 38f;
    public float alturaMinimaRelativa = -0.14f;
    public float graciaInicial = 0.35f;

    Rigidbody _rb;
    MeshCollider _col;
    MeshRenderer _mr;
    MeshRenderer _mrFranja1;
    MeshRenderer _mrFranja2;
    float _alturaSuelo;
    float _ignorarHasta;
    float _proximoSonido;
    bool _derribado;
    bool _adherido;
    TipoBolo _tipo = TipoBolo.Normal;
    SuperficieEscaneadaMR _superficieAsociada;

    static Mesh _mallaBolo;
    static Mesh _mallaCilindro;
    static Material _matBlanco;
    static Material _matRojo;
    static Material _matMagnetico;
    static Material _matCian;
    static Material _matBonus;
    static Material _matOscuro;
    static PhysicsMaterial _matFisico;

    public bool Derribado => _derribado;
    public bool Adherido => _adherido;
    public TipoBolo Tipo => _tipo;
    public SuperficieEscaneadaMR SuperficieAsociada => _superficieAsociada;
    public Rigidbody Cuerpo => _rb;

    public event Action<BoloBolera> OnDerribado;

    void Awake()
    {
        AsegurarRecursos();
        Construir();
    }

    void Construir()
    {
        if (!GetComponent<MeshFilter>())
        {
            var mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = _mallaBolo;
        }
        _mr = GetComponent<MeshRenderer>();
        if (!_mr)
        {
            _mr = gameObject.AddComponent<MeshRenderer>();
            _mr.sharedMaterial = _matBlanco;
        }

        _col = GetComponent<MeshCollider>();
        if (!_col)
            _col = gameObject.AddComponent<MeshCollider>();
        _col.sharedMesh = _mallaBolo;
        _col.convex = true;
        _col.sharedMaterial = _matFisico;

        _rb = GetComponent<Rigidbody>();
        if (!_rb)
            _rb = gameObject.AddComponent<Rigidbody>();
        _rb.mass = 0.34f;
        _rb.linearDamping = 0.10f;
        _rb.angularDamping = 0.15f;
        _rb.centerOfMass = new Vector3(0f, 0.075f, 0f);
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        // Dos franjas en el cuello (solo visuales, sin collider)
        if (!transform.Find("Franja1"))
        {
            _mrFranja1 = CrearFranja("Franja1", 0.194f, 0.0055f, 0.0225f);
            _mrFranja2 = CrearFranja("Franja2", 0.209f, 0.0055f, 0.0235f);
        }
    }

    MeshRenderer CrearFranja(string nombre, float y, float semiAlto, float radio)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, y, 0f);
        go.transform.localScale = new Vector3(radio * 2f, semiAlto, radio * 2f);
        go.AddComponent<MeshFilter>().sharedMesh = _mallaCilindro;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = _matRojo;
        return mr;
    }

    public void ColocarEnPie(Vector3 posicionSuelo, Quaternion rotacion, float alturaSuelo)
    {
        _derribado = false;
        _adherido = false;
        _tipo = TipoBolo.Normal;
        _superficieAsociada = null;
        _alturaSuelo = alturaSuelo;
        _ignorarHasta = Time.time + graciaInicial;

        AplicarVisualTipo(_tipo);
        gameObject.SetActive(true);
        transform.SetPositionAndRotation(posicionSuelo, rotacion);

        if (_rb)
        {
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.Sleep();
        }
    }

    public void ColocarEnSuperficie(
        Vector3 posicionSuperficie,
        Vector3 normalSuperficie,
        TipoBolo tipo,
        SuperficieEscaneadaMR superficie = null)
    {
        _derribado = false;
        _tipo = tipo;
        _superficieAsociada = superficie;
        _ignorarHasta = Time.time + graciaInicial;

        Vector3 normal = normalSuperficie.sqrMagnitude > 0.001f ? normalSuperficie.normalized : Vector3.up;
        _adherido = Vector3.Dot(normal, Vector3.up) < 0.70f;
        _alturaSuelo = posicionSuperficie.y;

        AplicarVisualTipo(_tipo);
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, normal);
        gameObject.SetActive(true);
        transform.SetPositionAndRotation(posicionSuperficie, rot);

        if (_rb)
        {
            if (_adherido)
            {
                _rb.isKinematic = true;
                _rb.useGravity = false;
            }
            else
            {
                _rb.isKinematic = false;
                _rb.useGravity = true;
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                _rb.Sleep();
            }
        }
    }

    void AplicarVisualTipo(TipoBolo tipo)
    {
        Material cuerpo = tipo switch
        {
            TipoBolo.Magnetico => _matMagnetico,
            TipoBolo.Bonus => _matBonus,
            _ => _matBlanco
        };
        Material franja = tipo switch
        {
            TipoBolo.Magnetico => _matCian,
            TipoBolo.Bonus => _matOscuro,
            _ => _matRojo
        };

        if (_mr && cuerpo) _mr.sharedMaterial = cuerpo;
        if (_mrFranja1 && franja) _mrFranja1.sharedMaterial = franja;
        if (_mrFranja2 && franja) _mrFranja2.sharedMaterial = franja;
    }

    public void OcultarSiDerribado()
    {
        if (_derribado)
            gameObject.SetActive(false);
    }

    void Update()
    {
        if (_derribado || _adherido || Time.time < _ignorarHasta) return;

        float inclinacion = Vector3.Angle(transform.up, Vector3.up);
        bool fuera = transform.position.y < _alturaSuelo + alturaMinimaRelativa;
        if (inclinacion >= anguloCaida || fuera)
        {
            _derribado = true;
            if (_superficieAsociada)
                _superficieAsociada.LanzarPulso(ColorPulsoTipo(), 0.85f);
            OnDerribado?.Invoke(this);
        }
    }

    void OnCollisionEnter(Collision colision)
    {
        if (Time.time < _ignorarHasta) return;

        bool esBola = colision.gameObject.GetComponent<BolaBolera>() != null;
        float impacto = colision.relativeVelocity.magnitude;

        if (_adherido && esBola && !_derribado)
        {
            _adherido = false;
            _derribado = true;

            if (_rb)
            {
                _rb.isKinematic = false;
                _rb.useGravity = true;
                Vector3 impulso = colision.relativeVelocity * 0.45f + transform.up * 1.4f;
                _rb.linearVelocity = Vector3.ClampMagnitude(impulso, 5.5f);
                _rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 8f;
            }

            if (_superficieAsociada)
                _superficieAsociada.LanzarPulso(ColorPulsoTipo(), 1.0f);

            if (AudioJuego.Instancia)
                AudioJuego.Instancia.ReproducirDespegueBolo(transform.position);

            OnDerribado?.Invoke(this);
            return;
        }

        if (Time.time < _proximoSonido || impacto < 0.75f) return;

        // Solo sonar ante bola o choques fuertes entre bolos (no el reposo inicial sobre el pasillo)
        bool esBolaOBolo = esBola || colision.gameObject.GetComponent<BoloBolera>() != null;
        if (!esBolaOBolo && impacto < 1.8f) return;

        _proximoSonido = Time.time + 0.08f;
        if (AudioJuego.Instancia)
        {
            float intensidad = Mathf.InverseLerp(0.75f, 6.0f, impacto);
            AudioJuego.Instancia.ReproducirImpactoBolos(transform.position, intensidad);
        }
    }

    Color ColorPulsoTipo()
    {
        return _tipo switch
        {
            TipoBolo.Magnetico => new Color(0.15f, 0.88f, 1.0f, 1f),
            TipoBolo.Bonus => new Color(1.0f, 0.80f, 0.15f, 1f),
            _ => new Color(1.0f, 0.45f, 0.16f, 1f)
        };
    }

    static void AsegurarRecursos()
    {
        if (!_mallaBolo)
            _mallaBolo = ConstruirMallaBolo();

        if (!_mallaCilindro)
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _mallaCilindro = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp);
        }

        if (!_matBlanco)
            _matBlanco = CrearMaterial(new Color(0.96f, 0.95f, 0.92f, 1f), 0.65f);

        if (!_matRojo)
            _matRojo = CrearMaterial(new Color(0.84f, 0.14f, 0.14f, 1f), 0.55f);

        if (!_matMagnetico)
            _matMagnetico = CrearMaterial(new Color(0.14f, 0.48f, 0.96f, 1f), 0.72f);

        if (!_matCian)
            _matCian = CrearMaterial(new Color(0.32f, 0.96f, 1.00f, 1f), 0.75f);

        if (!_matBonus)
            _matBonus = CrearMaterial(new Color(0.98f, 0.76f, 0.14f, 1f), 0.78f);

        if (!_matOscuro)
            _matOscuro = CrearMaterial(new Color(0.15f, 0.16f, 0.20f, 1f), 0.40f);

        if (!_matFisico)
        {
            _matFisico = new PhysicsMaterial("FisicaBoloBolera")
            {
                bounciness = 0.42f,
                dynamicFriction = 0.25f,
                staticFriction = 0.30f,
                bounceCombine = PhysicsMaterialCombine.Average
            };
        }
    }

    static Material CrearMaterial(Color color, float smoothness)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        return mat;
    }

    static Mesh ConstruirMallaBolo()
    {
        // Perfil (radio, altura) para construir un bolo clásico de base plana
        Vector2[] perfil =
        {
            new Vector2(0.028f, 0.000f),
            new Vector2(0.032f, 0.018f),
            new Vector2(0.044f, 0.075f),
            new Vector2(0.042f, 0.115f),
            new Vector2(0.031f, 0.155f),
            new Vector2(0.020f, 0.192f),
            new Vector2(0.022f, 0.218f),
            new Vector2(0.026f, 0.244f),
            new Vector2(0.024f, 0.265f),
            new Vector2(0.014f, 0.277f)
        };

        const int segs = 16;
        var verts = new List<Vector3>();
        var tris = new List<int>();

        // Centro inferior (0) y centro superior (1)
        verts.Add(new Vector3(0f, 0f, 0f));
        verts.Add(new Vector3(0f, AlturaBolo, 0f));

        int inicioAnillos = verts.Count;
        for (int r = 0; r < perfil.Length; r++)
        {
            float rad = perfil[r].x;
            float y = perfil[r].y;
            for (int s = 0; s < segs; s++)
            {
                float ang = (s / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad));
            }
        }

        // Tapa inferior (normal hacia -Y)
        for (int s = 0; s < segs; s++)
        {
            int sig = (s + 1) % segs;
            tris.Add(0);
            tris.Add(inicioAnillos + s);
            tris.Add(inicioAnillos + sig);
        }

        // Bandas laterales
        for (int r = 0; r < perfil.Length - 1; r++)
        {
            int filaA = inicioAnillos + r * segs;
            int filaB = inicioAnillos + (r + 1) * segs;
            for (int s = 0; s < segs; s++)
            {
                int sig = (s + 1) % segs;
                tris.Add(filaA + s);
                tris.Add(filaB + s);
                tris.Add(filaB + sig);

                tris.Add(filaA + s);
                tris.Add(filaB + sig);
                tris.Add(filaA + sig);
            }
        }

        // Tapa superior (normal hacia +Y)
        int ultimoAnillo = inicioAnillos + (perfil.Length - 1) * segs;
        for (int s = 0; s < segs; s++)
        {
            int sig = (s + 1) % segs;
            tris.Add(1);
            tris.Add(ultimoAnillo + sig);
            tris.Add(ultimoAnillo + s);
        }

        var mesh = new Mesh { name = "MallaBoloBolera" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
