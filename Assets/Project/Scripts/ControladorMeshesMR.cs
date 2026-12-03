using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Meta.XR.MRUtilityKit;
using Oculus.Interaction.Input;
using UnityEngine;

public enum AmbitoEdicionMR
{
    Apuntada,
    Paredes,
    Muebles,
    Suelo,
    Todo
}

public class ControladorMeshesMR : MonoBehaviour
{
    [Header("Referencias")]
    public PlaySpace espacio;
    public RoomColliders roomColliders;
    public CargadorNiveles cargador;
    public Shader shaderSuperficieAR;

    [Header("Selección")]
    public float distanciaMaximaApuntado = 8f;

    readonly List<SuperficieEscaneadaMR> _superficies = new();
    readonly Dictionary<Collider, SuperficieEscaneadaMR> _porCollider = new();

    IHand _manoDerecha;
    IHand _manoIzquierda;
    SuperficieEscaneadaMR _apuntada;
    SuperficieEscaneadaMR _seleccionadaManual;

    AmbitoEdicionMR _ambito = AmbitoEdicionMR.Todo;
    ModoVisualMeshMR _modoVisualGlobal = ModoVisualMeshMR.Oclusion;
    ModoFisicoMeshMR _modoFisicoGlobal = ModoFisicoMeshMR.Normal;
    int _nivelOpacidad = 0; // 0=Auto, 1=25%, 2=55%, 3=80%
    float _siguienteBusquedaManos;
    bool _reescaneando;

    public IReadOnlyList<SuperficieEscaneadaMR> Superficies => _superficies;
    public SuperficieEscaneadaMR Apuntada => _apuntada;
    public SuperficieEscaneadaMR Seleccionada => _seleccionadaManual ? _seleccionadaManual : _apuntada;
    public AmbitoEdicionMR Ambito => _ambito;
    public ModoVisualMeshMR ModoVisualGlobal => _modoVisualGlobal;
    public ModoFisicoMeshMR ModoFisicoGlobal => _modoFisicoGlobal;
    public int NivelOpacidad => _nivelOpacidad;
    public bool EstaReescaneando => _reescaneando;

    public event Action OnMeshesActualizadas;
    public event Action OnReescaneoCompletado;

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!roomColliders) roomColliders = GetComponent<RoomColliders>();
        if (!roomColliders) roomColliders = FindFirstObjectByType<RoomColliders>();
        if (!cargador && espacio) cargador = espacio.cargador;
        if (!cargador) cargador = FindFirstObjectByType<CargadorNiveles>();
        if (!shaderSuperficieAR) shaderSuperficieAR = Shader.Find("Project/SuperficieAR");
    }

    void Start()
    {
        if (roomColliders)
            roomColliders.OnCollidersCreados += AlCargarSala;
        if (MRUK.Instance)
            MRUK.Instance.RegisterSceneLoadedCallback(AlCargarSala);
    }

    void OnDestroy()
    {
        if (roomColliders)
            roomColliders.OnCollidersCreados -= AlCargarSala;
    }

    void AlCargarSala()
    {
        StartCoroutine(VincularTrasFrameCoroutine());
    }

    IEnumerator VincularTrasFrameCoroutine()
    {
        // Espera un frame para garantizar que EffectMesh y RoomColliders hayan creado sus hijos
        yield return null;
        RefrescarSuperficies();
    }

    public void RefrescarSuperficies()
    {
        _superficies.Clear();
        _porCollider.Clear();

        if (!MRUK.Instance) return;
        var sala = MRUK.Instance.GetCurrentRoom();
        if (sala == null && MRUK.Instance.Rooms.Count > 0)
            sala = MRUK.Instance.Rooms[0];
        if (sala == null) return;

        foreach (var ancla in sala.Anchors)
        {
            if (!ancla) continue;
            var sup = ancla.GetComponent<SuperficieEscaneadaMR>();
            if (!sup) sup = ancla.gameObject.AddComponent<SuperficieEscaneadaMR>();

            sup.Inicializar(ancla, shaderSuperficieAR);
            _superficies.Add(sup);

            var cols = sup.Colliders;
            for (int i = 0; i < cols.Count; i++)
            {
                if (cols[i]) _porCollider[cols[i]] = sup;
            }
        }

        OnMeshesActualizadas?.Invoke();
    }

    void Update()
    {
        if (_superficies.Count == 0) return;

        if ((_manoDerecha == null || _manoIzquierda == null) && Time.time >= _siguienteBusquedaManos)
        {
            _siguienteBusquedaManos = Time.time + 0.8f;
            BuscarManos();
        }

        ActualizarApuntado();
    }

    void BuscarManos()
    {
        var manos = FindObjectsByType<Oculus.Interaction.Input.Hand>(FindObjectsSortMode.None);
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness == Handedness.Right) _manoDerecha = m;
            else if (m.Handedness == Handedness.Left) _manoIzquierda = m;
        }
    }

    void ActualizarApuntado()
    {
        if (!TryObtenerRayoApuntado(out Ray rayo))
            return;

        SuperficieEscaneadaMR nueva = null;
        if (Physics.Raycast(rayo, out RaycastHit hit, distanciaMaximaApuntado))
            _porCollider.TryGetValue(hit.collider, out nueva);

        if (nueva == _apuntada) return;

        if (_apuntada && _apuntada != _seleccionadaManual)
            _apuntada.EstablecerSeleccionada(false);

        _apuntada = nueva;

        if (_apuntada && _ambito == AmbitoEdicionMR.Apuntada)
            _apuntada.EstablecerSeleccionada(true);

        OnMeshesActualizadas?.Invoke();
    }

    bool TryObtenerRayoApuntado(out Ray rayo)
    {
        if (TryRayoMano(_manoDerecha, out rayo)) return true;
        if (TryRayoMano(_manoIzquierda, out rayo)) return true;

        if (espacio && espacio.cabeza)
        {
            rayo = new Ray(espacio.cabeza.position, espacio.cabeza.forward);
            return true;
        }

        rayo = default;
        return false;
    }

    static bool TryRayoMano(IHand mano, out Ray rayo)
    {
        if (mano != null && mano.IsConnected && mano.IsTrackedDataValid && mano.GetPointerPose(out Pose pose))
        {
            rayo = new Ray(pose.position, pose.forward);
            return true;
        }
        rayo = default;
        return false;
    }

    public SuperficieEscaneadaMR ObtenerSuperficieDeCollider(Collider col)
    {
        if (!col) return null;
        if (_porCollider.TryGetValue(col, out var sup)) return sup;
        return col.GetComponentInParent<SuperficieEscaneadaMR>();
    }

    public void FijarSeleccionApuntada()
    {
        if (_seleccionadaManual && _seleccionadaManual != _apuntada)
            _seleccionadaManual.EstablecerSeleccionada(false);

        _seleccionadaManual = _apuntada;
        if (_seleccionadaManual)
        {
            _seleccionadaManual.EstablecerSeleccionada(true);
            _seleccionadaManual.LanzarPulso(Color.white, 0.85f);
        }
        OnMeshesActualizadas?.Invoke();
    }

    public void SiguienteAmbito()
    {
        _ambito = (AmbitoEdicionMR)(((int)_ambito + 1) % 5);
        for (int i = 0; i < _superficies.Count; i++)
        {
            bool resaltar = _ambito == AmbitoEdicionMR.Apuntada && _superficies[i] == Seleccionada;
            _superficies[i].EstablecerSeleccionada(resaltar);
        }
        OnMeshesActualizadas?.Invoke();
    }

    public void SiguienteModoVisual()
    {
        _modoVisualGlobal = (ModoVisualMeshMR)(((int)_modoVisualGlobal + 1) % 4);
        AplicarEnAmbito(s => s.EstablecerModoVisual(_modoVisualGlobal));
    }

    public void SiguienteModoFisico()
    {
        _modoFisicoGlobal = (ModoFisicoMeshMR)(((int)_modoFisicoGlobal + 1) % 5);
        AplicarEnAmbito(s => s.EstablecerModoFisico(_modoFisicoGlobal));
    }

    public void SiguienteOpacidad()
    {
        _nivelOpacidad = (_nivelOpacidad + 1) % 4;
        float valor = _nivelOpacidad switch
        {
            1 => 0.25f,
            2 => 0.55f,
            3 => 0.80f,
            _ => -1f
        };
        AplicarEnAmbito(s => s.EstablecerOpacidad(valor));
    }

    public void LanzarPulsoPrueba()
    {
        AplicarEnAmbito(s => s.LanzarPulso(new Color(0.2f, 0.95f, 1f, 1f), 1f));
    }

    public void LimpiarPinturas()
    {
        for (int i = 0; i < _superficies.Count; i++)
            _superficies[i].LimpiarPintura();
        OnMeshesActualizadas?.Invoke();
    }

    public void RestaurarSala()
    {
        _modoVisualGlobal = ModoVisualMeshMR.Oclusion;
        _modoFisicoGlobal = ModoFisicoMeshMR.Normal;
        _nivelOpacidad = 0;
        _seleccionadaManual = null;

        for (int i = 0; i < _superficies.Count; i++)
            _superficies[i].RestaurarOriginal();

        OnMeshesActualizadas?.Invoke();
    }

    public async void ReescanearSala()
    {
        if (_reescaneando || !MRUK.Instance) return;

        _reescaneando = true;
        OnMeshesActualizadas?.Invoke();

        try
        {
#if !UNITY_EDITOR
            // Espera exactamente lo que tarde el usuario dentro del Space Setup de Quest 3 (sin límite de tiempo)
            await OVRScene.RequestSpaceSetup();
            if (!this || !Application.isPlaying) return;

            while (!OVRManager.hasInputFocus && Application.isPlaying)
                await Task.Yield();

            // Margen para que Horizon OS termine de guardar las nuevas anclas/mallas
            await Task.Delay(500);
            if (!this || !Application.isPlaying || !MRUK.Instance) return;
#endif

            _modoVisualGlobal = ModoVisualMeshMR.Oclusion;
            _modoFisicoGlobal = ModoFisicoMeshMR.Normal;
            _nivelOpacidad = 0;
            _apuntada = null;
            _seleccionadaManual = null;
            _superficies.Clear();
            _porCollider.Clear();

            if (espacio)
                espacio.PrepararReescaneo();

            MRUK.Instance.ClearScene();

#if !UNITY_EDITOR
            await MRUK.Instance.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: false, removeMissingRooms: true);
#else
            GameObject prefabSala = null;
            if (MRUK.Instance.SceneSettings.RoomPrefabs != null)
            {
                foreach (var p in MRUK.Instance.SceneSettings.RoomPrefabs)
                {
                    if (p) { prefabSala = p; break; }
                }
            }

            if (prefabSala)
                MRUK.Instance.LoadSceneFromPrefab(prefabSala);
            else
                await MRUK.Instance.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: false, removeMissingRooms: true);
#endif

            if (!this || !Application.isPlaying || !MRUK.Instance) return;

            float timeoutSala = 6.0f;
            while (timeoutSala > 0f && Application.isPlaying &&
                   MRUK.Instance.GetCurrentRoom() == null && MRUK.Instance.Rooms.Count == 0)
            {
                timeoutSala -= Time.unscaledDeltaTime;
                await Task.Yield();
            }

            // Espera un par de frames para que EffectMesh y RoomColliders terminen de generar mallas y colliders
            await Task.Yield();
            await Task.Yield();
            if (!this || !Application.isPlaying) return;

            RefrescarSuperficies();

            if (!cargador) cargador = FindFirstObjectByType<CargadorNiveles>();
            if (cargador) cargador.RecolocarHoyo();

            OnReescaneoCompletado?.Invoke();
        }
        finally
        {
            _reescaneando = false;
            if (this && Application.isPlaying)
                OnMeshesActualizadas?.Invoke();
        }
    }

    public string EtiquetaOpacidadActual()
    {
        return _nivelOpacidad switch
        {
            1 => "25%",
            2 => "55%",
            3 => "80%",
            _ => "Auto"
        };
    }

    public List<SuperficieEscaneadaMR> ObtenerSuperficiesPorEtiqueta(MRUKAnchor.SceneLabels etiquetas)
    {
        var resultado = new List<SuperficieEscaneadaMR>();
        for (int i = 0; i < _superficies.Count; i++)
        {
            if (_superficies[i] && _superficies[i].Tiene(etiquetas))
                resultado.Add(_superficies[i]);
        }
        return resultado;
    }

    void AplicarEnAmbito(Action<SuperficieEscaneadaMR> accion)
    {
        if (_superficies.Count == 0)
            RefrescarSuperficies();

        if (_ambito == AmbitoEdicionMR.Apuntada)
        {
            var objetivo = Seleccionada;
            if (objetivo) accion(objetivo);
            OnMeshesActualizadas?.Invoke();
            return;
        }

        for (int i = 0; i < _superficies.Count; i++)
        {
            var s = _superficies[i];
            if (!s || !PerteneceAAmbito(s, _ambito)) continue;
            accion(s);
        }

        OnMeshesActualizadas?.Invoke();
    }

    static bool PerteneceAAmbito(SuperficieEscaneadaMR sup, AmbitoEdicionMR ambito)
    {
        return ambito switch
        {
            AmbitoEdicionMR.Todo => true,
            AmbitoEdicionMR.Suelo => sup.Tiene(MRUKAnchor.SceneLabels.FLOOR),
            AmbitoEdicionMR.Paredes => sup.Tiene(MRUKAnchor.SceneLabels.WALL_FACE |
                                                 MRUKAnchor.SceneLabels.INNER_WALL_FACE |
                                                 MRUKAnchor.SceneLabels.CEILING),
            AmbitoEdicionMR.Muebles => sup.Tiene(MRUKAnchor.SceneLabels.TABLE |
                                                 MRUKAnchor.SceneLabels.COUCH |
                                                 MRUKAnchor.SceneLabels.BED |
                                                 MRUKAnchor.SceneLabels.STORAGE |
                                                 MRUKAnchor.SceneLabels.OTHER),
            _ => false
        };
    }
}
