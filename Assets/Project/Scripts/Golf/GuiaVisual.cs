using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Calcula y suaviza la ruta óptima desde la bola hasta el hoyo evitando muebles,
/// enviándola a PintorMeshMRUK para pintarla sobre el suelo junto con el haz vertical del hoyo.
/// </summary>
public class GuiaVisual : MonoBehaviour
{
    public PlaySpace espacio;
    public Partida partida;
    public PintorMeshMRUK pintorMesh;
    public Material materialHaz;

    [Header("Camino de flechas")]
    public float anchoCamino = 0.16f;
    public float margenDesdeBola = 0.14f;
    public float margenHastaHoyo = 0.16f;
    public float intervaloActualizacion = 0.15f;

    [Header("Haz de luz vertical del hoyo")]
    public float radioBaseHaz = 0.12f;
    public float radioSuperiorHaz = 0.17f;
    public float alturaHaz = 1.8f;

    GameObject _objHaz;
    MeshRenderer _rendererHaz;

    readonly List<Vector3> _rutaCruda = new();
    readonly List<Vector3> _rutaSuave = new();
    readonly List<Vector3> _rutaRecortada = new();
    readonly List<Vector3> _rutaFinal = new();

    Vector3 _ultimaBola = Vector3.positiveInfinity;
    Vector3 _ultimoHoyo = Vector3.positiveInfinity;
    float _siguienteActualizacion;
    bool _caminoVisible;

    void Start()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;
        ResolverPintor();

        CrearObjetoHaz();
    }

    void OnEnable()
    {
        _ultimaBola = Vector3.positiveInfinity;
        _ultimoHoyo = Vector3.positiveInfinity;
        _siguienteActualizacion = 0f;
        _caminoVisible = false;
    }

    void OnDisable()
    {
        OcultarCaminoEnMesh();
        if (_rendererHaz) _rendererHaz.enabled = false;
    }

    public void Alternar()
    {
        enabled = !enabled;
    }

    void OnDestroy()
    {
        OcultarCaminoEnMesh();
        if (_objHaz) Destroy(_objHaz);
    }

    PintorMeshMRUK ResolverPintor()
    {
        if (!pintorMesh) pintorMesh = GetComponent<PintorMeshMRUK>();
        if (!pintorMesh) pintorMesh = FindFirstObjectByType<PintorMeshMRUK>();
        return pintorMesh;
    }

    void OcultarCaminoEnMesh()
    {
        _caminoVisible = false;
        var pintor = ResolverPintor();
        if (pintor) pintor.ActualizarCaminoGolf(null, 0f, false);
    }

    void CrearObjetoHaz()
    {
        _objHaz = new GameObject("HazLuzHoyo");
        _objHaz.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        var mf = _objHaz.AddComponent<MeshFilter>();
        mf.sharedMesh = CrearMallaCilindroAbierto(radioBaseHaz, radioSuperiorHaz, 28);

        _rendererHaz = _objHaz.AddComponent<MeshRenderer>();
        _rendererHaz.shadowCastingMode = ShadowCastingMode.Off;
        _rendererHaz.receiveShadows = false;
        _rendererHaz.sharedMaterial = materialHaz
            ? materialHaz
            : CrearMaterialFallback("Project/HazHoyo");
        _rendererHaz.enabled = false;
    }

    static Material CrearMaterialFallback(string nombreShader)
    {
        var shader = Shader.Find(nombreShader);
        return shader ? new Material(shader) : null;
    }

    static Mesh CrearMallaCilindroAbierto(float radioBase, float radioArriba, int segmentos)
    {
        var malla = new Mesh { name = "MallaHazHoyo" };
        int cols = segmentos + 1;
        var verts = new Vector3[cols * 2];
        var normals = new Vector3[cols * 2];
        var uvs = new Vector2[cols * 2];
        var tris = new int[segmentos * 6];

        for (int i = 0; i <= segmentos; i++)
        {
            float u = (float)i / segmentos;
            float ang = u * Mathf.PI * 2f;
            float cos = Mathf.Cos(ang);
            float sin = Mathf.Sin(ang);
            Vector3 normal = new Vector3(cos, 0f, sin);

            int abajo = i * 2;
            int arriba = abajo + 1;

            verts[abajo] = new Vector3(cos * radioBase, 0f, sin * radioBase);
            verts[arriba] = new Vector3(cos * radioArriba, 1f, sin * radioArriba);

            normals[abajo] = normal;
            normals[arriba] = normal;

            uvs[abajo] = new Vector2(u, 0f);
            uvs[arriba] = new Vector2(u, 1f);

            if (i < segmentos)
            {
                int t = i * 6;
                tris[t] = abajo;
                tris[t + 1] = arriba;
                tris[t + 2] = abajo + 2;

                tris[t + 3] = arriba;
                tris[t + 4] = arriba + 2;
                tris[t + 5] = abajo + 2;
            }
        }

        malla.vertices = verts;
        malla.normals = normals;
        malla.uv = uvs;
        malla.triangles = tris;
        malla.RecalculateBounds();
        return malla;
    }

    void Update()
    {
        if (!espacio || !espacio.TieneHoyo || !partida || !partida.bola)
        {
            OcultarCaminoEnMesh();
            if (_rendererHaz) _rendererHaz.enabled = false;
            return;
        }

        Vector3 hoyoPos = espacio.PoseHoyo.position;
        ActualizarHaz(hoyoPos);

        if (partida.EnTransicion)
        {
            OcultarCaminoEnMesh();
            return;
        }

        Vector3 bolaPos = partida.bola.position;
        bool cambioHoyo = (hoyoPos - _ultimoHoyo).sqrMagnitude > 0.0025f;
        bool cambioBola = (bolaPos - _ultimaBola).sqrMagnitude > 0.0036f;

        if (_caminoVisible && !cambioHoyo && (!cambioBola || Time.time < _siguienteActualizacion))
            return;

        _siguienteActualizacion = Time.time + intervaloActualizacion;
        _ultimaBola = bolaPos;
        _ultimoHoyo = hoyoPos;

        ActualizarCamino(bolaPos, hoyoPos);
    }

    void ActualizarHaz(Vector3 hoyoPos)
    {
        if (!_objHaz || !_rendererHaz) return;

        float techoY = espacio.AlturaTechoPublica();
        float alto = Mathf.Clamp(techoY - hoyoPos.y - 0.1f, 0.8f, alturaHaz);
        _objHaz.transform.SetPositionAndRotation(
            hoyoPos + Vector3.up * 0.005f,
            Quaternion.identity);
        _objHaz.transform.localScale = new Vector3(1f, alto, 1f);
        _rendererHaz.enabled = true;
    }

    void ActualizarCamino(Vector3 bolaPos, Vector3 hoyoPos)
    {
        espacio.CalcularCamino(bolaPos, hoyoPos, _rutaCruda);
        if (_rutaCruda.Count < 2)
        {
            OcultarCaminoEnMesh();
            return;
        }

        SuavizarChaikin(_rutaCruda, _rutaSuave, 2);
        if (!RecortarExtremos(_rutaSuave, margenDesdeBola, margenHastaHoyo, _rutaRecortada))
        {
            OcultarCaminoEnMesh();
            return;
        }

        Subdividir(_rutaRecortada, 0.15f, _rutaFinal);
        if (_rutaFinal.Count < 2)
        {
            OcultarCaminoEnMesh();
            return;
        }

        var pintor = ResolverPintor();
        if (pintor)
        {
            pintor.ActualizarCaminoGolf(_rutaFinal, hoyoPos.y, true, anchoCamino);
            _caminoVisible = true;
        }
    }

    static void SuavizarChaikin(List<Vector3> entrada, List<Vector3> salida, int iteraciones)
    {
        salida.Clear();
        salida.AddRange(entrada);
        if (entrada.Count <= 2) return;

        var temp = new List<Vector3>(entrada.Count * 2);
        for (int it = 0; it < iteraciones; it++)
        {
            temp.Clear();
            temp.Add(salida[0]);
            for (int i = 0; i < salida.Count - 1; i++)
            {
                Vector3 a = salida[i];
                Vector3 b = salida[i + 1];
                temp.Add(Vector3.Lerp(a, b, 0.25f));
                temp.Add(Vector3.Lerp(a, b, 0.75f));
            }
            temp.Add(salida[salida.Count - 1]);

            salida.Clear();
            salida.AddRange(temp);
        }
    }

    static bool RecortarExtremos(List<Vector3> entrada, float recorteInicio, float recorteFin, List<Vector3> salida)
    {
        salida.Clear();
        float total = 0f;
        for (int i = 1; i < entrada.Count; i++)
            total += UtilidadesMR.DistanciaXZ(entrada[i - 1], entrada[i]);

        if (total <= recorteInicio + recorteFin + 0.08f)
            return false;

        float desde = recorteInicio;
        float hasta = total - recorteFin;
        float acum = 0f;

        for (int i = 0; i < entrada.Count - 1; i++)
        {
            Vector3 a = entrada[i];
            Vector3 b = entrada[i + 1];
            float seg = UtilidadesMR.DistanciaXZ(a, b);
            if (seg < 1e-4f) continue;

            float segInicio = acum;
            float segFin = acum + seg;
            acum = segFin;

            if (segFin < desde) continue;
            if (segInicio > hasta) break;

            if (salida.Count == 0)
            {
                float t0 = Mathf.Clamp01((desde - segInicio) / seg);
                salida.Add(Vector3.Lerp(a, b, t0));
            }

            if (segFin >= hasta)
            {
                float t1 = Mathf.Clamp01((hasta - segInicio) / seg);
                salida.Add(Vector3.Lerp(a, b, t1));
                break;
            }

            salida.Add(b);
        }

        return salida.Count >= 2;
    }

    static void Subdividir(List<Vector3> entrada, float pasoMaximo, List<Vector3> salida)
    {
        salida.Clear();
        if (entrada.Count == 0) return;
        salida.Add(entrada[0]);

        for (int i = 0; i < entrada.Count - 1; i++)
        {
            Vector3 a = entrada[i];
            Vector3 b = entrada[i + 1];
            float dist = UtilidadesMR.DistanciaXZ(a, b);
            int pasos = Mathf.Max(1, Mathf.CeilToInt(dist / pasoMaximo));
            for (int k = 1; k <= pasos; k++)
                salida.Add(Vector3.Lerp(a, b, (float)k / pasos));
        }
    }
}
