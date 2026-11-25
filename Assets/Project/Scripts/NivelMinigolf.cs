using UnityEngine;

[CreateAssetMenu(menuName = "Minigolf/Nivel")]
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
    public GameObject recambio;
}