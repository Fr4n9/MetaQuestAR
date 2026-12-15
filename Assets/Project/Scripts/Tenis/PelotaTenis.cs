using System;
using UnityEngine;

/// <summary>
/// Comportamiento físico y ciclo de vida de cada pelota de Tenis (control de golpeo,
/// conteo de botes y caducidad automática).
/// </summary>
public class PelotaTenis : MonoBehaviour
{
    public int maxBotes = 4;

    public Rigidbody Cuerpo { get; private set; }
    public bool Golpeada { get; private set; }
    public int BotesActuales => _botes;

    float _proximaPermitida;
    float _expira;
    float _proximoBoteContable;
    int _botes;
    bool _expirada;

    public event Action<PelotaTenis> OnExpirada;

    public void Inicializar(Rigidbody rb, float vidaSegundos, int maxBotesPermitidos = 4)
    {
        Cuerpo = rb;
        Golpeada = false;
        maxBotes = Mathf.Max(1, maxBotesPermitidos);
        _botes = 0;
        _expirada = false;
        _proximaPermitida = 0f;
        _proximoBoteContable = Time.time + 0.06f;
        _expira = Time.time + vidaSegundos;
    }

    public bool PuedeSerGolpeada()
    {
        return !_expirada && Time.time >= _proximaPermitida;
    }

    public void MarcarGolpeada(float enfriamiento = 0.22f)
    {
        Golpeada = true;
        _botes = 0;
        _proximaPermitida = Time.time + enfriamiento;
        _proximoBoteContable = Time.time + 0.04f;
        _expira = Mathf.Max(_expira, Time.time + 10f);
    }

    void OnCollisionEnter(Collision colision)
    {
        if (_expirada || Time.time < _proximoBoteContable) return;

        var otro = colision.collider;
        if (!otro) return;
        if (otro.GetComponentInParent<GolpeRaqueta>() != null) return;
        if (otro.GetComponentInParent<RaquetaMano>() != null) return;
        if (otro.GetComponentInParent<LanzapelotasTenis>() != null) return;
        if (otro.GetComponentInParent<PelotaTenis>() != null) return;
        if (otro.GetComponentInParent<DianaTenis>() != null) return;
        if (otro.GetComponentInParent<DianaDoradaTenis>() != null) return;

        _proximoBoteContable = Time.time + 0.05f;
        _botes++;

        // Puede botar hasta maxBotes veces (4); en el siguiente bote (5.º) desaparece
        if (_botes > maxBotes)
            Expirar();
    }

    void Update()
    {
        if (!_expirada && Time.time >= _expira)
            Expirar();
    }

    void Expirar()
    {
        if (_expirada) return;
        _expirada = true;
        OnExpirada?.Invoke(this);
    }
}
