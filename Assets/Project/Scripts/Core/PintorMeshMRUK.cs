using System.Collections;
using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using UnityEngine;

/// <summary>
/// Añade el material PintadoMRUK como segunda pasada sobre las mallas de EffectMesh
/// y actualiza los uniforms globales de shader para el camino de Golf, hoyo y dianas de Tenis.
/// </summary>
public class PintorMeshMRUK : MonoBehaviour
{
    public const int MaxPuntosRuta = 64;
    public const int MaxDianas = 24;

    [Header("Referencias MRUK")]
    public EffectMesh effectMesh;
    public Material materialOclusion;
    public Material materialPintado;

    [Header("Ajustes por defecto")]
    public float anchoCaminoDefecto = 0.16f;

    static readonly int IdRutaActiva = Shader.PropertyToID("_RutaActiva");
    static readonly int IdRutaCount = Shader.PropertyToID("_RutaCount");
    static readonly int IdRutaPuntos = Shader.PropertyToID("_RutaPuntos");
    static readonly int IdRutaLargoTotal = Shader.PropertyToID("_RutaLargoTotal");
    static readonly int IdRutaAncho = Shader.PropertyToID("_RutaAncho");
    static readonly int IdRutaAlturaY = Shader.PropertyToID("_RutaAlturaY");

    static readonly int IdHoyoActivo = Shader.PropertyToID("_HoyoActivo");
    static readonly int IdHoyoRecorteSuelo = Shader.PropertyToID("_HoyoRecorteSuelo");
    static readonly int IdHoyoPosRadio = Shader.PropertyToID("_HoyoPosRadio");

    static readonly int IdDianasActivas = Shader.PropertyToID("_DianasActivas");
    static readonly int IdDianasCount = Shader.PropertyToID("_DianasCount");
    static readonly int IdDianasPosRadio = Shader.PropertyToID("_DianasPosRadio");
    static readonly int IdDianasNormalEstado = Shader.PropertyToID("_DianasNormalEstado");

    readonly Vector4[] _bufferRuta = new Vector4[MaxPuntosRuta];
    readonly Vector4[] _bufferDianasPosRadio = new Vector4[MaxDianas];
    readonly Vector4[] _bufferDianasNormalEstado = new Vector4[MaxDianas];

    int _ultimaCantidadMallas = -1;
    bool _advertenciaLabelsEmitida;
    bool _advertenciaMaterialEmitida;
    Coroutine _corrutinaSincronizacion;

    void Awake()
    {
        if (!effectMesh) effectMesh = FindFirstObjectByType<EffectMesh>();
        Shader.SetGlobalFloat(IdRutaAncho, anchoCaminoDefecto);
        LimpiarTodo();
    }

    void Start()
    {
        if (!effectMesh) effectMesh = FindFirstObjectByType<EffectMesh>();
        ValidarConfiguracionEffectMesh();

        if (MRUK.Instance)
            MRUK.Instance.RegisterSceneLoadedCallback(AlCargarEscenaMRUK);

        SincronizarMaterialesEnMallas();
    }

    void OnDisable()
    {
        LimpiarTodo();
    }

    void OnDestroy()
    {
        LimpiarTodo();
    }

    void LateUpdate()
    {
        if (!effectMesh || effectMesh.EffectMeshObjects == null) return;
        int cantidadActual = effectMesh.EffectMeshObjects.Count;
        if (cantidadActual > 0 && cantidadActual != _ultimaCantidadMallas)
            SincronizarMaterialesEnMallas();
    }

    void AlCargarEscenaMRUK()
    {
        ValidarConfiguracionEffectMesh();
        SincronizarMaterialesEnMallas();

        if (_corrutinaSincronizacion != null)
            StopCoroutine(_corrutinaSincronizacion);
        _corrutinaSincronizacion = StartCoroutine(SincronizarTrasCargaCoroutine());
    }

    IEnumerator SincronizarTrasCargaCoroutine()
    {
        // EffectMesh puede generar sus mallas justo después de nuestro callback de SceneLoaded
        for (int i = 0; i < 15; i++)
        {
            yield return null;
            SincronizarMaterialesEnMallas();
        }
        _corrutinaSincronizacion = null;
    }

    void ValidarConfiguracionEffectMesh()
    {
        if (!effectMesh)
        {
            Debug.LogWarning("[PintorMeshMRUK] No se encontró el componente EffectMesh en la escena.", this);
            return;
        }

        if (!_advertenciaLabelsEmitida)
        {
            bool tieneFloor = (effectMesh.Labels & MRUKAnchor.SceneLabels.FLOOR) != 0;
            bool tieneCeiling = (effectMesh.Labels & MRUKAnchor.SceneLabels.CEILING) != 0;
            if (!tieneFloor || !tieneCeiling)
            {
                _advertenciaLabelsEmitida = true;
                Debug.LogWarning(
                    $"[PintorMeshMRUK] EffectMesh.Labels no incluye {( !tieneFloor && !tieneCeiling ? "FLOOR ni CEILING" : (!tieneFloor ? "FLOOR" : "CEILING") )}. " +
                    "Márcalos en el Inspector de EffectMesh para que el camino/hoyo y las dianas en techo se pinten sobre la mesh.",
                    effectMesh);
            }
        }
    }

    public void SincronizarMaterialesEnMallas()
    {
        if (!effectMesh || effectMesh.EffectMeshObjects == null) return;

        if (!materialPintado)
        {
            if (!_advertenciaMaterialEmitida)
            {
                _advertenciaMaterialEmitida = true;
                Debug.LogWarning("[PintorMeshMRUK] Falta asignar 'materialPintado' (PintadoMRUK.mat).", this);
            }
            return;
        }

        int procesadas = 0;
        foreach (var kvp in effectMesh.EffectMeshObjects)
        {
            var obj = kvp.Value;
            if (obj == null || !obj.effectMeshGO) continue;

            var renderers = obj.effectMeshGO.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mr = renderers[i];
                if (!mr) continue;
                AsegurarDobleMaterial(mr);
                procesadas++;
            }
        }

        if (procesadas > 0)
            _ultimaCantidadMallas = effectMesh.EffectMeshObjects.Count;
    }

    void AsegurarDobleMaterial(MeshRenderer mr)
    {
        var actuales = mr.sharedMaterials;
        Material oclusion = materialOclusion
            ? materialOclusion
            : (actuales != null && actuales.Length > 0 && actuales[0] != materialPintado
                ? actuales[0]
                : effectMesh.MeshMaterial);

        if (actuales != null && actuales.Length == 2 &&
            actuales[0] == oclusion && actuales[1] == materialPintado)
        {
            return;
        }

        if (oclusion)
            mr.sharedMaterials = new[] { oclusion, materialPintado };
        else
            mr.sharedMaterials = new[] { materialPintado };
    }

    public void ActualizarCaminoGolf(List<Vector3> puntos, float alturaSuelo, bool visible)
    {
        ActualizarCaminoGolf(puntos, alturaSuelo, visible, anchoCaminoDefecto);
    }

    public void ActualizarCaminoGolf(List<Vector3> puntos, float alturaSuelo, bool visible, float anchoCamino)
    {
        if (!visible || puntos == null || puntos.Count < 2)
        {
            Shader.SetGlobalFloat(IdRutaActiva, 0f);
            Shader.SetGlobalFloat(IdRutaCount, 0f);
            return;
        }

        int origCount = puntos.Count;
        int count = Mathf.Min(origCount, MaxPuntosRuta);
        float acum = 0f;
        Vector3 prev = Vector3.zero;

        for (int i = 0; i < count; i++)
        {
            int srcIdx = count == origCount
                ? i
                : Mathf.RoundToInt((float)i / (count - 1) * (origCount - 1));
            Vector3 p = puntos[srcIdx];
            if (i > 0)
                acum += UtilidadesMR.DistanciaXZ(prev, p);
            prev = p;
            _bufferRuta[i] = new Vector4(p.x, p.y, p.z, acum);
        }

        for (int i = count; i < MaxPuntosRuta; i++)
            _bufferRuta[i] = Vector4.zero;

        float ancho = anchoCamino > 0.001f ? anchoCamino : anchoCaminoDefecto;
        Shader.SetGlobalFloat(IdRutaAncho, ancho);
        Shader.SetGlobalFloat(IdRutaAlturaY, alturaSuelo);
        Shader.SetGlobalFloat(IdRutaLargoTotal, Mathf.Max(0.01f, acum));
        Shader.SetGlobalFloat(IdRutaCount, count);
        Shader.SetGlobalVectorArray(IdRutaPuntos, _bufferRuta);
        Shader.SetGlobalFloat(IdRutaActiva, 1f);
    }

    public void ActualizarHoyoGolf(Vector3 posicion, float radio, bool visible, bool recorteSuelo = true)
    {
        Shader.SetGlobalFloat(IdHoyoActivo, visible ? 1f : 0f);
        Shader.SetGlobalFloat(IdHoyoRecorteSuelo, (visible && recorteSuelo) ? 1f : 0f);
        Shader.SetGlobalVector(IdHoyoPosRadio, new Vector4(posicion.x, posicion.y, posicion.z, Mathf.Max(0.02f, radio)));
    }

    public void ActualizarDianasTenis(Vector4[] posRadio, Vector4[] normalEstado, int count, bool visible)
    {
        int n = (visible && posRadio != null && normalEstado != null)
            ? Mathf.Clamp(count, 0, MaxDianas)
            : 0;

        for (int i = 0; i < n; i++)
        {
            _bufferDianasPosRadio[i] = posRadio[i];
            _bufferDianasNormalEstado[i] = normalEstado[i];
        }
        for (int i = n; i < MaxDianas; i++)
        {
            _bufferDianasPosRadio[i] = Vector4.zero;
            _bufferDianasNormalEstado[i] = Vector4.zero;
        }

        Shader.SetGlobalFloat(IdDianasCount, n);
        Shader.SetGlobalVectorArray(IdDianasPosRadio, _bufferDianasPosRadio);
        Shader.SetGlobalVectorArray(IdDianasNormalEstado, _bufferDianasNormalEstado);
        Shader.SetGlobalFloat(IdDianasActivas, n > 0 ? 1f : 0f);
    }

    public void LimpiarTodo()
    {
        for (int i = 0; i < MaxPuntosRuta; i++)
            _bufferRuta[i] = Vector4.zero;
        for (int i = 0; i < MaxDianas; i++)
        {
            _bufferDianasPosRadio[i] = Vector4.zero;
            _bufferDianasNormalEstado[i] = Vector4.zero;
        }

        Shader.SetGlobalFloat(IdRutaActiva, 0f);
        Shader.SetGlobalFloat(IdRutaCount, 0f);
        Shader.SetGlobalFloat(IdRutaLargoTotal, 0f);
        Shader.SetGlobalVectorArray(IdRutaPuntos, _bufferRuta);

        Shader.SetGlobalFloat(IdHoyoActivo, 0f);
        Shader.SetGlobalFloat(IdHoyoRecorteSuelo, 0f);
        Shader.SetGlobalVector(IdHoyoPosRadio, Vector4.zero);

        Shader.SetGlobalFloat(IdDianasActivas, 0f);
        Shader.SetGlobalFloat(IdDianasCount, 0f);
        Shader.SetGlobalVectorArray(IdDianasPosRadio, _bufferDianasPosRadio);
        Shader.SetGlobalVectorArray(IdDianasNormalEstado, _bufferDianasNormalEstado);
    }
}
