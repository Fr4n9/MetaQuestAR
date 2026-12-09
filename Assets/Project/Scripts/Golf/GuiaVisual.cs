using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class GuiaVisual : MonoBehaviour
{
    public PlaySpace espacio;
    public Partida partida;
    public Material materialCamino;
    public Material materialHaz;

    [Header("Camino de flechas")]
    public float anchoCamino = 0.16f;
    public float alturaSobreSuelo = 0.016f;
    public float margenDesdeBola = 0.14f;
    public float margenHastaHoyo = 0.16f;
    public float intervaloActualizacion = 0.15f;

    [Header("Haz de luz vertical del hoyo")]
    public float radioBaseHaz = 0.12f;
    public float radioSuperiorHaz = 0.17f;
    public float alturaHaz = 1.8f;

    GameObject _objCamino;
    Mesh _mallaCamino;
    MeshRenderer _rendererCamino;

    GameObject _objHaz;
    MeshRenderer _rendererHaz;

    readonly List<Vector3> _rutaCruda = new();
    readonly List<Vector3> _rutaSuave = new();
    readonly List<Vector3> _rutaRecortada = new();
    readonly List<Vector3> _rutaFinal = new();

    readonly List<Vector3> _verts = new();
    readonly List<Vector2> _uvs = new();
    readonly List<Vector2> _uvs2 = new();
    readonly List<int> _tris = new();

    Vector3 _ultimaBola = Vector3.positiveInfinity;
    Vector3 _ultimoHoyo = Vector3.positiveInfinity;
    float _siguienteActualizacion;

    void Start()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!partida && espacio) partida = espacio.partida;

        CrearObjetoCamino();
        CrearObjetoHaz();
    }

    void OnEnable()
    {
        _ultimaBola = Vector3.positiveInfinity;
        _ultimoHoyo = Vector3.positiveInfinity;
        _siguienteActualizacion = 0f;
    }

    void OnDisable()
    {
        if (_rendererCamino) _rendererCamino.enabled = false;
        if (_rendererHaz) _rendererHaz.enabled = false;
    }

    public void Alternar()
    {
        enabled = !enabled;
    }

    void OnDestroy()
    {
        if (_mallaCamino) Destroy(_mallaCamino);
        if (_objCamino) Destroy(_objCamino);
        if (_objHaz) Destroy(_objHaz);
    }

    void CrearObjetoCamino()
    {
        _objCamino = new GameObject("GuiaCaminoFlechas");
        _objCamino.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        var mf = _objCamino.AddComponent<MeshFilter>();
        _mallaCamino = new Mesh { name = "MallaGuiaCamino" };
        _mallaCamino.MarkDynamic();
        mf.sharedMesh = _mallaCamino;

        _rendererCamino = _objCamino.AddComponent<MeshRenderer>();
        _rendererCamino.shadowCastingMode = ShadowCastingMode.Off;
        _rendererCamino.receiveShadows = false;
        _rendererCamino.sharedMaterial = materialCamino
            ? materialCamino
            : CrearMaterialFallback("Project/GuiaCamino");
        _rendererCamino.enabled = false;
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
            if (_rendererCamino) _rendererCamino.enabled = false;
            if (_rendererHaz) _rendererHaz.enabled = false;
            return;
        }

        Vector3 hoyoPos = espacio.PoseHoyo.position;
        ActualizarHaz(hoyoPos);

        if (partida.EnTransicion)
        {
            if (_rendererCamino) _rendererCamino.enabled = false;
            return;
        }

        Vector3 bolaPos = partida.bola.position;
        bool cambioHoyo = (hoyoPos - _ultimoHoyo).sqrMagnitude > 0.0025f;
        bool cambioBola = (bolaPos - _ultimaBola).sqrMagnitude > 0.0036f;

        if (!cambioHoyo && (!cambioBola || Time.time < _siguienteActualizacion))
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
            _rendererCamino.enabled = false;
            return;
        }

        SuavizarChaikin(_rutaCruda, _rutaSuave, 2);
        if (!RecortarExtremos(_rutaSuave, margenDesdeBola, margenHastaHoyo, _rutaRecortada))
        {
            _rendererCamino.enabled = false;
            return;
        }

        Subdividir(_rutaRecortada, 0.15f, _rutaFinal);
        if (_rutaFinal.Count < 2)
        {
            _rendererCamino.enabled = false;
            return;
        }

        ConstruirMallaCinta(_rutaFinal, hoyoPos.y + alturaSobreSuelo);
        _rendererCamino.enabled = true;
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
            total += DistanciaXZ(entrada[i - 1], entrada[i]);

        if (total <= recorteInicio + recorteFin + 0.08f)
            return false;

        float desde = recorteInicio;
        float hasta = total - recorteFin;
        float acum = 0f;

        for (int i = 0; i < entrada.Count - 1; i++)
        {
            Vector3 a = entrada[i];
            Vector3 b = entrada[i + 1];
            float seg = DistanciaXZ(a, b);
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
            float dist = DistanciaXZ(a, b);
            int pasos = Mathf.Max(1, Mathf.CeilToInt(dist / pasoMaximo));
            for (int k = 1; k <= pasos; k++)
                salida.Add(Vector3.Lerp(a, b, (float)k / pasos));
        }
    }

    void ConstruirMallaCinta(List<Vector3> puntos, float alturaY)
    {
        _verts.Clear();
        _uvs.Clear();
        _uvs2.Clear();
        _tris.Clear();

        int n = puntos.Count;
        float largoTotal = 0f;
        for (int i = 1; i < n; i++)
            largoTotal += DistanciaXZ(puntos[i - 1], puntos[i]);

        if (largoTotal < 0.01f) return;

        float medioAncho = anchoCamino * 0.5f;
        float acum = 0f;

        for (int i = 0; i < n; i++)
        {
            if (i > 0)
                acum += DistanciaXZ(puntos[i - 1], puntos[i]);

            Vector3 dir;
            if (i == 0)
                dir = puntos[1] - puntos[0];
            else if (i == n - 1)
                dir = puntos[n - 1] - puntos[n - 2];
            else
                dir = (puntos[i + 1] - puntos[i]).normalized + (puntos[i] - puntos[i - 1]).normalized;

            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            else dir.Normalize();

            Vector3 lateral = Vector3.Cross(Vector3.up, dir).normalized;
            Vector3 centro = new Vector3(puntos[i].x, alturaY, puntos[i].z);

            _verts.Add(centro - lateral * medioAncho);
            _verts.Add(centro + lateral * medioAncho);

            float tNorm = acum / largoTotal;
            _uvs.Add(new Vector2(acum, 0f));
            _uvs.Add(new Vector2(acum, 1f));
            _uvs2.Add(new Vector2(tNorm, 0f));
            _uvs2.Add(new Vector2(tNorm, 1f));

            if (i < n - 1)
            {
                int v = i * 2;
                _tris.Add(v);
                _tris.Add(v + 2);
                _tris.Add(v + 1);

                _tris.Add(v + 1);
                _tris.Add(v + 2);
                _tris.Add(v + 3);
            }
        }

        _mallaCamino.Clear();
        _mallaCamino.SetVertices(_verts);
        _mallaCamino.SetUVs(0, _uvs);
        _mallaCamino.SetUVs(1, _uvs2);
        _mallaCamino.SetTriangles(_tris, 0);
        _mallaCamino.RecalculateBounds();
    }

    static float DistanciaXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
