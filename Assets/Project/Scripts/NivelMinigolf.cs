using UnityEngine;

public enum Colocacion { ALoLargo, DeTraves }
public enum Sitio { EnElCamino, Izquierda, Derecha }

public class NivelMinigolf : ScriptableObject
{
    public int numero = 1;
    public float distanciaMinima = 2f;
    public bool recolocarHoyo;
    public PiezaNivel[] piezas;
}

[System.Serializable]
public class PiezaNivel
{
    public GameObject prefab;
    public Vector3 tamano = new Vector3(1f, 0.2f, 1f);
    public Vector3 tamanoRecambio = new Vector3(1f, 0.3f, 1f);
    public GameObject recambio;
    public Colocacion colocacion;
    public Sitio sitio;
}