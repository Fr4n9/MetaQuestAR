using UnityEngine;

public class RaquetaVisual : MonoBehaviour
{
    public Color colorMarco = new Color(0.14f, 0.45f, 0.90f, 1f);
    public Color colorMango = new Color(0.12f, 0.13f, 0.16f, 1f);
    public Color colorCuerdas = new Color(0.95f, 0.96f, 0.98f, 1f);

    const float CentroCabezaY = 0.48f;
    const float RadioX = 0.135f;
    const float RadioY = 0.165f;
    const float GrosorTubo = 0.011f;

    Material _matMarco;
    Material _matMango;
    Material _matCuerdas;
    Mesh _mallaMarco;

    static Mesh _mallaCilindro;
    static Mesh _mallaCubo;

    void Awake()
    {
        ConstruirVisual();
    }

    void OnDestroy()
    {
        if (_matMarco) Destroy(_matMarco);
        if (_matMango) Destroy(_matMango);
        if (_matCuerdas) Destroy(_matCuerdas);
        if (_mallaMarco) Destroy(_mallaMarco);
    }

    void ConstruirVisual()
    {
        if (transform.Find("VisualRaqueta")) return;

        var raiz = new GameObject("VisualRaqueta");
        raiz.transform.SetParent(transform, false);

        _matMarco = CrearMaterial(colorMarco, 0.55f, 0.25f);
        _matMango = CrearMaterial(colorMango, 0.2f, 0.05f);
        _matCuerdas = CrearMaterial(colorCuerdas, 0.35f, 0.0f);

        CrearPrimitiva(PrimitiveType.Cylinder, raiz.transform, "Mango",
            new Vector3(0f, 0.11f, 0f), Quaternion.identity, new Vector3(0.036f, 0.11f, 0.030f), _matMango);

        CrearPrimitiva(PrimitiveType.Cylinder, raiz.transform, "Tapon",
            new Vector3(0f, 0.002f, 0f), Quaternion.identity, new Vector3(0.042f, 0.010f, 0.036f), _matMarco);

        CrearBarra(raiz.transform, "CuelloIzq",
            new Vector3(-0.01f, 0.21f, 0f), new Vector3(-0.068f, 0.342f, 0f), 0.014f, _matMarco);
        CrearBarra(raiz.transform, "CuelloDer",
            new Vector3(0.01f, 0.21f, 0f), new Vector3(0.068f, 0.342f, 0f), 0.014f, _matMarco);

        var marco = new GameObject("Aro");
        marco.transform.SetParent(raiz.transform, false);
        marco.transform.localPosition = new Vector3(0f, CentroCabezaY, 0f);
        _mallaMarco = CrearMallaToroEliptico(RadioX, RadioY, GrosorTubo, 28, 10);
        marco.AddComponent<MeshFilter>().sharedMesh = _mallaMarco;
        marco.AddComponent<MeshRenderer>().sharedMaterial = _matMarco;

        var cuerdas = new GameObject("Cordaje");
        cuerdas.transform.SetParent(raiz.transform, false);
        cuerdas.transform.localPosition = new Vector3(0f, CentroCabezaY, 0f);

        for (int i = -3; i <= 3; i++)
        {
            float x = i * (RadioX * 0.25f);
            float factor = Mathf.Sqrt(Mathf.Max(0.05f, 1f - (x * x) / (RadioX * RadioX)));
            float largo = RadioY * 2f * factor;
            CrearPrimitiva(PrimitiveType.Cube, cuerdas.transform, $"CuerdaV{i}",
                new Vector3(x, 0f, 0f), Quaternion.identity, new Vector3(0.0025f, largo, 0.0025f), _matCuerdas);
        }

        for (int j = -4; j <= 4; j++)
        {
            float y = j * (RadioY * 0.20f);
            float factor = Mathf.Sqrt(Mathf.Max(0.05f, 1f - (y * y) / (RadioY * RadioY)));
            float ancho = RadioX * 2f * factor;
            CrearPrimitiva(PrimitiveType.Cube, cuerdas.transform, $"CuerdaH{j}",
                new Vector3(0f, y, 0f), Quaternion.identity, new Vector3(ancho, 0.0025f, 0.0025f), _matCuerdas);
        }
    }

    static void CrearBarra(Transform padre, string nombre, Vector3 a, Vector3 b, float diametro, Material mat)
    {
        Vector3 delta = b - a;
        float largo = delta.magnitude;
        if (largo < 0.001f) return;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        CrearPrimitiva(PrimitiveType.Cylinder, padre, nombre, (a + b) * 0.5f, rot,
            new Vector3(diametro, largo * 0.5f, diametro), mat);
    }

    static void CrearPrimitiva(PrimitiveType tipo, Transform padre, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        go.AddComponent<MeshFilter>().sharedMesh = ObtenerMalla(tipo);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    static Mesh ObtenerMalla(PrimitiveType tipo)
    {
        if (tipo == PrimitiveType.Cylinder && _mallaCilindro) return _mallaCilindro;
        if (tipo == PrimitiveType.Cube && _mallaCubo) return _mallaCubo;

        var temp = GameObject.CreatePrimitive(tipo);
        var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        DestroyImmediate(temp);

        if (tipo == PrimitiveType.Cylinder) _mallaCilindro = mesh;
        else if (tipo == PrimitiveType.Cube) _mallaCubo = mesh;
        return mesh;
    }

    static Mesh CrearMallaToroEliptico(float rx, float ry, float rTubo, int segAnillo, int segTubo)
    {
        var mesh = new Mesh { name = "AroRaqueta" };
        int vertsPorAnillo = segTubo + 1;
        int totalVerts = (segAnillo + 1) * vertsPorAnillo;
        var verts = new Vector3[totalVerts];
        var normals = new Vector3[totalVerts];
        var tris = new int[segAnillo * segTubo * 6];

        for (int i = 0; i <= segAnillo; i++)
        {
            float u = (float)i / segAnillo * Mathf.PI * 2f;
            float cosU = Mathf.Cos(u);
            float sinU = Mathf.Sin(u);
            Vector3 centro = new Vector3(cosU * rx, sinU * ry, 0f);
            Vector3 radial = new Vector3(cosU / rx, sinU / ry, 0f).normalized;

            for (int j = 0; j <= segTubo; j++)
            {
                float v = (float)j / segTubo * Mathf.PI * 2f;
                Vector3 normal = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                int idx = i * vertsPorAnillo + j;
                verts[idx] = centro + normal * rTubo;
                normals[idx] = normal.normalized;
            }
        }

        int t = 0;
        for (int i = 0; i < segAnillo; i++)
        {
            for (int j = 0; j < segTubo; j++)
            {
                int a = i * vertsPorAnillo + j;
                int b = (i + 1) * vertsPorAnillo + j;
                int c = (i + 1) * vertsPorAnillo + j + 1;
                int d = i * vertsPorAnillo + j + 1;

                tris[t++] = a; tris[t++] = b; tris[t++] = d;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    static Material CrearMaterial(Color color, float smoothness, float metallic)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        return mat;
    }
}
