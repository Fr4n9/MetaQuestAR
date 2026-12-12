using System;
using UnityEngine;

/// <summary>Orientación de una pieza respecto a la dirección del camino.</summary>
public enum Colocacion
{
    ALoLargo,
    DeTraves
}

/// <summary>Posición lateral de una pieza respecto al camino principal.</summary>
public enum Sitio
{
    EnElCamino,
    Izquierda,
    Derecha
}

/// <summary>Definición de un nivel de minigolf y las piezas que se colocan en la sala.</summary>
[CreateAssetMenu(fileName = "Nivel", menuName = "Minigolf/Nivel")]
public class NivelMinigolf : ScriptableObject
{
    [Header("Configuración del nivel")]
    public int numero = 1;
    public float distanciaMinima = 2f;
    public bool recolocarHoyo;

    [Header("Obstáculos y piezas")]
    public PiezaNivel[] piezas;
}

/// <summary>Configuración de una pieza individual y su alternativa si no cabe en el espacio disponible.</summary>
[Serializable]
public class PiezaNivel
{
    [Header("Pieza principal")]
    public GameObject prefab;
    public Vector3 tamano = new Vector3(1f, 0.2f, 1f);

    [Header("Alternativa si no hay espacio")]
    public Vector3 tamanoRecambio = new Vector3(1f, 0.3f, 1f);
    public GameObject recambio;

    [Header("Ubicación en el recorrido")]
    public Colocacion colocacion;
    public Sitio sitio;
}
