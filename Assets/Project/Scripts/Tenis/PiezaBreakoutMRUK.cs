using System;
using UnityEngine;

/// <summary>
/// Celda individual rompible perteneciente a una pared o techo segmentado de EffectMesh.
/// Mientras está intacta usa OclusionPassthrough + PintadoMRUK (sin alterar el passthrough real).
/// Al impactar una PelotaTenis golpeada, desactiva su oclusión y collider revelando el escenario virtual trasero.
/// </summary>
public class PiezaBreakoutMRUK : MonoBehaviour
{
    MeshRenderer _renderer;
    BoxCollider _collider;
    bool _rota;
    bool _esTecho;
    Vector3 _centroMundo;
    Vector3 _normalHaciaSala;
    float _radioCelda;

    public bool EstaRota => _rota;
    public bool EsTecho => _esTecho;
    public Vector3 CentroMundo => _centroMundo;
    public Vector3 NormalHaciaSala => _normalHaciaSala;
    public float RadioCelda => _radioCelda;

    public event Action<PiezaBreakoutMRUK, Vector3> OnPiezaRota;

    public void Inicializar(
        MeshRenderer meshRenderer,
        BoxCollider boxCollider,
        bool esTecho,
        Vector3 centroMundo,
        Vector3 normalHaciaSala,
        float radioCelda)
    {
        _renderer = meshRenderer;
        _collider = boxCollider;
        _esTecho = esTecho;
        _centroMundo = centroMundo;
        _normalHaciaSala = normalHaciaSala;
        _radioCelda = radioCelda;
        _rota = false;
    }

    public void Restaurar()
    {
        _rota = false;
        if (_renderer) _renderer.enabled = true;
        if (_collider) _collider.enabled = true;
    }

    public void RomperManual(Vector3 puntoImpacto)
    {
        if (_rota) return;
        Romper(puntoImpacto);
    }

    void OnCollisionEnter(Collision colision)
    {
        if (_rota) return;

        var pelota = colision.collider.GetComponentInParent<PelotaTenis>();
        if (!pelota || !pelota.Golpeada) return;

        Vector3 punto = colision.contactCount > 0 ? colision.GetContact(0).point : _centroMundo;
        Romper(punto);
    }

    void Romper(Vector3 puntoImpacto)
    {
        _rota = true;
        if (_renderer) _renderer.enabled = false;
        if (_collider) _collider.enabled = false;

        if (AudioJuego.Instancia)
            AudioJuego.Instancia.ReproducirRoturaPieza(puntoImpacto);

        OnPiezaRota?.Invoke(this, puntoImpacto);
    }
}
