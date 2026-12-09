using Oculus.Interaction.Input;
using UnityEngine;

public class ControladorGuantesCombate : MonoBehaviour
{
    public GameObject guantePrefab;

    GuanteBoxeo _guanteIzq;
    GuanteBoxeo _guanteDer;

    IHand _manoIzq;
    IHand _manoDer;
    Transform _anchorIzq;
    Transform _anchorDer;

    float _proximaBusquedaManos;

    void OnDestroy()
    {
        if (_guanteIzq) Destroy(_guanteIzq.gameObject);
        if (_guanteDer) Destroy(_guanteDer.gameObject);
    }

    public void ActivarPara(MonoBehaviour objetivo, GameObject prefabOpcional, bool visible)
    {
        if (!guantePrefab && prefabOpcional)
            guantePrefab = prefabOpcional;

        BuscarManosYAnchors(force: true);
        AsegurarGuantes(objetivo);

        if (_guanteIzq)
        {
            _guanteIzq.ActualizarReferencias(_manoIzq, _anchorIzq, objetivo);
            _guanteIzq.gameObject.SetActive(true);
            _guanteIzq.EstablecerVisible(visible);
        }

        if (_guanteDer)
        {
            _guanteDer.ActualizarReferencias(_manoDer, _anchorDer, objetivo);
            _guanteDer.gameObject.SetActive(true);
            _guanteDer.EstablecerVisible(visible);
        }
    }

    public void EstablecerVisible(bool activo, bool visible)
    {
        if (_guanteIzq)
        {
            _guanteIzq.gameObject.SetActive(activo);
            _guanteIzq.EstablecerVisible(activo && visible);
        }
        if (_guanteDer)
        {
            _guanteDer.gameObject.SetActive(activo);
            _guanteDer.EstablecerVisible(activo && visible);
        }
    }

    public void Desactivar()
    {
        if (_guanteIzq)
        {
            _guanteIzq.EstablecerVisible(false);
            _guanteIzq.gameObject.SetActive(false);
        }
        if (_guanteDer)
        {
            _guanteDer.EstablecerVisible(false);
            _guanteDer.gameObject.SetActive(false);
        }
    }

    public void ActualizarManosSiFaltan(MonoBehaviour objetivo)
    {
        bool faltaPose = (_guanteIzq && !_guanteIzq.TienePose) || (_guanteDer && !_guanteDer.TienePose);
        if ((_manoIzq == null || _manoDer == null || faltaPose) && Time.time >= _proximaBusquedaManos)
        {
            _proximaBusquedaManos = Time.time + 0.4f;
            BuscarManosYAnchors(force: faltaPose);
            if (_guanteIzq) _guanteIzq.ActualizarReferencias(_manoIzq, _anchorIzq, objetivo);
            if (_guanteDer) _guanteDer.ActualizarReferencias(_manoDer, _anchorDer, objetivo);
        }
    }

    public void Recalibrar()
    {
        _manoIzq = null;
        _manoDer = null;
        _anchorIzq = null;
        _anchorDer = null;
        BuscarManosYAnchors(force: true);
        if (_guanteIzq)
        {
            _guanteIzq.Configurar(Handedness.Left, _manoIzq, _anchorIzq);
            _guanteIzq.Recalibrar();
        }
        if (_guanteDer)
        {
            _guanteDer.Configurar(Handedness.Right, _manoDer, _anchorDer);
            _guanteDer.Recalibrar();
        }
    }

    void AsegurarGuantes(MonoBehaviour objetivo)
    {
        if (!_guanteIzq)
            _guanteIzq = CrearGuante("GuanteCombateIzquierdo", Handedness.Left, _manoIzq, _anchorIzq, objetivo);

        if (!_guanteDer)
            _guanteDer = CrearGuante("GuanteCombateDerecho", Handedness.Right, _manoDer, _anchorDer, objetivo);
    }

    GuanteBoxeo CrearGuante(string nombre, Handedness lado, IHand mano, Transform anchor, MonoBehaviour objetivo)
    {
        if (!guantePrefab)
        {
            Debug.LogWarning("[ControladorGuantesCombate] Falta guantePrefab. Ejecuta 'Proyecto MR / Generar y Actualizar Prefabs'.", this);
            return null;
        }

        GameObject go = Instantiate(guantePrefab);
        go.name = nombre;

        var guante = go.GetComponent<GuanteBoxeo>();
        if (!guante) guante = go.AddComponent<GuanteBoxeo>();
        guante.Configurar(lado, mano, anchor, objetivo);
        return guante;
    }

    void BuscarManosYAnchors(bool force)
    {
        if (force || _manoIzq == null || _manoDer == null)
        {
            var manos = FindObjectsByType<Oculus.Interaction.Input.Hand>(FindObjectsSortMode.None);
            IHand mejorIzq = null;
            IHand mejorDer = null;
            for (int i = 0; i < manos.Length; i++)
            {
                var m = manos[i];
                if (!m || !m.gameObject.activeInHierarchy || m is SyntheticHand) continue;
                bool usable = m.IsConnected && (m.IsTrackedDataValid || m.GetJointPose(HandJointId.HandWristRoot, out _));
                if (m.Handedness == Handedness.Left)
                {
                    if (mejorIzq == null || (!(mejorIzq.IsConnected && mejorIzq.IsTrackedDataValid) && usable))
                        mejorIzq = m;
                }
                else if (m.Handedness == Handedness.Right)
                {
                    if (mejorDer == null || (!(mejorDer.IsConnected && mejorDer.IsTrackedDataValid) && usable))
                        mejorDer = m;
                }
            }
            if (mejorIzq != null) _manoIzq = mejorIzq;
            if (mejorDer != null) _manoDer = mejorDer;
        }

        if (!_anchorIzq || force)
        {
            var izq = GameObject.Find("LeftHandAnchor");
            if (izq) _anchorIzq = izq.transform;
        }
        if (!_anchorDer || force)
        {
            var der = GameObject.Find("RightHandAnchor");
            if (der) _anchorDer = der.transform;
        }
    }
}
