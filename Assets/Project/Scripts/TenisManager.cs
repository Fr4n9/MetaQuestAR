using System;
using System.Collections;
using Meta.XR.MRUtilityKit;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.InputSystem;

public class TenisManager : MonoBehaviour
{
    public enum CadenciaTenis
    {
        Lenta,
        Normal,
        Rapida
    }

    [Header("Referencias")]
    public PlaySpace espacio;
    public Partida partida;
    public ControladorMeshesMR controladorMeshes;
    public GameObject raquetaPrefab;

    [Header("Colocación MR")]
    public float distanciaIdealLanzador = 2.5f;
    public float distanciaMinLanzador = 1.4f;
    public float distanciaMaxLanzador = 3.6f;

    static readonly Color[] PaletaPintura =
    {
        new Color(0.14f, 0.90f, 1.00f, 1f),
        new Color(0.24f, 0.96f, 0.44f, 1f),
        new Color(0.74f, 0.34f, 1.00f, 1f),
        new Color(1.00f, 0.78f, 0.16f, 1f),
        new Color(1.00f, 0.28f, 0.68f, 1f),
        new Color(1.00f, 0.48f, 0.16f, 1f)
    };

    GameObject _raquetaInstancia;
    GolpeRaqueta _golpeRaqueta;
    Grabbable _agarreRaqueta;
    LanzapelotasTenis _lanzador;

    bool _activo;
    bool _enPausa;
    bool _limpiandoRonda;
    CadenciaTenis _cadencia = CadenciaTenis.Normal;
    int _lanzadas;
    int _golpeadas;
    int _rachaActual;
    int _mejorRacha;
    float _ultimaVelocidadGolpe;

    int _paredesPintadas;
    int _totalParedesObjetivo;
    int _comboParedes;
    int _mejorComboParedes;
    int _puntosPintura;
    int _indiceColor;
    string _mensajePintura = "";

    bool _raquetaEquipada;
    Handedness _manoEquipada = Handedness.Right;
    IHand _handIzquierda;
    IHand _handDerecha;
    Transform _anchorIzquierdo;
    Transform _anchorDerecho;
    float _proximaBusquedaManos;

    public bool Activo => _activo;
    public bool RaquetaEquipada => _raquetaEquipada;
    public Handedness ManoEquipada => _manoEquipada;
    public CadenciaTenis Cadencia => _cadencia;
    public int Lanzadas => _lanzadas;
    public int Golpeadas => _golpeadas;
    public int RachaActual => _rachaActual;
    public int MejorRacha => _mejorRacha;
    public float UltimaVelocidadGolpe => _ultimaVelocidadGolpe;
    public int ParedesPintadas => _paredesPintadas;
    public int TotalParedesObjetivo => _totalParedesObjetivo;
    public int ComboParedes => _comboParedes;
    public int MejorComboParedes => _mejorComboParedes;
    public int PuntosPintura => _puntosPintura;
    public string MensajePintura => _mensajePintura;
    public Grabbable AgarreRaqueta => _agarreRaqueta;

    public event Action OnEstadoTenisCambiado;

    void Awake()
    {
        if (!espacio) espacio = GetComponent<PlaySpace>();
        if (!espacio) espacio = FindFirstObjectByType<PlaySpace>();
        if (!controladorMeshes) controladorMeshes = GetComponent<ControladorMeshesMR>();
        if (!controladorMeshes) controladorMeshes = FindFirstObjectByType<ControladorMeshesMR>();
        if (!partida && espacio) partida = espacio.partida;
        if (!partida) partida = FindFirstObjectByType<Partida>();
        if (controladorMeshes) controladorMeshes.OnReescaneoCompletado += AlReescanearSala;
    }

    void OnDestroy()
    {
        if (controladorMeshes) controladorMeshes.OnReescaneoCompletado -= AlReescanearSala;
        if (_golpeRaqueta) _golpeRaqueta.OnPelotaGolpeada -= AlGolpearPelota;
        if (_lanzador)
        {
            _lanzador.OnPelotaLanzada -= AlLanzarPelota;
            _lanzador.OnPelotaPerdida -= AlPerderPelota;
            _lanzador.OnPelotaImpactoCollider -= AlImpactarSuperficie;
        }
        if (_raquetaInstancia) Destroy(_raquetaInstancia);
        if (_lanzador) Destroy(_lanzador.gameObject);
    }

    public void Activar()
    {
        StopAllCoroutines();
        _limpiandoRonda = false;
        _activo = true;
        _raquetaEquipada = false;
        BuscarManosYAnchors();
        AsegurarObjetos();
        ReiniciarEstadisticas();
        LimpiarPinturasSala();
        ActualizarTotalParedesObjetivo();
        ColocarLanzador();
        ColocarRaquetaCerca(forzar: true);

        if (_raquetaInstancia) _raquetaInstancia.SetActive(!_enPausa);
        if (_lanzador)
        {
            _lanzador.gameObject.SetActive(true);
            AplicarCadencia();
            _lanzador.Configurar(espacio ? espacio.cabeza : null, !_enPausa);
        }

        _mensajePintura = "Mantén PUÑO CERRADO para equipar la pala de tenis";
        OnEstadoTenisCambiado?.Invoke();
    }

    public void Desactivar()
    {
        StopAllCoroutines();
        _limpiandoRonda = false;
        _activo = false;
        _raquetaEquipada = false;
        LimpiarPinturasSala();

        if (_lanzador)
        {
            _lanzador.EstablecerActivo(false);
            _lanzador.LimpiarPelotas();
            _lanzador.gameObject.SetActive(false);
        }
        if (_raquetaInstancia)
            _raquetaInstancia.SetActive(false);

        OnEstadoTenisCambiado?.Invoke();
    }

    public void EstablecerPausa(bool pausado)
    {
        _enPausa = pausado;
        if (_lanzador && _activo)
            _lanzador.EstablecerActivo(!_enPausa);
        if (_raquetaInstancia && _activo)
            _raquetaInstancia.SetActive(!_enPausa);
        OnEstadoTenisCambiado?.Invoke();
    }

    public void Reiniciar()
    {
        if (!_activo) return;
        StopAllCoroutines();
        _limpiandoRonda = false;
        _raquetaEquipada = false;
        if (_lanzador) _lanzador.LimpiarPelotas();
        ReiniciarEstadisticas();
        LimpiarPinturasSala();
        ActualizarTotalParedesObjetivo();
        ColocarLanzador();
        ColocarRaquetaCerca(forzar: true);
        if (_raquetaInstancia) _raquetaInstancia.SetActive(!_enPausa);
        if (_lanzador) _lanzador.EstablecerActivo(!_enPausa);
        _mensajePintura = "Tenis reiniciado · Puño cerrado para coger la pala";
        OnEstadoTenisCambiado?.Invoke();
    }

    public void EquiparRaqueta(Handedness mano)
    {
        _raquetaEquipada = true;
        _manoEquipada = mano;
        BuscarManosYAnchors();
        ActualizarPoseRaquetaEquipada();
        if (_raquetaInstancia) _raquetaInstancia.SetActive(_activo && !_enPausa);
        _mensajePintura = $"Pala equipada ({(mano == Handedness.Left ? "Izquierda" : "Derecha")}) · 2 dedos (✌️) para soltar";
        OnEstadoTenisCambiado?.Invoke();
    }

    public void DesequiparRaqueta()
    {
        _raquetaEquipada = false;
        ColocarRaquetaCerca(forzar: true);
        if (_raquetaInstancia) _raquetaInstancia.SetActive(_activo && !_enPausa);
        _mensajePintura = "Pala guardada · Puño cerrado para volver a cogerla";
        OnEstadoTenisCambiado?.Invoke();
    }

    public void RecolocarDelanteJugador()
    {
        if (!_activo) return;
        ColocarLanzador();
        ColocarRaquetaCerca(forzar: false);
        OnEstadoTenisCambiado?.Invoke();
    }

    public void SiguienteCadencia()
    {
        _cadencia = (CadenciaTenis)(((int)_cadencia + 1) % 3);
        AplicarCadencia();
        OnEstadoTenisCambiado?.Invoke();
    }

    void AplicarCadencia()
    {
        if (!_lanzador) return;
        _lanzador.intervaloDisparo = _cadencia switch
        {
            CadenciaTenis.Lenta => 3.2f,
            CadenciaTenis.Rapida => 1.5f,
            _ => 2.3f
        };
    }

    void ReiniciarEstadisticas()
    {
        _lanzadas = 0;
        _golpeadas = 0;
        _rachaActual = 0;
        _ultimaVelocidadGolpe = 0f;
        _paredesPintadas = 0;
        _comboParedes = 0;
        _puntosPintura = 0;
        _indiceColor = 0;
        _mensajePintura = "";
    }

    void AsegurarObjetos()
    {
        if (!_raquetaInstancia && raquetaPrefab)
        {
            _raquetaInstancia = Instantiate(raquetaPrefab);
            _raquetaInstancia.name = "RaquetaTenis";
            _agarreRaqueta = _raquetaInstancia.GetComponent<Grabbable>();
            if (_agarreRaqueta) _agarreRaqueta.enabled = false;

            foreach (var hg in _raquetaInstancia.GetComponentsInChildren<HandGrabInteractable>(true))
                hg.enabled = false;
            foreach (var gi in _raquetaInstancia.GetComponentsInChildren<GrabInteractable>(true))
                gi.enabled = false;

            _golpeRaqueta = _raquetaInstancia.GetComponentInChildren<GolpeRaqueta>(true);
            if (_golpeRaqueta) _golpeRaqueta.OnPelotaGolpeada += AlGolpearPelota;
        }

        if (!_lanzador)
        {
            var go = new GameObject("LanzapelotasTenis");
            _lanzador = go.AddComponent<LanzapelotasTenis>();
            _lanzador.OnPelotaLanzada += AlLanzarPelota;
            _lanzador.OnPelotaPerdida += AlPerderPelota;
            _lanzador.OnPelotaImpactoCollider += AlImpactarSuperficie;
        }
    }

    void ColocarLanzador()
    {
        if (!_lanzador || !espacio || !espacio.cabeza) return;

        if (espacio.GetPoseDelanteJugador(distanciaIdealLanzador, distanciaMinLanzador, distanciaMaxLanzador,
            new Vector3(0.45f, 0.8f, 0.45f), out Pose pose))
        {
            _lanzador.transform.SetPositionAndRotation(pose.position, pose.rotation);
            return;
        }

        Vector3 frente = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 pos = espacio.cabeza.position + frente * 2.0f;
        pos.y = espacio.cabeza.position.y - 1.4f;
        _lanzador.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-frente, Vector3.up));
    }

    void ColocarRaquetaCerca(bool forzar)
    {
        if (!_raquetaInstancia || !espacio || !espacio.cabeza) return;

        if (!forzar)
        {
            if (_agarreRaqueta && _agarreRaqueta.SelectingPointsCount > 0) return;
            Vector3 delta = _raquetaInstancia.transform.position - espacio.cabeza.position;
            delta.y = 0f;
            if (delta.magnitude <= 1.5f) return;
        }

        Transform cam = espacio.cabeza;
        Vector3 frente = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        Vector3 derecha = Vector3.Cross(Vector3.up, frente).normalized;

        Vector3 destino = cam.position + frente * 0.42f + derecha * 0.28f + Vector3.up * -0.35f;
        _raquetaInstancia.transform.SetPositionAndRotation(destino, Quaternion.LookRotation(frente, Vector3.up));
    }

    void AlLanzarPelota()
    {
        _lanzadas++;
        OnEstadoTenisCambiado?.Invoke();
    }

    void AlGolpearPelota(float velocidad)
    {
        _golpeadas++;
        _rachaActual++;
        if (_rachaActual > _mejorRacha) _mejorRacha = _rachaActual;
        _ultimaVelocidadGolpe = velocidad;
        OnEstadoTenisCambiado?.Invoke();
    }

    void AlPerderPelota()
    {
        _rachaActual = 0;
        OnEstadoTenisCambiado?.Invoke();
    }

    void AlReescanearSala()
    {
        if (!_activo) return;
        LimpiarPinturasSala();
        ActualizarTotalParedesObjetivo();
        _mensajePintura = "Sala reescaneada · Paredes actualizadas";
        OnEstadoTenisCambiado?.Invoke();
    }

    void LimpiarPinturasSala()
    {
        _paredesPintadas = 0;
        if (controladorMeshes)
            controladorMeshes.LimpiarPinturas();
    }

    void ActualizarTotalParedesObjetivo()
    {
        if (!controladorMeshes)
        {
            _totalParedesObjetivo = 0;
            return;
        }

        if (controladorMeshes.Superficies.Count == 0)
            controladorMeshes.RefrescarSuperficies();

        int cuenta = 0;
        var lista = controladorMeshes.Superficies;
        for (int i = 0; i < lista.Count; i++)
        {
            if (EsSuperficiePintable(lista[i]))
                cuenta++;
        }
        _totalParedesObjetivo = cuenta;
    }

    static bool EsSuperficiePintable(SuperficieEscaneadaMR sup)
    {
        return sup && !sup.Tiene(MRUKAnchor.SceneLabels.FLOOR);
    }

    void AlImpactarSuperficie(PelotaTenis pelota, Collider col, Vector3 punto)
    {
        if (!_activo || _limpiandoRonda || !pelota || !controladorMeshes) return;

        var sup = controladorMeshes.ObtenerSuperficieDeCollider(col);
        if (!EsSuperficiePintable(sup)) return;
        if (!pelota.PuedeContarImpacto(col)) return;

        if (!sup.EstaPintada)
        {
            Color color = PaletaPintura[_indiceColor % PaletaPintura.Length];
            _indiceColor++;

            sup.PintarSuperficie(color, 1f);
            _paredesPintadas++;
            _comboParedes++;
            if (_comboParedes > _mejorComboParedes)
                _mejorComboParedes = _comboParedes;

            int puntos = 10 * _comboParedes;
            _puntosPintura += puntos;

            if (AudioJuego.Instancia)
                AudioJuego.Instancia.ReproducirPintarSuperficie(punto, _comboParedes);

            _mensajePintura = $"¡{NombreCortoSuperficie(sup)} pintada! Combo x{_comboParedes} (+{puntos})";

            if (_totalParedesObjetivo > 0 && _paredesPintadas >= _totalParedesObjetivo)
            {
                _puntosPintura += 50;
                _mensajePintura = "¡SALA COMPLETA! +50 bonus · Nueva ronda de paredes";
                if (AudioJuego.Instancia)
                    AudioJuego.Instancia.ReproducirVictoria();
                StartCoroutine(ReiniciarParedesTrasPausaCoroutine(1.6f));
            }
        }
        else
        {
            sup.LanzarPulso(new Color(1f, 0.20f, 0.14f, 1f), 1f);
            if (AudioJuego.Instancia)
                AudioJuego.Instancia.ReproducirSuperficieRepetida(punto);

            _comboParedes = 0;
            _mensajePintura = $"¡{NombreCortoSuperficie(sup)} ya estaba pintada! Combo perdido";
        }

        OnEstadoTenisCambiado?.Invoke();
    }

    IEnumerator ReiniciarParedesTrasPausaCoroutine(float pausa)
    {
        _limpiandoRonda = true;
        float restante = pausa;
        while (restante > 0f)
        {
            if (!_enPausa)
                restante -= Time.deltaTime;
            yield return null;
        }

        _limpiandoRonda = false;
        if (_activo)
        {
            LimpiarPinturasSala();
            ActualizarTotalParedesObjetivo();
            _mensajePintura = "Paredes reiniciadas · ¡Sigue el combo!";
            OnEstadoTenisCambiado?.Invoke();
        }
    }

    static string NombreCortoSuperficie(SuperficieEscaneadaMR sup)
    {
        if (!sup) return "Superficie";
        if (sup.Tiene(MRUKAnchor.SceneLabels.WALL_FACE | MRUKAnchor.SceneLabels.INNER_WALL_FACE))
            return "Pared";
        if (sup.Tiene(MRUKAnchor.SceneLabels.CEILING))
            return "Techo";
        if (sup.Tiene(MRUKAnchor.SceneLabels.TABLE))
            return "Mesa";
        if (sup.Tiene(MRUKAnchor.SceneLabels.COUCH))
            return "Sofá";
        return "Mueble";
    }

    void BuscarManosYAnchors()
    {
        var manos = FindObjectsByType<Oculus.Interaction.Input.Hand>(FindObjectsSortMode.None);
        for (int i = 0; i < manos.Length; i++)
        {
            var m = manos[i];
            if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
            if (m.Handedness == Handedness.Left) _handIzquierda = m;
            else if (m.Handedness == Handedness.Right) _handDerecha = m;
        }

        if (!_anchorIzquierdo)
        {
            var izq = GameObject.Find("LeftHandAnchor");
            if (izq) _anchorIzquierdo = izq.transform;
        }
        if (!_anchorDerecho)
        {
            var der = GameObject.Find("RightHandAnchor");
            if (der) _anchorDerecho = der.transform;
        }
    }

    void ActualizarPoseRaquetaEquipada()
    {
        if (!_raquetaInstancia) return;

        IHand hand = _manoEquipada == Handedness.Left ? _handIzquierda : _handDerecha;
        if (hand != null && hand.IsConnected && hand.IsTrackedDataValid &&
            hand.GetJointPose(HandJointId.HandWristRoot, out Pose wrist) &&
            hand.GetJointPose(HandJointId.HandMiddle1, out Pose middle1) &&
            hand.GetJointPose(HandJointId.HandIndex1, out Pose index1) &&
            hand.GetJointPose(HandJointId.HandPinky1, out Pose pinky1))
        {
            Vector3 palmaArriba = (middle1.position - wrist.position).normalized;
            Vector3 palmaLateral = (index1.position - pinky1.position).normalized;
            Vector3 normalPalma = Vector3.Cross(palmaArriba, palmaLateral);
            if (_manoEquipada == Handedness.Right)
                normalPalma = -normalPalma;

            Vector3 upRaqueta = Vector3.Lerp(palmaLateral, palmaArriba, 0.28f).normalized;
            if (upRaqueta.sqrMagnitude < 0.001f) upRaqueta = palmaArriba;

            Vector3 forwardRaqueta = Vector3.ProjectOnPlane(normalPalma, upRaqueta);
            if (forwardRaqueta.sqrMagnitude < 0.001f) forwardRaqueta = normalPalma;
            forwardRaqueta.Normalize();

            Vector3 gripPos = Vector3.Lerp(wrist.position, middle1.position, 0.58f) - upRaqueta * 0.11f;
            _raquetaInstancia.transform.SetPositionAndRotation(gripPos, Quaternion.LookRotation(forwardRaqueta, upRaqueta));
            return;
        }

        Transform anchor = _manoEquipada == Handedness.Left ? _anchorIzquierdo : _anchorDerecho;
        if (anchor)
        {
            Quaternion rotBase = anchor.rotation * Quaternion.Euler(55f, 0f, 0f);
            Vector3 up = rotBase * Vector3.up;
            _raquetaInstancia.transform.SetPositionAndRotation(anchor.position - up * 0.11f, rotBase);
        }
    }

    void Update()
    {
        if (!_activo) return;

        if ((_handIzquierda == null || _handDerecha == null) && Time.time >= _proximaBusquedaManos)
        {
            _proximaBusquedaManos = Time.time + 0.5f;
            BuscarManosYAnchors();
        }

        if (_raquetaEquipada && !_enPausa)
            ActualizarPoseRaquetaEquipada();

#if UNITY_EDITOR
        if (_enPausa) return;
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.tKey.wasPressedThisFrame && _lanzador)
            _lanzador.LanzarPelota();
        else if (kb.eKey.wasPressedThisFrame)
        {
            if (_raquetaEquipada) DesequiparRaqueta();
            else EquiparRaqueta(Handedness.Right);
        }
        else if (kb.rKey.wasPressedThisFrame)
            RecolocarDelanteJugador();
        else if (kb.spaceKey.wasPressedThisFrame)
            GolpearPelotaCercanaEditor();
#endif
    }

#if UNITY_EDITOR
    void GolpearPelotaCercanaEditor()
    {
        if (!_lanzador || !espacio || !espacio.cabeza) return;
        PelotaTenis masCercana = null;
        float mejorDist = 1.6f;

        foreach (var p in _lanzador.PelotasActivas)
        {
            if (!p || !p.PuedeSerGolpeada()) continue;
            float d = Vector3.Distance(p.transform.position, espacio.cabeza.position);
            if (d < mejorDist)
            {
                mejorDist = d;
                masCercana = p;
            }
        }

        if (!masCercana || !masCercana.Cuerpo) return;

        Vector3 dir = Vector3.ProjectOnPlane(espacio.cabeza.forward, Vector3.up);
        if (dir.sqrMagnitude < 0.01f)
            dir = (_lanzador.transform.position + Vector3.up * 0.7f - masCercana.transform.position);
        dir.Normalize();

        Vector3 vel = dir * 7.2f + Vector3.up * 1.4f;
        masCercana.Cuerpo.linearVelocity = vel;
        masCercana.MarcarGolpeada();
        AlGolpearPelota(vel.magnitude);
    }
#endif
}
