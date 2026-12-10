using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Copa 3D opaca físicamente sumergida bajo el plano del suelo (FLOOR).
/// Combinada con el recorte circular en OclusionPassthrough.shader y el hueco físico en RoomColliders,
/// permite ver el interior hundido del hoyo con paralaje real y que la bola caiga por gravedad
/// hasta el trigger situado en el fondo de la copa.
/// </summary>
public class HoyoSumergidoMRUK : MonoBehaviour
{
    public float profundidad = 0.22f;
    public float radioActual = 0.12f;

    const int Segmentos = 28;
    const int SegmentosColision = 12;

    GameObject _contenedorCopa;
    Mesh _mallaParedInterior;
    Mesh _mallaCuelloSuperior;
    Mesh _mallaFondo;
    Material _matInterior;
    Material _matCuello;
    Material _matFondo;

    TriggerFondoCopa _triggerFondo;
    bool _construido;
    float _radioConstruido = -1f;

    public event Action<Collider> OnBolaEnFondoCopa;

    void OnDestroy()
    {
        if (_triggerFondo) _triggerFondo.OnEntrada -= AlEntrarEnFondo;
        if (_contenedorCopa) Destroy(_contenedorCopa);
        if (_mallaParedInterior) Destroy(_mallaParedInterior);
        if (_mallaCuelloSuperior) Destroy(_mallaCuelloSuperior);
        if (_mallaFondo) Destroy(_mallaFondo);
        if (_matInterior) Destroy(_matInterior);
        if (_matCuello) Destroy(_matCuello);
        if (_matFondo) Destroy(_matFondo);
    }

    public void Configurar(Vector3 posSuelo, float radio, bool visible)
    {
        radioActual = Mathf.Max(0.06f, radio);

        if (!_construido || Mathf.Abs(_radioConstruido - radioActual) > 0.005f)
            ConstruirCopa(radioActual);

        if (_contenedorCopa)
        {
            _contenedorCopa.transform.SetPositionAndRotation(posSuelo, Quaternion.identity);
            _contenedorCopa.SetActive(visible);
        }
    }

    public void EstablecerVisible(bool visible)
    {
        if (_contenedorCopa)
            _contenedorCopa.SetActive(visible);
    }

    void AlEntrarEnFondo(Collider otro)
    {
        OnBolaEnFondoCopa?.Invoke(otro);
    }

    void ConstruirCopa(float radio)
    {
        if (_triggerFondo) _triggerFondo.OnEntrada -= AlEntrarEnFondo;
        if (_contenedorCopa) Destroy(_contenedorCopa);
        if (_mallaParedInterior) Destroy(_mallaParedInterior);
        if (_mallaCuelloSuperior) Destroy(_mallaCuelloSuperior);
        if (_mallaFondo) Destroy(_mallaFondo);

        AsegurarMateriales();

        _contenedorCopa = new GameObject("CopaHoyoSumergido3D");
        _contenedorCopa.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        float altoCuello = 0.032f;

        // 1. Pared cilíndrica interior oscura (caras apuntando hacia dentro del agujero)
        _mallaParedInterior = CrearCilindroInterior(radio, -profundidad, -altoCuello, Segmentos);
        CrearHijoMesh("ParedInteriorCopa", _mallaParedInterior, _matInterior, _contenedorCopa.transform);

        // 2. Cuello superior claro justo al ras del suelo para lectura nítida del borde del hoyo
        _mallaCuelloSuperior = CrearCilindroInterior(radio, -altoCuello, 0.002f, Segmentos);
        CrearHijoMesh("CuelloSuperiorCopa", _mallaCuelloSuperior, _matCuello, _contenedorCopa.transform);

        // 3. Disco opaco en el fondo de la copa (caras apuntando hacia +Y)
        _mallaFondo = CrearDiscoSuperior(radio + 0.004f, -profundidad, Segmentos);
        CrearHijoMesh("FondoCopa", _mallaFondo, _matFondo, _contenedorCopa.transform);

        // 4. Colliders físicos de las paredes cilíndricas (12 paneles) + fondo sólido para retener la bola dentro
        const float grosorPared = 0.028f;
        float anchoPanel = 2f * radio * Mathf.Tan(Mathf.PI / SegmentosColision) + 0.014f;
        float distCentro = radio + grosorPared * 0.5f;

        for (int i = 0; i < SegmentosColision; i++)
        {
            float ang = (i / (float)SegmentosColision) * Mathf.PI * 2f;
            float cos = Mathf.Cos(ang);
            float sin = Mathf.Sin(ang);

            var panel = new GameObject($"ParedColCopa_{i}");
            panel.transform.SetParent(_contenedorCopa.transform, false);
            panel.transform.localPosition = new Vector3(cos * distCentro, -profundidad * 0.5f - 0.005f, sin * distCentro);
            panel.transform.localRotation = Quaternion.LookRotation(new Vector3(cos, 0f, sin), Vector3.up);

            var box = panel.AddComponent<BoxCollider>();
            box.size = new Vector3(anchoPanel, profundidad, grosorPared);
        }

        var fondoColGo = new GameObject("FondoColCopa");
        fondoColGo.transform.SetParent(_contenedorCopa.transform, false);
        fondoColGo.transform.localPosition = new Vector3(0f, -profundidad - 0.02f, 0f);
        var fondoBox = fondoColGo.AddComponent<BoxCollider>();
        fondoBox.size = new Vector3(radio * 2.4f, 0.04f, radio * 2.4f);

        // 5. Trigger de gol en el interior profundo de la copa (solo se activa cuando la bola cae dentro)
        var triggerGo = new GameObject("TriggerFondoCopa");
        triggerGo.transform.SetParent(_contenedorCopa.transform, false);
        triggerGo.transform.localPosition = new Vector3(0f, -profundidad + 0.065f, 0f);
        var trig = triggerGo.AddComponent<SphereCollider>();
        trig.isTrigger = true;
        trig.radius = Mathf.Max(0.055f, radio * 0.72f);

        _triggerFondo = triggerGo.AddComponent<TriggerFondoCopa>();
        _triggerFondo.OnEntrada += AlEntrarEnFondo;

        _radioConstruido = radio;
        _construido = true;
    }

    static void CrearHijoMesh(string nombre, Mesh malla, Material mat, Transform padre)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = malla;
        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.sharedMaterial = mat;
    }

    void AsegurarMateriales()
    {
        if (!_matInterior)
            _matInterior = CrearMaterialURP(new Color(0.08f, 0.14f, 0.10f, 1f), smoothness: 0.25f, emision: new Color(0.02f, 0.04f, 0.03f, 1f));
        if (!_matCuello)
            _matCuello = CrearMaterialURP(new Color(0.86f, 0.89f, 0.92f, 1f), smoothness: 0.45f, emision: new Color(0.10f, 0.11f, 0.12f, 1f));
        if (!_matFondo)
            _matFondo = CrearMaterialURP(new Color(0.02f, 0.03f, 0.03f, 1f), smoothness: 0.10f, emision: Color.black);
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

    static Mesh CrearCilindroInterior(float radio, float yAbajo, float yArriba, int segmentos)
    {
        var mesh = new Mesh { name = "CilindroInteriorCopa" };
        int cols = segmentos + 1;
        var verts = new Vector3[cols * 2];
        var normals = new Vector3[cols * 2];
        var tris = new int[segmentos * 6];

        for (int i = 0; i <= segmentos; i++)
        {
            float ang = (i / (float)segmentos) * Mathf.PI * 2f;
            float cos = Mathf.Cos(ang);
            float sin = Mathf.Sin(ang);
            Vector3 normalAdentro = new Vector3(-cos, 0f, -sin);

            int abajo = i * 2;
            int arriba = abajo + 1;
            verts[abajo] = new Vector3(cos * radio, yAbajo, sin * radio);
            verts[arriba] = new Vector3(cos * radio, yArriba, sin * radio);
            normals[abajo] = normalAdentro;
            normals[arriba] = normalAdentro;

            if (i < segmentos)
            {
                int t = i * 6;
                // Winding invertido para ser visible desde el interior del agujero
                tris[t] = abajo;
                tris[t + 1] = abajo + 2;
                tris[t + 2] = arriba;

                tris[t + 3] = arriba;
                tris[t + 4] = abajo + 2;
                tris[t + 5] = arriba + 2;
            }
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh CrearDiscoSuperior(float radio, float y, int segmentos)
    {
        var mesh = new Mesh { name = "DiscoFondoCopa" };
        var verts = new Vector3[segmentos + 1];
        var normals = new Vector3[segmentos + 1];
        var tris = new int[segmentos * 3];

        verts[0] = new Vector3(0f, y, 0f);
        normals[0] = Vector3.up;

        for (int i = 0; i < segmentos; i++)
        {
            float ang = (i / (float)segmentos) * Mathf.PI * 2f;
            verts[i + 1] = new Vector3(Mathf.Cos(ang) * radio, y, Mathf.Sin(ang) * radio);
            normals[i + 1] = Vector3.up;

            int next = (i + 1) % segmentos;
            int t = i * 3;
            tris[t] = 0;
            tris[t + 1] = next + 1;
            tris[t + 2] = i + 1;
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    class TriggerFondoCopa : MonoBehaviour
    {
        public event Action<Collider> OnEntrada;
        void OnTriggerEnter(Collider otro) => OnEntrada?.Invoke(otro);
    }
}
