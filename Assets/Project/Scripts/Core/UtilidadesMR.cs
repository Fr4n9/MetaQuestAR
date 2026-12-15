using UnityEngine;

/// <summary>
/// Utilidades geométricas, de materiales URP y de detección XR compartidas
/// por los distintos módulos del proyecto para evitar lógica duplicada.
/// </summary>
public static class UtilidadesMR
{
    /// <summary>
    /// Distancia horizontal en el plano XZ entre dos puntos en mundo.
    /// </summary>
    public static float DistanciaXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>
    /// Distancia horizontal al cuadrado en el plano XZ entre dos puntos en mundo.
    /// </summary>
    public static float DistanciaXZSq(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    /// <summary>
    /// Devuelve la dirección frontal proyectada sobre el plano horizontal XZ (normalizada).
    /// </summary>
    public static Vector3 FrenteHorizontal(Transform referencia)
    {
        if (!referencia) return Vector3.forward;
        Vector3 frente = Vector3.ProjectOnPlane(referencia.forward, Vector3.up);
        return frente.sqrMagnitude > 0.001f ? frente.normalized : Vector3.forward;
    }

    /// <summary>
    /// Crea un material URP Lit (con respaldo Unlit) en tiempo de ejecución para recursos dinámicos.
    /// </summary>
    public static Material CrearMaterialURP(Color color, float smoothness, Color emision, int renderQueue = 2000)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");

        var material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);

        if (emision.maxColorComponent > 0.005f)
        {
            material.EnableKeyword("_EMISSION");
            if (material.HasProperty("_EmissionColor"))
                material.SetColor("_EmissionColor", emision);
        }

        material.renderQueue = renderQueue;
        return material;
    }

    /// <summary>
    /// Identifica si un componente de mano proviene de una jerarquía de mando/mano sintética
    /// para priorizar el hand tracking óptico real.
    /// </summary>
    public static bool EsManoDeMando(Component componente)
    {
        Transform t = componente ? componente.transform : null;
        while (t)
        {
            string nombre = t.name;
            if (nombre.IndexOf("Controller", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                nombre.IndexOf("Synthetic", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            t = t.parent;
        }
        return false;
    }
}
