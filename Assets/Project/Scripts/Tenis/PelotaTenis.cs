using System;
using UnityEngine;

public class PelotaTenis : MonoBehaviour
{
    public Rigidbody Cuerpo { get; private set; }
    public bool Golpeada { get; private set; }

    float _proximaPermitida;
    float _expira;

    public event Action<PelotaTenis> OnExpirada;

    public void Inicializar(Rigidbody rb, float vidaSegundos)
    {
        Cuerpo = rb;
        Golpeada = false;
        _proximaPermitida = 0f;
        _expira = Time.time + vidaSegundos;
    }

    public bool PuedeSerGolpeada()
    {
        return Time.time >= _proximaPermitida;
    }

    public void MarcarGolpeada(float enfriamiento = 0.22f)
    {
        Golpeada = true;
        _proximaPermitida = Time.time + enfriamiento;
    }

    void Update()
    {
        if (Time.time >= _expira)
            OnExpirada?.Invoke(this);
    }
}
