#if UNITY_EDITOR
/*
 * GeneradorPrefabsProyecto.cs (Solo Editor)
 * -------------------------------------------------------------------------
 * Herramienta de Editor utilizada para generar y hornear en disco UNA SOLA VEZ
 * los materiales (.mat), materiales físicos (.physicMaterial), la malla
 * AroRaqueta.asset y los prefabs sólidos de Tenis, Bolera y Combate en
 * Assets/Project/ (incluidos los modelos FBX reales normalizados).
 *
 * Una vez generados los prefabs y cableados en Juego.unity, los scripts de
 * runtime ya no necesitan construir esos visuales de forma procedural.
 * Este archivo queda excluido de las builds de Quest (#if UNITY_EDITOR) y
 * solo vuelve a ejecutarse si falta algún prefab o si se pulsa manualmente
 * en Unity: "Proyecto MR / Generar y Actualizar Prefabs".
 */
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta exclusiva del Editor (#if UNITY_EDITOR, no entra en la build de Quest)
/// que se utilizó para generar y hornear en disco una sola vez los materiales URP,
/// PhysicsMaterials, la malla del aro de la raqueta y todos los prefabs del proyecto.
///
/// Una vez generados los prefabs en Assets/Project/Prefabs/, los scripts de runtime
/// ya no construyen geometría procedural ni materiales al vuelo (salvo el pasillo de
/// bolera cuyo largo se adapta dinámicamente a la sala MRUK). Se conserva aquí para
/// documentar el origen de los assets y permitir regenerarlos desde:
///     Proyecto MR -> Generar y Actualizar Prefabs
/// </summary>
[InitializeOnLoad]
public static class GeneradorPrefabsProyecto
{
    const string RutaEscena = "Assets/Project/Scenes/Juego.unity";

    const string DirMaterials = "Assets/Project/Art/Materials";
    const string DirMeshes = "Assets/Project/Art/Meshes";
    const string DirPhysics = "Assets/Project/Art/Physics";

    const string DirPrefabsGolf = "Assets/Project/Prefabs/Golf";
    const string DirPrefabsTenis = "Assets/Project/Prefabs/Tenis";
    const string DirPrefabsBolera = "Assets/Project/Prefabs/Bolera";
    const string DirPrefabsCombate = "Assets/Project/Prefabs/Combate";

    const string FbxPelotaTenis = "Assets/Project/Externo/Tennis/fbx/GreenTennisBall.fbx";
    const string FbxBoloBolera = "Assets/Project/Externo/Bowling/fbx/pin.fbx";
    const string FbxBolaBolera = "Assets/Project/Externo/Bowling/fbx/BlueBowlingBall.fbx";
    const string TexBolaBolera = "Assets/Project/Externo/Bowling/simpleBlueBall.png";

    const int VersionPrefabsActual = 2;
    const string PrefVersionKey = "MetaQuestAR_PrefabsVersion";
    const string SessionAutoKey = "MetaQuestAR_PrefabsAutoGenerados_v2";

    static GeneradorPrefabsProyecto()
    {
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (SessionState.GetBool(SessionAutoKey, false))
            return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(SessionAutoKey, false)) return;
            SessionState.SetBool(SessionAutoKey, true);

            bool faltanPrefabs =
                EditorPrefs.GetInt(PrefVersionKey, 0) < VersionPrefabsActual ||
                !File.Exists(Path.Combine(DirPrefabsTenis, "PelotaTenis.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsTenis, "LanzapelotasTenis.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsTenis, "RaquetaMano.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsBolera, "BoloBolera.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsBolera, "SoporteBolaBolera.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsCombate, "GuanteBoxeo.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsCombate, "SacoBoxeo.prefab")) ||
                !File.Exists(Path.Combine(DirPrefabsCombate, "DummyPvp.prefab"));

            if (faltanPrefabs)
                GenerarTodo();
        };
    }

    [MenuItem("Proyecto MR/Generar y Actualizar Prefabs")]
    public static void GenerarTodo()
    {
        AsegurarCarpetas();

        // 1. Physics Materials
        var physPelotaTenis = GuardarPhysicsMaterial($"{DirPhysics}/FisicaPelotaTenis.physicMaterial", 0.78f, 0.35f, 0.35f, PhysicsMaterialCombine.Maximum, PhysicsMaterialCombine.Average);
        var physBolaBolera = GuardarPhysicsMaterial($"{DirPhysics}/FisicaBolaBolera.physicMaterial", 0.22f, 0.04f, 0.04f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Minimum);
        var physBoloBolera = GuardarPhysicsMaterial($"{DirPhysics}/FisicaBoloBolera.physicMaterial", 0.42f, 0.25f, 0.30f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Average);
        var physPasilloMadera = GuardarPhysicsMaterial($"{DirPhysics}/FisicaPasilloMadera.physicMaterial", 0.10f, 0.025f, 0.025f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Minimum);

        // 2. Materials
        var matLanzadorCuerpo = GuardarMaterial($"{DirMaterials}/MatLanzadorCuerpo.mat", new Color(0.16f, 0.19f, 0.24f, 1f), 0.35f, 0f);
        var matLanzadorAcento = GuardarMaterial($"{DirMaterials}/MatLanzadorAcento.mat", new Color(0.92f, 0.42f, 0.12f, 1f), 0.45f, 0f);
        var matLanzadorLed = GuardarMaterial($"{DirMaterials}/MatLanzadorLed.mat", new Color(0.18f, 0.90f, 0.42f, 1f), 0.60f, 0f, emision: true);
        var matPelotaFallback = GuardarMaterial($"{DirMaterials}/MatPelotaTenisFallback.mat", new Color(0.82f, 0.98f, 0.12f, 1f), 0.20f, 0f);

        var matRaquetaMarco = GuardarMaterial($"{DirMaterials}/MatRaquetaMarco.mat", new Color(0.14f, 0.45f, 0.90f, 1f), 0.55f, 0.25f);
        var matRaquetaMango = GuardarMaterial($"{DirMaterials}/MatRaquetaMango.mat", new Color(0.12f, 0.13f, 0.16f, 1f), 0.20f, 0.05f);
        var matRaquetaCuerdas = GuardarMaterial($"{DirMaterials}/MatRaquetaCuerdas.mat", new Color(0.95f, 0.96f, 0.98f, 1f), 0.35f, 0f);

        var texBola = AssetDatabase.LoadAssetAtPath<Texture2D>(TexBolaBolera);
        var matBolaBolera = GuardarMaterial($"{DirMaterials}/MatBolaBoleraAzul.mat", texBola ? Color.white : new Color(0.08f, 0.28f, 0.62f, 1f), 0.85f, 0.12f, textura: texBola);
        var matMaderaBase = GuardarMaterial($"{DirMaterials}/MatMaderaBase.mat", new Color(0.56f, 0.33f, 0.14f, 1f), 0.58f, 0f);
        var matMaderaClara = GuardarMaterial($"{DirMaterials}/MatMaderaClara.mat", new Color(0.65f, 0.42f, 0.20f, 1f), 0.62f, 0f);
        var matMaderaOscura = GuardarMaterial($"{DirMaterials}/MatMaderaOscura.mat", new Color(0.35f, 0.19f, 0.08f, 1f), 0.42f, 0f);
        var matLineaFalta = GuardarMaterial($"{DirMaterials}/MatLineaFalta.mat", new Color(0.88f, 0.20f, 0.16f, 1f), 0.30f, 0f);
        var matFlecha = GuardarMaterial($"{DirMaterials}/MatFlechaBolera.mat", new Color(0.92f, 0.80f, 0.55f, 1f), 0.35f, 0f);
        var matTope = GuardarMaterial($"{DirMaterials}/MatTopeBolera.mat", new Color(0.14f, 0.16f, 0.20f, 1f), 0.25f, 0f);
        var matSoporte = GuardarMaterial($"{DirMaterials}/MatSoporteBolera.mat", new Color(0.22f, 0.25f, 0.30f, 1f), 0.45f, 0f);

        var matGuanteRojo = GuardarMaterial($"{DirMaterials}/MatGuanteRojo.mat", new Color(0.84f, 0.12f, 0.14f, 1f), 0.58f, 0f);
        var matGuanteNegro = GuardarMaterial($"{DirMaterials}/MatGuanteNegro.mat", new Color(0.11f, 0.12f, 0.15f, 1f), 0.35f, 0f);
        var matGuanteBlanco = GuardarMaterial($"{DirMaterials}/MatGuanteBlanco.mat", new Color(0.94f, 0.94f, 0.96f, 1f), 0.30f, 0f);

        var matSacoCuero = GuardarMaterial($"{DirMaterials}/MatSacoCuero.mat", new Color(0.76f, 0.11f, 0.13f, 1f), 0.52f, 0f);
        var matSacoMetal = GuardarMaterial($"{DirMaterials}/MatSacoMetal.mat", new Color(0.32f, 0.35f, 0.40f, 1f), 0.72f, 0.2f);

        var matDummyBase = GuardarMaterial($"{DirMaterials}/MatDummyBase.mat", new Color(0.16f, 0.18f, 0.23f, 1f), 0.35f, 0f);
        var matDummyCuerpo = GuardarMaterial($"{DirMaterials}/MatDummyCuerpo.mat", new Color(0.86f, 0.25f, 0.14f, 1f), 0.50f, 0f);
        var matDummyCabeza = GuardarMaterial($"{DirMaterials}/MatDummyCabeza.mat", new Color(0.95f, 0.78f, 0.20f, 1f), 0.58f, 0f);
        var matDummyDetalle = GuardarMaterial($"{DirMaterials}/MatDummyDetalle.mat", new Color(0.08f, 0.09f, 0.12f, 1f), 0.45f, 0f);

        // 3. Mesh AroRaqueta
        var mallaAro = GuardarMallaAroRaqueta($"{DirMeshes}/AroRaqueta.asset");

        // 4. Prefabs Tenis
        var prefabPelotaTenis = CrearPrefabPelotaTenis(physPelotaTenis, matPelotaFallback);
        var prefabLanzapelotas = CrearPrefabLanzapelotas(prefabPelotaTenis, matLanzadorCuerpo, matLanzadorAcento, matLanzadorLed);
        var prefabRaquetaMano = CrearPrefabRaquetaMano(mallaAro, matRaquetaMarco, matRaquetaMango, matRaquetaCuerdas);

        // 5. Prefabs Bolera
        var prefabBolo = CrearPrefabBoloBolera(physBoloBolera);
        var prefabBolaBolera = ActualizarPrefabBolaBolera(physBolaBolera, matBolaBolera);
        var prefabSoporteBola = CrearPrefabSoporteBola(matSoporte, matMaderaOscura);

        // 6. Prefabs Combate
        var prefabGuante = CrearPrefabGuanteBoxeo(matGuanteRojo, matGuanteNegro, matGuanteBlanco);
        var prefabSaco = CrearPrefabSacoBoxeo(matSacoCuero, matGuanteNegro, matSacoMetal);
        var prefabDummy = CrearPrefabDummyPvp(matDummyBase, matDummyCuerpo, matDummyCabeza, matDummyDetalle);

        // 7. Ajustar pivote del palo de golf en la mano
        ActualizarPrefabPaloGolf();

        EditorPrefs.SetInt(PrefVersionKey, VersionPrefabsActual);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 7. Cablear escena activa si es Juego.unity
        CablearEscenaSiAbierta(
            prefabLanzapelotas,
            prefabRaquetaMano,
            prefabBolaBolera,
            prefabBolo,
            prefabSoporteBola,
            matMaderaBase,
            matMaderaClara,
            matMaderaOscura,
            matLineaFalta,
            matFlecha,
            matTope,
            matSoporte,
            physPasilloMadera,
            prefabSaco,
            prefabGuante,
            prefabDummy);

        Debug.Log("[GeneradorPrefabsProyecto] Prefabs, materiales y escena actualizados correctamente.");
    }

    static void AsegurarCarpetas()
    {
        string[] carpetas =
        {
            "Assets/Project/Art",
            DirMaterials,
            DirMeshes,
            DirPhysics,
            "Assets/Project/Prefabs",
            DirPrefabsTenis,
            DirPrefabsBolera,
            DirPrefabsCombate
        };

        foreach (var c in carpetas)
        {
            if (!AssetDatabase.IsValidFolder(c))
            {
                string parent = Path.GetDirectoryName(c)?.Replace("\\", "/");
                string name = Path.GetFileName(c);
                if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                    AssetDatabase.CreateFolder(parent, name);
            }
        }
    }

    static PhysicsMaterial GuardarPhysicsMaterial(
        string ruta,
        float bounciness,
        float dynFriction,
        float statFriction,
        PhysicsMaterialCombine bounceCombine,
        PhysicsMaterialCombine frictionCombine)
    {
        var phys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(ruta);
        if (!phys)
        {
            phys = new PhysicsMaterial(Path.GetFileNameWithoutExtension(ruta));
            AssetDatabase.CreateAsset(phys, ruta);
        }

        phys.bounciness = bounciness;
        phys.dynamicFriction = dynFriction;
        phys.staticFriction = statFriction;
        phys.bounceCombine = bounceCombine;
        phys.frictionCombine = frictionCombine;
        EditorUtility.SetDirty(phys);
        return phys;
    }

    static Material GuardarMaterial(string ruta, Color color, float smoothness, float metallic, bool emision = false, Texture2D textura = null)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");

        var mat = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, ruta);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (textura)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", textura);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", textura);
        }
        if (emision)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * 1.4f);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Mesh GuardarMallaAroRaqueta(string ruta)
    {
        var mesh = CrearMallaToroEliptico(0.135f, 0.165f, 0.011f, 28, 10);
        var existente = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
        if (existente)
        {
            EditorUtility.CopySerialized(mesh, existente);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existente);
            return existente;
        }

        AssetDatabase.CreateAsset(mesh, ruta);
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static GameObject CrearPrefabPelotaTenis(PhysicsMaterial phys, Material matFallback)
    {
        string ruta = $"{DirPrefabsTenis}/PelotaTenis.prefab";
        var root = new GameObject("PelotaTenis");

        try
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPelotaTenis);
            if (fbx)
            {
                var contenedor = new GameObject("Modelo");
                contenedor.transform.SetParent(root.transform, false);

                var instanciaFbx = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                instanciaFbx.name = "Malla";
                instanciaFbx.transform.SetParent(contenedor.transform, false);
                EliminarCollidersRecursivo(instanciaFbx);
                AsegurarMaterialURP(instanciaFbx, matFallback);
                NormalizarCentradoUniforme(contenedor.transform, 0.076f);
            }
            else
            {
                var visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                visual.name = "Modelo";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localScale = Vector3.one * 0.076f;
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.GetComponent<MeshRenderer>().sharedMaterial = matFallback;
            }

            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.038f;
            col.sharedMaterial = phys;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.058f;
            rb.linearDamping = 0.06f;
            rb.angularDamping = 0.10f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            root.AddComponent<PelotaTenis>();
            var rebote = root.AddComponent<SonidoReboteBola>();
            rebote.esTenis = true;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabLanzapelotas(GameObject pelotaPrefab, Material matCuerpo, Material matAcento, Material matLed)
    {
        string ruta = $"{DirPrefabsTenis}/LanzapelotasTenis.prefab";
        var root = new GameObject("LanzapelotasTenis");

        try
        {
            CrearParte(PrimitiveType.Cylinder, "Base", new Vector3(0f, 0.03f, 0f),
                Quaternion.identity, new Vector3(0.42f, 0.03f, 0.42f), matCuerpo, root.transform, true);
            CrearParte(PrimitiveType.Cylinder, "Mastil", new Vector3(0f, 0.32f, 0f),
                Quaternion.identity, new Vector3(0.08f, 0.28f, 0.08f), matCuerpo, root.transform, true);

            var cabezal = new GameObject("Cabezal");
            cabezal.transform.SetParent(root.transform, false);
            cabezal.transform.localPosition = new Vector3(0f, 0.62f, 0f);
            cabezal.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);

            CrearParte(PrimitiveType.Cube, "Caja", Vector3.zero,
                Quaternion.identity, new Vector3(0.24f, 0.22f, 0.34f), matAcento, cabezal.transform, true);
            CrearParte(PrimitiveType.Cylinder, "Canon", new Vector3(0f, 0f, 0.19f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.11f, 0.08f, 0.11f), matCuerpo, cabezal.transform, true);
            var led = CrearParte(PrimitiveType.Sphere, "IndicadorLED", new Vector3(0f, 0.13f, 0.12f),
                Quaternion.identity, new Vector3(0.055f, 0.055f, 0.055f), matLed, cabezal.transform, false);

            var boca = new GameObject("Boquilla");
            boca.transform.SetParent(cabezal.transform, false);
            boca.transform.localPosition = new Vector3(0f, 0f, 0.34f);

            var lanzador = root.AddComponent<LanzapelotasTenis>();
            lanzador.pelotaPrefab = pelotaPrefab;
            lanzador.boquilla = boca.transform;
            lanzador.ledRenderer = led.GetComponent<MeshRenderer>();

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabRaquetaMano(Mesh mallaAro, Material matMarco, Material matMango, Material matCuerdas)
    {
        string ruta = $"{DirPrefabsTenis}/RaquetaMano.prefab";
        var root = new GameObject("RaquetaMano");

        try
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var visual = new GameObject("VisualRaqueta");
            visual.transform.SetParent(root.transform, false);

            const float centroCabezaY = 0.26f;
            const float radioX = 0.135f;
            const float radioY = 0.165f;

            CrearParte(PrimitiveType.Cylinder, "Mango",
                new Vector3(0f, 0.03f, 0f), Quaternion.identity, new Vector3(0.034f, 0.055f, 0.028f), matMango, visual.transform, false);
            CrearParte(PrimitiveType.Cylinder, "Tapon",
                new Vector3(0f, -0.025f, 0f), Quaternion.identity, new Vector3(0.040f, 0.008f, 0.034f), matMarco, visual.transform, false);

            CrearBarra(visual.transform, "CuelloIzq",
                new Vector3(-0.01f, 0.075f, 0f), new Vector3(-0.068f, 0.128f, 0f), 0.014f, matMarco);
            CrearBarra(visual.transform, "CuelloDer",
                new Vector3(0.01f, 0.075f, 0f), new Vector3(0.068f, 0.128f, 0f), 0.014f, matMarco);

            var aro = new GameObject("Aro");
            aro.transform.SetParent(visual.transform, false);
            aro.transform.localPosition = new Vector3(0f, centroCabezaY, 0f);
            aro.AddComponent<MeshFilter>().sharedMesh = mallaAro;
            aro.AddComponent<MeshRenderer>().sharedMaterial = matMarco;

            var cuerdas = new GameObject("Cordaje");
            cuerdas.transform.SetParent(visual.transform, false);
            cuerdas.transform.localPosition = new Vector3(0f, centroCabezaY, 0f);

            for (int i = -3; i <= 3; i++)
            {
                float x = i * (radioX * 0.25f);
                float factor = Mathf.Sqrt(Mathf.Max(0.05f, 1f - (x * x) / (radioX * radioX)));
                float largo = radioY * 2f * factor;
                CrearParte(PrimitiveType.Cube, $"CuerdaV{i}",
                    new Vector3(x, 0f, 0f), Quaternion.identity, new Vector3(0.0025f, largo, 0.0025f), matCuerdas, cuerdas.transform, false);
            }

            for (int j = -4; j <= 4; j++)
            {
                float y = j * (radioY * 0.20f);
                float factor = Mathf.Sqrt(Mathf.Max(0.05f, 1f - (y * y) / (radioY * radioY)));
                float ancho = radioX * 2f * factor;
                CrearParte(PrimitiveType.Cube, $"CuerdaH{j}",
                    new Vector3(0f, y, 0f), Quaternion.identity, new Vector3(ancho, 0.0025f, 0.0025f), matCuerdas, cuerdas.transform, false);
            }

            var areaGolpe = new GameObject("AreaGolpe");
            areaGolpe.transform.SetParent(root.transform, false);
            areaGolpe.transform.localPosition = new Vector3(0f, centroCabezaY, 0f);
            var box = areaGolpe.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.28f, 0.34f, 0.09f);
            var golpe = areaGolpe.AddComponent<GolpeRaqueta>();

            var raquetaMano = root.AddComponent<RaquetaMano>();
            raquetaMano.visualRaiz = visual;
            raquetaMano.triggerCol = box;
            raquetaMano.golpeRaqueta = golpe;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabBoloBolera(PhysicsMaterial phys)
    {
        string ruta = $"{DirPrefabsBolera}/BoloBolera.prefab";
        var root = new GameObject("BoloBolera");

        try
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxBoloBolera);
            if (fbx)
            {
                var contenedor = new GameObject("Modelo");
                contenedor.transform.SetParent(root.transform, false);

                var instanciaFbx = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                instanciaFbx.name = "Malla";
                instanciaFbx.transform.SetParent(contenedor.transform, false);
                EliminarCollidersRecursivo(instanciaFbx);
                NormalizarPivoteEnBase(contenedor.transform, BoloBolera.AlturaBolo);
            }

            var baseBox = root.AddComponent<BoxCollider>();
            baseBox.size = new Vector3(0.054f, 0.04f, 0.054f);
            baseBox.center = new Vector3(0f, 0.02f, 0f);
            baseBox.sharedMaterial = phys;

            var cuerpoCap = root.AddComponent<CapsuleCollider>();
            cuerpoCap.radius = 0.042f;
            cuerpoCap.height = 0.24f;
            cuerpoCap.center = new Vector3(0f, 0.16f, 0f);
            cuerpoCap.sharedMaterial = phys;

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.34f;
            rb.linearDamping = 0.10f;
            rb.angularDamping = 0.15f;
            rb.centerOfMass = new Vector3(0f, 0.075f, 0f);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            root.AddComponent<BoloBolera>();

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject ActualizarPrefabBolaBolera(PhysicsMaterial phys, Material matBola)
    {
        string ruta = $"{DirPrefabsBolera}/BolaBolera.prefab";
        var root = PrefabUtility.LoadPrefabContents(ruta);
        if (!root) return null;

        try
        {
            root.transform.localScale = Vector3.one;

            var col = root.GetComponent<SphereCollider>();
            if (col)
            {
                col.radius = 0.095f;
                col.center = Vector3.zero;
                col.sharedMaterial = phys;
            }

            var viejoModelo = root.transform.Find("Modelo");
            if (viejoModelo) Object.DestroyImmediate(viejoModelo.gameObject);
            var viejosAgujeros = root.transform.Find("AgujerosBola");
            if (viejosAgujeros) Object.DestroyImmediate(viejosAgujeros.gameObject);

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxBolaBolera);
            if (fbx)
            {
                var mf = root.GetComponent<MeshFilter>();
                if (mf) Object.DestroyImmediate(mf);
                var mr = root.GetComponent<MeshRenderer>();
                if (mr) Object.DestroyImmediate(mr);

                var contenedor = new GameObject("Modelo");
                contenedor.transform.SetParent(root.transform, false);

                var instanciaFbx = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                instanciaFbx.name = "Malla";
                instanciaFbx.transform.SetParent(contenedor.transform, false);
                EliminarCollidersRecursivo(instanciaFbx);
                NormalizarCentradoUniforme(contenedor.transform, 0.19f);
                AplicarMaterialRecursivo(contenedor, matBola);
            }
            else
            {
                var mr = root.GetComponent<MeshRenderer>();
                if (mr) mr.sharedMaterial = matBola;
            }

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static GameObject CrearPrefabSoporteBola(Material matSoporte, Material matMaderaOscura)
    {
        string ruta = $"{DirPrefabsBolera}/SoporteBolaBolera.prefab";
        var root = new GameObject("SoporteBolaBolera");

        try
        {
            const float alturaSoporte = 0.66f;
            CrearParte(PrimitiveType.Cylinder, "BaseSoporte",
                new Vector3(0f, 0.015f, 0f), Quaternion.identity,
                new Vector3(0.24f, 0.015f, 0.24f), matSoporte, root.transform, false);
            CrearParte(PrimitiveType.Cylinder, "MastilSoporte",
                new Vector3(0f, alturaSoporte * 0.5f, 0f), Quaternion.identity,
                new Vector3(0.055f, alturaSoporte * 0.5f, 0.055f), matSoporte, root.transform, false);
            CrearParte(PrimitiveType.Cylinder, "CunaSoporte",
                new Vector3(0f, alturaSoporte - 0.015f, 0f), Quaternion.identity,
                new Vector3(0.15f, 0.015f, 0.15f), matMaderaOscura, root.transform, false);

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabGuanteBoxeo(Material matRojo, Material matNegro, Material matBlanco)
    {
        string ruta = $"{DirPrefabsCombate}/GuanteBoxeo.prefab";
        var root = new GameObject("GuanteBoxeo");

        try
        {
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.082f;
            col.center = new Vector3(0f, 0f, 0.015f);

            var visualRaiz = new GameObject("VisualGuante");
            visualRaiz.transform.SetParent(root.transform, false);

            CrearParte(PrimitiveType.Sphere, "Cuerpo", new Vector3(0f, 0.005f, 0.01f),
                Quaternion.identity, new Vector3(0.118f, 0.095f, 0.145f), matRojo, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Sphere, "Nudillos", new Vector3(0f, 0.004f, 0.048f),
                Quaternion.identity, new Vector3(0.106f, 0.082f, 0.085f), matRojo, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Sphere, "Pulgar", new Vector3(-0.056f, -0.01f, 0.015f),
                Quaternion.Euler(12f, 20f, 0f), new Vector3(0.052f, 0.052f, 0.085f), matRojo, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Cylinder, "Munequera", new Vector3(0f, 0f, -0.068f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.082f, 0.036f, 0.072f), matNegro, visualRaiz.transform, false);
            CrearParte(PrimitiveType.Cylinder, "Ribete", new Vector3(0f, 0f, -0.042f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.087f, 0.008f, 0.077f), matBlanco, visualRaiz.transform, false);

            var guante = root.AddComponent<GuanteBoxeo>();
            guante.visualRaiz = visualRaiz;
            guante.triggerCol = col;
            guante.cuerpo = rb;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabSacoBoxeo(Material matCuero, Material matNegro, Material matMetal)
    {
        string ruta = $"{DirPrefabsCombate}/SacoBoxeo.prefab";
        var root = new GameObject("SacoBoxeo");

        try
        {
            const float radioSaco = 0.165f;
            const float alturaSaco = 0.86f;
            const float cadenaReal = 0.34f;
            const float altoEstructura = 2.02f;
            const float zPoste = -0.56f;

            var soporte = new GameObject("SoporteYSaco");
            soporte.transform.SetParent(root.transform, false);

            CrearParte(PrimitiveType.Cube, "BaseCentral",
                new Vector3(0f, 0.02f, zPoste * 0.65f), Quaternion.identity,
                new Vector3(0.08f, 0.04f, Mathf.Abs(zPoste) + 0.32f), matNegro, soporte.transform, false);
            CrearParte(PrimitiveType.Cube, "BaseTransversal",
                new Vector3(0f, 0.02f, zPoste), Quaternion.identity,
                new Vector3(0.68f, 0.04f, 0.08f), matNegro, soporte.transform, false);
            CrearParte(PrimitiveType.Cube, "BaseFrontal",
                new Vector3(0f, 0.015f, 0.05f), Quaternion.identity,
                new Vector3(0.46f, 0.03f, 0.07f), matNegro, soporte.transform, false);

            var poste = CrearParte(PrimitiveType.Cylinder, "PosteVertical",
                new Vector3(0f, altoEstructura * 0.5f, zPoste), Quaternion.identity,
                new Vector3(0.065f, altoEstructura * 0.5f, 0.065f), matNegro, soporte.transform, false);
            var brazo = CrearParte(PrimitiveType.Cube, "BrazoSuperior",
                new Vector3(0f, altoEstructura, zPoste * 0.5f), Quaternion.identity,
                new Vector3(0.065f, 0.065f, Mathf.Abs(zPoste) + 0.08f), matNegro, soporte.transform, false);

            var pivote = new GameObject("PivoteCadena");
            pivote.transform.SetParent(soporte.transform, false);
            pivote.transform.localPosition = new Vector3(0f, altoEstructura - 0.03f, 0f);

            CrearParte(PrimitiveType.Cylinder, "Mosqueton",
                new Vector3(0f, -0.02f, 0f), Quaternion.identity,
                new Vector3(0.038f, 0.022f, 0.038f), matMetal, pivote.transform, false);
            var cadena = CrearParte(PrimitiveType.Cylinder, "Cadena",
                new Vector3(0f, -cadenaReal * 0.5f, 0f), Quaternion.identity,
                new Vector3(0.022f, cadenaReal * 0.5f, 0.022f), matMetal, pivote.transform, false);

            var cuerpoSaco = new GameObject("CuerpoSaco");
            cuerpoSaco.transform.SetParent(pivote.transform, false);
            cuerpoSaco.transform.localPosition = new Vector3(0f, -(cadenaReal + alturaSaco * 0.5f), 0f);

            var cap = cuerpoSaco.AddComponent<CapsuleCollider>();
            cap.isTrigger = false;
            cap.radius = radioSaco;
            cap.height = alturaSaco;
            cap.direction = 1;

            float semiAltoCilindro = Mathf.Max(0.1f, (alturaSaco - radioSaco * 1.1f) * 0.5f);
            CrearParte(PrimitiveType.Cylinder, "CilindroCuero",
                Vector3.zero, Quaternion.identity,
                new Vector3(radioSaco * 2f, semiAltoCilindro, radioSaco * 2f), matCuero, cuerpoSaco.transform, false);
            CrearParte(PrimitiveType.Sphere, "TapaSuperior",
                new Vector3(0f, semiAltoCilindro, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2f, radioSaco * 1.1f, radioSaco * 2f), matNegro, cuerpoSaco.transform, false);
            CrearParte(PrimitiveType.Sphere, "TapaInferior",
                new Vector3(0f, -semiAltoCilindro, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2f, radioSaco * 1.1f, radioSaco * 2f), matNegro, cuerpoSaco.transform, false);

            CrearParte(PrimitiveType.Cylinder, "BandaSuperior",
                new Vector3(0f, semiAltoCilindro - 0.05f, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2.04f, 0.032f, radioSaco * 2.04f), matNegro, cuerpoSaco.transform, false);
            CrearParte(PrimitiveType.Cylinder, "BandaInferior",
                new Vector3(0f, -semiAltoCilindro + 0.05f, 0f), Quaternion.identity,
                new Vector3(radioSaco * 2.04f, 0.032f, radioSaco * 2.04f), matNegro, cuerpoSaco.transform, false);

            for (int i = 0; i < 4; i++)
            {
                float ang = i * 90f * Mathf.Deg2Rad;
                Vector3 bordeTop = new Vector3(Mathf.Cos(ang) * radioSaco * 0.78f, semiAltoCilindro + 0.02f, Mathf.Sin(ang) * radioSaco * 0.78f);
                Vector3 topeCadena = new Vector3(0f, alturaSaco * 0.5f + 0.02f, 0f);
                Vector3 delta = topeCadena - bordeTop;
                Quaternion rotCorrea = Quaternion.FromToRotation(Vector3.up, delta.normalized);

                CrearParte(PrimitiveType.Cube, $"Correa_{i}",
                    (bordeTop + topeCadena) * 0.5f, rotCorrea,
                    new Vector3(0.022f, delta.magnitude, 0.008f), matNegro, cuerpoSaco.transform, false);
            }

            var saco = root.AddComponent<SacoBoxeo>();
            saco.soporteRaiz = soporte.transform;
            saco.pivoteCadena = pivote.transform;
            saco.cuerpoSaco = cuerpoSaco.transform;
            saco.posteVertical = poste.transform;
            saco.brazoSuperior = brazo.transform;
            saco.cadenaVisual = cadena.transform;

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static GameObject CrearPrefabDummyPvp(Material matBase, Material matCuerpo, Material matCabeza, Material matDetalle)
    {
        string ruta = $"{DirPrefabsCombate}/DummyPvp.prefab";
        var root = new GameObject("DummyPvp");

        try
        {
            var col = root.AddComponent<CapsuleCollider>();
            col.isTrigger = false;
            col.radius = 0.25f;
            col.height = 1.35f;
            col.center = new Vector3(0f, 0.90f, 0f);
            col.direction = 1;

            CrearParte(PrimitiveType.Cylinder, "BaseSuelo",
                new Vector3(0f, 0.025f, 0f), Quaternion.identity,
                new Vector3(0.46f, 0.025f, 0.46f), matBase, root.transform, false);

            var pivote = new GameObject("PivoteCuerpo");
            pivote.transform.SetParent(root.transform, false);

            CrearParte(PrimitiveType.Cylinder, "Poste",
                new Vector3(0f, 0.38f, 0f), Quaternion.identity,
                new Vector3(0.09f, 0.36f, 0.09f), matDetalle, pivote.transform, false);
            var torso = CrearParte(PrimitiveType.Capsule, "Torso",
                new Vector3(0f, 0.90f, 0f), Quaternion.identity,
                new Vector3(0.36f, 0.32f, 0.26f), matCuerpo, pivote.transform, false);
            CrearParte(PrimitiveType.Cylinder, "Cinturon",
                new Vector3(0f, 0.64f, 0f), Quaternion.identity,
                new Vector3(0.35f, 0.045f, 0.25f), matDetalle, pivote.transform, false);
            var brazoIzq = CrearParte(PrimitiveType.Capsule, "BrazoIzq",
                new Vector3(-0.22f, 0.96f, 0.11f), Quaternion.Euler(48f, -15f, 18f),
                new Vector3(0.11f, 0.20f, 0.11f), matCuerpo, pivote.transform, false);
            var brazoDer = CrearParte(PrimitiveType.Capsule, "BrazoDer",
                new Vector3(0.22f, 0.96f, 0.11f), Quaternion.Euler(48f, 15f, -18f),
                new Vector3(0.11f, 0.20f, 0.11f), matCuerpo, pivote.transform, false);
            CrearParte(PrimitiveType.Sphere, "GuardiaIzq",
                new Vector3(-0.15f, 1.12f, 0.24f), Quaternion.identity,
                new Vector3(0.12f, 0.12f, 0.12f), matDetalle, pivote.transform, false);
            CrearParte(PrimitiveType.Sphere, "GuardiaDer",
                new Vector3(0.15f, 1.12f, 0.24f), Quaternion.identity,
                new Vector3(0.12f, 0.12f, 0.12f), matDetalle, pivote.transform, false);
            CrearParte(PrimitiveType.Sphere, "Cabeza",
                new Vector3(0f, 1.35f, 0f), Quaternion.identity,
                new Vector3(0.24f, 0.26f, 0.24f), matCabeza, pivote.transform, false);
            CrearParte(PrimitiveType.Cube, "Visor",
                new Vector3(0f, 1.37f, 0.105f), Quaternion.identity,
                new Vector3(0.16f, 0.06f, 0.06f), matDetalle, pivote.transform, false);

            var dummy = root.AddComponent<DummyPvp>();
            dummy.pivoteCuerpo = pivote.transform;
            dummy.colisionador = col;
            dummy.renderersCuerpo = new[]
            {
                torso.GetComponent<Renderer>(),
                brazoIzq.GetComponent<Renderer>(),
                brazoDer.GetComponent<Renderer>()
            };

            return PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void CablearEscenaSiAbierta(
        GameObject lanzapelotasPrefab,
        GameObject raquetaManoPrefab,
        GameObject bolaBoleraPrefab,
        GameObject boloPrefab,
        GameObject soporteBolaPrefab,
        Material matMaderaBase,
        Material matMaderaClara,
        Material matMaderaOscura,
        Material matLineaFalta,
        Material matFlecha,
        Material matTope,
        Material matSoporte,
        PhysicsMaterial physPasillo,
        GameObject sacoPrefab,
        GameObject guantePrefab,
        GameObject dummyPrefab)
    {
        Scene escena = SceneManager.GetActiveScene();
        if (!escena.IsValid() || escena.path != RutaEscena)
            return;

        bool modificada = false;

        var tenis = Object.FindFirstObjectByType<TenisManager>();
        if (tenis)
        {
            tenis.lanzapelotasPrefab = lanzapelotasPrefab;
            tenis.raquetaPrefab = raquetaManoPrefab;
            EditorUtility.SetDirty(tenis);
            modificada = true;
        }

        var bolera = Object.FindFirstObjectByType<BoleraManager>();
        if (bolera)
        {
            if (bolaBoleraPrefab) bolera.bolaBoleraPrefab = bolaBoleraPrefab;
            bolera.boloPrefab = boloPrefab;
            bolera.soporteBolaPrefab = soporteBolaPrefab;
            bolera.matMaderaBase = matMaderaBase;
            bolera.matMaderaClara = matMaderaClara;
            bolera.matMaderaOscura = matMaderaOscura;
            bolera.matLineaFalta = matLineaFalta;
            bolera.matFlecha = matFlecha;
            bolera.matTope = matTope;
            bolera.matSoporte = matSoporte;
            bolera.matFisicoPasillo = physPasillo;
            EditorUtility.SetDirty(bolera);
            modificada = true;
        }

        var playSpace = Object.FindFirstObjectByType<PlaySpace>();
        ControladorGuantesCombate guantesCombate = null;
        if (playSpace)
        {
            guantesCombate = playSpace.GetComponent<ControladorGuantesCombate>();
            if (!guantesCombate) guantesCombate = playSpace.gameObject.AddComponent<ControladorGuantesCombate>();
            guantesCombate.guantePrefab = guantePrefab;
            EditorUtility.SetDirty(guantesCombate);

            var gm = playSpace.GetComponent<GameManager>();
            if (!gm) gm = playSpace.gameObject.AddComponent<GameManager>();
            gm.ResolverReferencias();
            EditorUtility.SetDirty(gm);

            var historia = playSpace.GetComponent<ModoHistoriaManager>();
            if (!historia) historia = playSpace.gameObject.AddComponent<ModoHistoriaManager>();
            EditorUtility.SetDirty(historia);
            modificada = true;
        }

        var boxeo = Object.FindFirstObjectByType<BoxeoManager>();
        if (boxeo)
        {
            boxeo.sacoPrefab = sacoPrefab;
            boxeo.guantePrefab = guantePrefab;
            if (guantesCombate) boxeo.guantesCombate = guantesCombate;
            EditorUtility.SetDirty(boxeo);
            modificada = true;
        }

        var pvp = Object.FindFirstObjectByType<PvpManager>();
        if (pvp)
        {
            pvp.dummyPrefab = dummyPrefab;
            pvp.guantePrefab = guantePrefab;
            if (guantesCombate) pvp.guantesCombate = guantesCombate;
            EditorUtility.SetDirty(pvp);
            modificada = true;
        }

        if (modificada)
        {
            EditorSceneManager.MarkSceneDirty(escena);
            EditorSceneManager.SaveScene(escena);
        }
    }

    static void ActualizarPrefabPaloGolf()
    {
        string ruta = $"{DirPrefabsGolf}/Palo.prefab";
        var root = PrefabUtility.LoadPrefabContents(ruta);
        if (!root) return;

        try
        {
            var clubAzul = root.transform.Find("club-blue");
            var cabeza = root.transform.Find("Cabeza");
            if (clubAzul && cabeza)
            {
                Vector3 delta = cabeza.localPosition - clubAzul.localPosition;
                Vector3 posBase = new Vector3(0f, -0.78f, 0f);
                clubAzul.localPosition = posBase;
                cabeza.localPosition = posBase + delta;
            }

            PrefabUtility.SaveAsPrefabAsset(root, ruta);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static void AsegurarMaterialURP(GameObject go, Material matFallback)
    {
        if (!matFallback) return;
        var rends = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            var mat = rends[i].sharedMaterial;
            if (!mat || !mat.shader || !mat.shader.name.Contains("Universal Render Pipeline"))
                rends[i].sharedMaterial = matFallback;
        }
    }

    static void EliminarCollidersRecursivo(GameObject go)
    {
        var cols = go.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
            Object.DestroyImmediate(cols[i]);
    }

    static void AplicarMaterialRecursivo(GameObject go, Material mat)
    {
        if (!mat) return;
        var rends = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
            rends[i].sharedMaterial = mat;
    }

    static void NormalizarCentradoUniforme(Transform objetivo, float diametroObjetivo)
    {
        if (!CalcularBounds(objetivo, out Bounds bounds)) return;
        float maxExt = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        if (maxExt <= 1e-5f) return;

        float escala = diametroObjetivo / maxExt;
        objetivo.localScale = Vector3.one * escala;
        if (CalcularBounds(objetivo, out Bounds b2))
            objetivo.localPosition -= b2.center;
    }

    static void NormalizarPivoteEnBase(Transform objetivo, float alturaObjetivo)
    {
        if (!CalcularBounds(objetivo, out Bounds bounds)) return;
        if (bounds.size.y <= 1e-5f) return;

        float escala = alturaObjetivo / bounds.size.y;
        objetivo.localScale = Vector3.one * escala;
        if (CalcularBounds(objetivo, out Bounds b2))
            objetivo.localPosition -= new Vector3(b2.center.x, b2.min.y, b2.center.z);
    }

    static bool CalcularBounds(Transform raiz, out Bounds total)
    {
        var rends = raiz.GetComponentsInChildren<Renderer>(true);
        total = default;
        bool iniciado = false;
        for (int i = 0; i < rends.Length; i++)
        {
            if (!rends[i]) continue;
            if (!iniciado)
            {
                total = rends[i].bounds;
                iniciado = true;
            }
            else
            {
                total.Encapsulate(rends[i].bounds);
            }
        }
        return iniciado;
    }

    static GameObject CrearParte(PrimitiveType tipo, string nombre, Vector3 pos, Quaternion rot, Vector3 escala, Material mat, Transform padre, bool conCollider)
    {
        var go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = escala;

        if (!conCollider)
        {
            var col = go.GetComponent<Collider>();
            if (col) Object.DestroyImmediate(col);
        }

        var mr = go.GetComponent<MeshRenderer>();
        if (mr) mr.sharedMaterial = mat;
        return go;
    }

    static void CrearBarra(Transform padre, string nombre, Vector3 a, Vector3 b, float diametro, Material mat)
    {
        Vector3 delta = b - a;
        float largo = delta.magnitude;
        if (largo < 0.001f) return;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        CrearParte(PrimitiveType.Cylinder, nombre, (a + b) * 0.5f, rot,
            new Vector3(diametro, largo * 0.5f, diametro), mat, padre, false);
    }

    static Mesh CrearMallaToroEliptico(float rx, float ry, float rTubo, int segAnillo, int segTubo)
    {
        var mesh = new Mesh { name = "AroRaqueta" };
        int vertsPorAnillo = segTubo + 1;
        int totalVerts = (segAnillo + 1) * vertsPorAnillo;
        var verts = new Vector3[totalVerts];
        var normals = new Vector3[totalVerts];
        var tris = new int[segAnillo * segTubo * 6];

        for (int i = 0; i <= segAnillo; i++)
        {
            float u = (float)i / segAnillo * Mathf.PI * 2f;
            float cosU = Mathf.Cos(u);
            float sinU = Mathf.Sin(u);
            Vector3 centro = new Vector3(cosU * rx, sinU * ry, 0f);
            Vector3 radial = new Vector3(cosU / rx, sinU / ry, 0f).normalized;

            for (int j = 0; j <= segTubo; j++)
            {
                float v = (float)j / segTubo * Mathf.PI * 2f;
                Vector3 normal = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                int idx = i * vertsPorAnillo + j;
                verts[idx] = centro + normal * rTubo;
                normals[idx] = normal.normalized;
            }
        }

        int t = 0;
        for (int i = 0; i < segAnillo; i++)
        {
            for (int j = 0; j < segTubo; j++)
            {
                int a = i * vertsPorAnillo + j;
                int b = (i + 1) * vertsPorAnillo + j;
                int c = (i + 1) * vertsPorAnillo + j + 1;
                int d = i * vertsPorAnillo + j + 1;

                tris[t++] = a; tris[t++] = b; tris[t++] = d;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
#endif
