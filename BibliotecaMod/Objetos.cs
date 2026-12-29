using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BibliotecaMod
{
    // ======================= Registro de los objetos, tiendas y ajustes =======================
    public partial class Plugin
    {
        public static ManualLogSource Log;
        public const int IndiceCaballete = 24800, IndiceLienzo = 24801;
        public static GameObject PrefabCaballete, PrefabLienzo;
        private static bool registrados;
        private static readonly Dictionary<Material, Color> coloresOriginales = new Dictionary<Material, Color>();

        // Ajustes de desarrollo: en Debug salen en F1 para colocar cosas; en Release valen lo del codigo y no salen.
        public static ConfigEntry<Vector3> LienzoPos, LienzoGiro;
        public static ConfigEntry<float> CaballeteManoDist, CaballeteManoAlto, LienzoManoDist, LienzoManoAlto;
        public class Puesto
        {
            public string Nombre; public int Indice;   // que se vende: el numero del objeto (caballete, lienzo, libro, estanteria...)
            public ConfigEntry<string> Escena, Raiz; public ConfigEntry<Vector3> Pos, Giro;
            public GameObject Hecho;
        }
        private static readonly List<Puesto> puestos = new List<Puesto>();

        private ConfigEntry<T> Fijo<T>(string apartado, string clave, T valor, string texto)
        {
            ConfigEntry<T> e = Config.Bind(apartado, clave, valor, texto);
#if !DEBUG
            e.Value = valor;
            Config.Remove(e.Definition);
#endif
            return e;
        }

        private void Configurar()
        {
            LienzoPos = Fijo("Canvas on easel", "Position", new Vector3(0f, 1.0f, 0.15f), "Where the canvas sits on the easel (from the easel's feet)");
            LienzoGiro = Fijo("Canvas on easel", "Rotation", new Vector3(10f, 180f, 0f), "Tilt of the canvas on the easel");
            CaballeteManoDist = Fijo("Easel", "Hand distance", 1.3f, "Distance from the camera when held");
            CaballeteManoAlto = Fijo("Easel", "Hand height", -1.3f, "Height when held");
            LienzoManoDist = Fijo("Canvas", "Hand distance", 0.8f, "Distance from the camera when held");
            LienzoManoAlto = Fijo("Canvas", "Hand height", -0.35f, "Height when held");
            // Tiendas: Fort Aestrin y Gold Rock City (donde venden cuadros). Sin escena = aun sin colocar.
            NuevoPuesto("Fort easel", IndiceCaballete, "island 15 M (Fort)", "island 15 M (Fort) scenery", new Vector3(-167.0f, 2.24f, 42.65f), 145f);
            NuevoPuesto("Fort canvas", IndiceLienzo, "island 15 M (Fort)", "island 15 M (Fort) scenery", new Vector3(-162.38f, 2.24f, 41.05f), new Vector3(15f, 190f, 0f));
            NuevoPuesto("Gold Rock easel", IndiceCaballete, "island 1 A Gold Rock", "island 1 A (gold rock) scenery", new Vector3(1461.51f, 5.47f, -388.97f), 128f);
            NuevoPuesto("Gold Rock canvas", IndiceLienzo, "island 1 A Gold Rock", "island 1 A (gold rock) scenery", new Vector3(1462.59f, 5.47f, -392.37f), new Vector3(10f, 150f, 0f));
            // Libros tumbados en la mesa (tapa arriba, el titulo derecho para quien mira) y la balda apoyada en la pata de la mesa
            NuevoPuesto("Fort Treasure Island", 24802, "island 15 M (Fort)", "island 15 M (Fort) scenery", new Vector3(-164.18f, 3.13f, 40.16f), new Vector3(90f, 1f, 0f));
            NuevoPuesto("Fort blank book", 24806, "island 15 M (Fort)", "island 15 M (Fort) scenery", new Vector3(-163.90f, 3.12f, 40.18f), new Vector3(90f, 1f, 0f));
            NuevoPuesto("Fort logbook", IndiceDiario, "island 15 M (Fort)", "island 15 M (Fort) scenery", new Vector3(-163.62f, 3.13f, 40.21f), new Vector3(90f, 1f, 0f));
            NuevoPuesto("Fort bookshelf", IndiceBalda, "island 15 M (Fort)", "island 15 M (Fort) scenery", new Vector3(-164.40f, 2.70f, 40.50f), new Vector3(0f, 0f, 90f));
            // Gold Rock (la isla esta a escala 0,5: las alturas sobre la mesa van al doble)
            NuevoPuesto("Gold Rock Ali Baba", 24803, "island 1 A Gold Rock", "island 1 A (gold rock) scenery", new Vector3(1464.74f, 6.74f, -394.82f), new Vector3(90f, 234f, 0f));
            NuevoPuesto("Gold Rock Sindbad", 24804, "island 1 A Gold Rock", "island 1 A (gold rock) scenery", new Vector3(1464.38f, 6.753f, -394.27f), new Vector3(90f, 238f, 0f));
            NuevoPuesto("Gold Rock blank book", 24806, "island 1 A Gold Rock", "island 1 A (gold rock) scenery", new Vector3(1463.95f, 6.75f, -393.77f), new Vector3(90f, 234f, 0f));
            NuevoPuesto("Gold Rock logbook", IndiceDiario, "island 1 A Gold Rock", "island 1 A (gold rock) scenery", new Vector3(1463.61f, 6.775f, -393.31f), new Vector3(90f, 235f, 0f));
            NuevoPuesto("Gold Rock bookshelf", IndiceBalda, "island 1 A Gold Rock", "island 1 A (gold rock) scenery", new Vector3(1466.09f, 6.385f, -394.86f), new Vector3(0f, 55f, 90f));
            // Dragon Cliffs: en el puesto del mercado del este
            NuevoPuesto("Dragon Cliffs Art of War", 24805, "island 9 E Dragon Cliffs", "island 9 E (dragon cliffs) scenery", new Vector3(-173.234f, 1.80f, -569.973f), new Vector3(90f, 230f, 0f));
            NuevoPuesto("Dragon Cliffs blank book", 24806, "island 9 E Dragon Cliffs", "island 9 E (dragon cliffs) scenery", new Vector3(-173.614f, 1.80f, -569.120f), new Vector3(90f, 256f, 0f));
            NuevoPuesto("Dragon Cliffs logbook", IndiceDiario, "island 9 E Dragon Cliffs", "island 9 E (dragon cliffs) scenery", new Vector3(-173.393f, 1.815f, -569.536f), new Vector3(90f, 243f, 0f));
            NuevoPuesto("Dragon Cliffs bookshelf", IndiceBalda, "island 9 E Dragon Cliffs", "island 9 E (dragon cliffs) scenery", new Vector3(-173.65f, 1.5f, -570.45f), new Vector3(0f, -110f, 90f));
            NuevoPuesto("Dragon Cliffs canvas", IndiceLienzo, "island 9 E Dragon Cliffs", "island 9 E (dragon cliffs) scenery", new Vector3(-173.77f, 1.04f, -568.87f), new Vector3(15f, 335f, 0f));
            NuevoPuesto("Dragon Cliffs easel", IndiceCaballete, "island 9 E Dragon Cliffs", "island 9 E (dragon cliffs) scenery", new Vector3(-173.28f, 1.12f, -568.11f), 120f);
            ConfigurarBarril();
#if DEBUG
            foreach (Puesto t in puestos)
            {
                Puesto tt = t;
                System.EventHandler cambio = (o, ev) => RecolocarPuesto(tt);
                t.Pos.SettingChanged += cambio; t.Giro.SettingChanged += cambio;
                t.Escena.SettingChanged += (o, ev) => { if (tt.Hecho != null) Destroy(tt.Hecho); tt.Hecho = null; if (SceneManager.GetSceneByName(tt.Escena.Value).isLoaded) StartCoroutine(PonerEnTienda(tt)); };
            }
#endif
        }

        private void NuevoPuesto(string nombre, int indice, string escena, string raiz, Vector3 pos, float giro)
        {
            NuevoPuesto(nombre, indice, escena, raiz, pos, new Vector3(0f, giro, 0f));
        }

        private void NuevoPuesto(string nombre, int indice, string escena, string raiz, Vector3 pos, Vector3 giro)
        {
            Puesto t = new Puesto { Nombre = nombre, Indice = indice };
            t.Escena = Fijo("Shop " + nombre, "Scene", escena, "Island scene of the shop (empty = no shop)");
            t.Raiz = Fijo("Shop " + nombre, "Root", raiz, "Island root object");
            t.Pos = Fijo("Shop " + nombre, "Position", pos, "Position in the island");
            t.Giro = Fijo("Shop " + nombre, "Rotation", giro, "Rotation");
            puestos.Add(t);
        }

        private void CargarPaquete()
        {
            string ruta = Path.Combine(Path.GetDirectoryName(Info.Location), "pintura_bundle");
            if (!File.Exists(ruta)) { Logger.LogError("No encuentro pintura_bundle en " + ruta); return; }
            AssetBundle paquete = AssetBundle.LoadFromFile(ruta);
            if (paquete == null) { Logger.LogError("No he podido abrir pintura_bundle"); return; }
            GameObject cab = paquete.LoadAsset<GameObject>("caballete"), lie = paquete.LoadAsset<GameObject>("lienzo");
            if (cab == null || lie == null) { Logger.LogError("Faltan caballete o lienzo en pintura_bundle"); return; }
            AjustarColores(cab); AjustarColores(lie);

            // La caja de choque del caballete, solo detras del lienzo: asi se puede apuntar al lienzo puesto
            BoxCollider caja = cab.GetComponent<BoxCollider>();
            if (caja != null)
            {
                float detras = caja.center.z - caja.size.z / 2f, delante = 0.0f;
                caja.center = new Vector3(caja.center.x, caja.center.y, (detras + delante) / 2f);
                caja.size = new Vector3(caja.size.x, caja.size.y, delante - detras);
            }

            DarLaVuelta(lie);

            CaballeteItem ci = cab.AddComponent<CaballeteItem>();
            Preparar(ci, "easel", 300, 6f, CaballeteManoDist.Value, CaballeteManoAlto.Value, IndiceCaballete);
            LienzoItem li = lie.AddComponent<LienzoItem>();
            Preparar(li, "canvas", 40, 1f, LienzoManoDist.Value, LienzoManoAlto.Value, IndiceLienzo);
            li.big = false;            // como los cuadros: cabe en el inventario
            li.wallAttachment = true;  // y se cuelga en la pared (y se clava con el martillo), como los adornos de pared
            PrefabCaballete = cab; PrefabLienzo = lie;
            GameObject bar = paquete.LoadAsset<GameObject>("barril_libro");
            // El barril nunca debe impedir que se carguen los libros (si falla, los libros de la partida se perderian)
            try { if (bar != null) PrepararBarril(bar); else Logger.LogError("Falta el barril en pintura_bundle"); }
            catch (System.Exception e) { PrefabBarril = null; Logger.LogError("BARRIL: no he podido prepararlo (el resto del mod sigue): " + e); }
        }

        // El juego cuelga en la pared con la espalda (+Z) contra ella y lleva los objetos con +Z hacia delante:
        // le damos la vuelta a la malla del lienzo para que la pintura quede en -Z (hacia ti)
        private void DarLaVuelta(GameObject go)
        {
            MeshFilter mf = go.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) { Logger.LogError("LIENZO: no puedo darle la vuelta a la malla (Read/Write)"); return; }
            Mesh m = Instantiate(mf.sharedMesh);
            m.name = mf.sharedMesh.name;
            Vector3[] v = m.vertices, n = m.normals;
            Vector4[] t = m.tangents;
            for (int i = 0; i < v.Length; i++) v[i] = new Vector3(-v[i].x, v[i].y, -v[i].z);
            for (int i = 0; i < n.Length; i++) n[i] = new Vector3(-n[i].x, n[i].y, -n[i].z);
            for (int i = 0; i < t.Length; i++) t[i] = new Vector4(-t[i].x, t[i].y, -t[i].z, t[i].w);
            m.vertices = v; m.normals = n; if (t.Length == v.Length) m.tangents = t;
            m.RecalculateBounds();
            mf.sharedMesh = m;
            BoxCollider caja = go.GetComponent<BoxCollider>();
            if (caja != null) caja.center = new Vector3(-caja.center.x, caja.center.y, -caja.center.z);
        }

        private static void Preparar(ShipItem item, string nombre, int precio, float masa, float dist, float alto, int indice)
        {
            item.name = nombre;
            item.value = precio;
            item.mass = masa;
            item.holdDistance = dist;
            item.holdHeight = alto;
            item.category = TransactionCategory.toolsAndSupplies;
            item.inventoryScale = 1f;
            item.floaterHeight = 1.6f;
            item.buoyancy = masa * 1.6f;   // madera: flota
            item.furniturePlaceHeight = 0.02f;
            item.big = true;   // como las cajas: se lleva tal como lo coges y se gira con la tecla de girar + rueda
            SaveablePrefab g = item.gameObject.AddComponent<SaveablePrefab>();
            g.prefabIndex = indice;
        }

        // Blender guarda el color en lineal y Unity lo oscurece: lo devolvemos al de Blender. Y sin brillo de cielo.
        private void AjustarColores(GameObject go)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || coloresOriginales.ContainsKey(m)) continue;
                    Color c = m.color;
                    Color nuevo = new Color(Mathf.LinearToGammaSpace(c.r), Mathf.LinearToGammaSpace(c.g), Mathf.LinearToGammaSpace(c.b), c.a);
                    coloresOriginales[m] = nuevo;
                    m.color = nuevo;
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", m.name.StartsWith("hierro") ? 0.3f : 0f);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", m.name.StartsWith("hierro") ? 0.25f : 0.05f);
                    if (m.HasProperty("_GlossyReflections")) { m.SetFloat("_GlossyReflections", 0f); m.EnableKeyword("_GLOSSYREFLECTIONS_OFF"); }
                }
        }

        [HarmonyPatch(typeof(PrefabsDirectory), "Start")]
        private static class ParcheDirectorio
        {
            private static void Prefix(PrefabsDirectory __instance) { Insertar(__instance); }
        }

        private static void Insertar(PrefabsDirectory dir)
        {
            if (registrados || PrefabCaballete == null) return;
            // Todo lo nuestro: caballete, lienzo y los libros
            List<KeyValuePair<int, GameObject>> nuestros = new List<KeyValuePair<int, GameObject>>();
            nuestros.Add(new KeyValuePair<int, GameObject>(IndiceCaballete, PrefabCaballete));
            nuestros.Add(new KeyValuePair<int, GameObject>(IndiceLienzo, PrefabLienzo));
            foreach (DatosLibro d in Libros) nuestros.Add(new KeyValuePair<int, GameObject>(d.Indice, d.Prefab));
            if (PrefabBalda != null) nuestros.Add(new KeyValuePair<int, GameObject>(IndiceBalda, PrefabBalda));
            if (PrefabLibreria != null) nuestros.Add(new KeyValuePair<int, GameObject>(IndiceLibreria, PrefabLibreria));
            if (PrefabBarril != null) nuestros.Add(new KeyValuePair<int, GameObject>(IndiceBarril, PrefabBarril));
            int maximo = 0;
            foreach (KeyValuePair<int, GameObject> p in nuestros)
            {
                if (p.Key < dir.directory.Length && dir.directory[p.Key] != null && dir.directory[p.Key] != p.Value)
                { Log.LogError("La posicion " + p.Key + " ya esta ocupada por otro objeto (" + dir.directory[p.Key].name + "): no registro los objetos de Books & Paints"); return; }
                maximo = Mathf.Max(maximo, p.Key);
            }
            if (maximo >= dir.directory.Length)
            {
                GameObject[] nueva = new GameObject[maximo + 1];
                dir.directory.CopyTo(nueva, 0);
                dir.directory = nueva;
            }
            foreach (KeyValuePair<int, GameObject> p in nuestros) dir.directory[p.Key] = p.Value;
            registrados = true;
            Log.LogDebug("Registrados " + nuestros.Count + " objetos (caballete, lienzo y libros)");
        }

        // ---------------- Tiendas ----------------
        private IEnumerator PonerEnTienda(Puesto t)
        {
            if (string.IsNullOrEmpty(t.Escena.Value)) yield break;
            while (!registrados) yield return new WaitForSeconds(1f);
            GameObject raiz = null;
            for (int i = 0; i < 30 && raiz == null; i++)
            {
                Scene escena = SceneManager.GetSceneByName(t.Escena.Value);
                if (escena.isLoaded)
                    foreach (GameObject c in escena.GetRootGameObjects()) if (c.name == t.Raiz.Value) { raiz = c; break; }
                if (raiz == null) yield return new WaitForSeconds(1f);
            }
            if (raiz == null) { Logger.LogError("TIENDA: no encuentro " + t.Raiz.Value); yield break; }
            string nombre = "booksandpaints " + t.Nombre;
            if (raiz.transform.Find(nombre) != null) yield break;
            GameObject prefab = PrefabsDirectory.instance != null && t.Indice < PrefabsDirectory.instance.directory.Length ? PrefabsDirectory.instance.directory[t.Indice] : null;
            if (prefab == null) { Logger.LogError("TIENDA: no encuentro el objeto " + t.Indice + " para " + t.Nombre); yield break; }
            t.Hecho = new GameObject(nombre);
            t.Hecho.transform.parent = raiz.transform;
            // Algunas islas estan a escala (Gold Rock a 0,5): que el objeto a la venta salga a su tamano
            Vector3 e = raiz.transform.lossyScale;
            t.Hecho.transform.localScale = new Vector3(1f / e.x, 1f / e.y, 1f / e.z);
            RecolocarPuesto(t);
            t.Hecho.AddComponent<MeshFilter>().sharedMesh = prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
            t.Hecho.AddComponent<MeshRenderer>();
            t.Hecho.AddComponent<ShopItemSpawner>().itemPrefab = prefab;
            Logger.LogDebug("TIENDA: " + t.Nombre + " a la venta");
        }

        // ---------------- Mesa de exposicion ----------------
        // Los libros de Fort y Gold Rock estan encima de la mesa expositora de Sailor's Keepsakes. Si el jugador no tiene
        // ese mod (o tiene la mesa quitada), ponemos una igual en el mismo sitio. Si ya esta la suya, no hacemos nada.
        private class Mesa { public string Escena, Raiz; public Vector3 Pos, Giro; }
        private static readonly Mesa[] mesas = {
            new Mesa { Escena = "island 15 M (Fort)", Raiz = "island 15 M (Fort) scenery", Pos = new Vector3(-163.32f, 2.24f, 40.44f), Giro = Vector3.zero },
            new Mesa { Escena = "island 1 A Gold Rock", Raiz = "island 1 A (gold rock) scenery", Pos = new Vector3(1463.70f, 5.0f, -394.45f), Giro = new Vector3(0f, 55f, 0f) } };
        private static Mesh mallaMesa;
        private static Material[] matsMesa;

        private IEnumerator MesaSiFalta(string escena)
        {
            foreach (Mesa me in mesas)
            {
                if (me.Escena != escena) continue;
                yield return new WaitForSeconds(4f);   // tiempo para que Sailor's Keepsakes ponga la suya
                GameObject raiz = null;
                Scene sc = SceneManager.GetSceneByName(escena);
                if (!sc.isLoaded) yield break;
                foreach (GameObject c in sc.GetRootGameObjects()) if (c.name == me.Raiz) { raiz = c; break; }
                if (raiz == null) yield break;
                bool hay = false;
                foreach (Transform h in raiz.transform)
                    if ((h.name.StartsWith("adornos mesa expositor") || h.name == "booksandpaints mesa expositor") && Vector3.Distance(h.localPosition, me.Pos) < 1.5f) { hay = true; break; }
                if (hay) continue;
                GameObject mesa = new GameObject("booksandpaints mesa expositor");
                mesa.transform.parent = raiz.transform;
                mesa.transform.localPosition = me.Pos;
                mesa.transform.localRotation = Quaternion.Euler(me.Giro);
                mesa.AddComponent<MeshFilter>().sharedMesh = MallaMesa();
                mesa.AddComponent<MeshRenderer>().sharedMaterials = matsMesa;
                BoxCollider bc = mesa.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.43f, 0f); bc.size = new Vector3(2.06f, 0.86f, 0.85f);
                Logger.LogInfo("MESA: no estaba la de Sailor's Keepsakes; puesta la nuestra en " + me.Raiz);
            }
        }

        // La misma mesa que la de Sailor's Keepsakes: tablero, 4 patas, faldones, travesanos y un tapete rojo encima
        private static Mesh MallaMesa()
        {
            if (mallaMesa != null) return mallaMesa;
            const float L = 2.0f, P = 0.85f, H = 0.85f;
            List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            List<int> tm = new List<int>(), tt = new List<int>();
            Caja(v, n, tm, new Vector3(0f, H - 0.025f, 0f), new Vector3(L, 0.05f, P));
            foreach (float x in new[] { -L / 2 + 0.07f, L / 2 - 0.07f })
                foreach (float z in new[] { -P / 2 + 0.07f, P / 2 - 0.07f })
                    Caja(v, n, tm, new Vector3(x, (H - 0.05f) / 2f, z), new Vector3(0.07f, H - 0.05f, 0.07f));
            Caja(v, n, tm, new Vector3(0f, H - 0.09f, P / 2 - 0.07f), new Vector3(L - 0.14f, 0.08f, 0.03f));
            Caja(v, n, tm, new Vector3(0f, H - 0.09f, -P / 2 + 0.07f), new Vector3(L - 0.14f, 0.08f, 0.03f));
            foreach (float x in new[] { -L / 2 + 0.07f, L / 2 - 0.07f })
                Caja(v, n, tm, new Vector3(x, 0.12f, 0f), new Vector3(0.04f, 0.03f, P - 0.14f));
            Caja(v, n, tm, new Vector3(0f, 0.12f, 0f), new Vector3(L - 0.14f, 0.03f, 0.04f));
            Caja(v, n, tt, new Vector3(0f, H + 0.003f, 0f), new Vector3(L + 0.06f, 0.006f, 0.5f));
            Caja(v, n, tt, new Vector3(-(L / 2 + 0.03f), H - 0.12f, 0f), new Vector3(0.006f, 0.24f, 0.5f));
            Caja(v, n, tt, new Vector3(L / 2 + 0.03f, H - 0.12f, 0f), new Vector3(0.006f, 0.24f, 0.5f));
            mallaMesa = new Mesh { name = "mesa expositor" };
            mallaMesa.SetVertices(v); mallaMesa.SetNormals(n);
            mallaMesa.subMeshCount = 2;
            mallaMesa.SetTriangles(tm, 0); mallaMesa.SetTriangles(tt, 1);
            mallaMesa.RecalculateBounds();
            Material madera = MaterialLibro(null); madera.color = new Color(0.30f, 0.18f, 0.10f);
            if (madera.HasProperty("_Glossiness")) madera.SetFloat("_Glossiness", 0.35f);
            Material tapete = MaterialLibro(null); tapete.color = new Color(0.42f, 0.07f, 0.07f);
            matsMesa = new[] { madera, tapete };
            return mallaMesa;
        }

        private static void RecolocarPuesto(Puesto t)
        {
            if (t.Hecho == null) return;
            t.Hecho.transform.localPosition = t.Pos.Value;
            t.Hecho.transform.localRotation = Quaternion.Euler(t.Giro.Value);
        }

        public static string CarpetaCuadros()
        {
            return Path.Combine(Path.Combine(Application.persistentDataPath, "BooksAndPaints"), "slot" + SaveSlots.currentSlot);
        }

        // ---------------- Pruebas (solo Debug) ----------------
#if DEBUG
        // F8: un caballete delante de ti y un lienzo al lado
        private IEnumerator CrearDePrueba()
        {
            Camera cam = Camera.main;
            if (cam == null || !registrados) yield break;
            Vector3 delante = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 derecha = Vector3.Cross(Vector3.up, delante);
            Vector3 sitio = cam.transform.position + delante * 1.6f;
            Quaternion giro = Quaternion.LookRotation(-delante, Vector3.up);   // el frente del caballete hacia ti
            yield return CrearObjeto(IndiceCaballete, sitio, giro);
            yield return CrearObjeto(IndiceLienzo, sitio + derecha * 0.9f + Vector3.up * 0.3f, giro);
            Logger.LogInfo("PRUEBA: caballete y lienzo creados delante de ti");
        }

        private IEnumerator CrearObjeto(int indice, Vector3 pos, Quaternion giro)
        {
            GameObject g = Instantiate(PrefabsDirectory.instance.directory[indice], pos, giro);
            ShipItem si = g.GetComponent<ShipItem>();
            si.sold = true;
            SaveablePrefab sp = g.GetComponent<SaveablePrefab>();
            MethodInfo registrar = AccessTools.Method(typeof(SaveablePrefab), "RegisterToSave");
            if (sp != null && registrar != null && registrar.GetParameters().Length == 0) { sp.Start(); registrar.Invoke(sp, null); }   // Start antes de apuntarlo: si el juego guarda en este mismo instante, el objeto ya esta preparado (aviso de JohnGilb)
            for (int i = 0; i < 30 && si.itemRigidbodyC == null; i++) yield return new WaitForFixedUpdate();
        }

        // F10: escribe en el log lo que miras (para colocar las tiendas)
        private void Localizar()
        {
            Camera cam = Camera.main;
            RaycastHit g;
            if (cam != null && Physics.Raycast(cam.transform.position, cam.transform.forward, out g, 20f, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform raiz = g.transform.root;
                // Si apuntas al terreno (es del mar, no de la isla), la posicion se da respecto a la isla mas cercana
                if (!raiz.name.Contains("scenery"))
                {
                    float mejor = float.MaxValue;
                    for (int k = 0; k < SceneManager.sceneCount; k++)
                        foreach (GameObject c in SceneManager.GetSceneAt(k).GetRootGameObjects())
                            if (c.name.Contains("scenery") && Vector3.Distance(c.transform.position, g.point) < mejor) { mejor = Vector3.Distance(c.transform.position, g.point); raiz = c.transform; }
                }
                Vector3 l = raiz.InverseTransformPoint(g.point);
                float giro = Mathf.Repeat((Quaternion.Inverse(raiz.rotation) * Quaternion.LookRotation(-Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up))).eulerAngles.y, 360f);
                Logger.LogInfo("LOCALIZAR: escena '" + raiz.gameObject.scene.name + "', raiz '" + raiz.name + "', objeto '" + g.transform.name +
                    "', punto (" + l.x.ToString("F3") + ", " + l.y.ToString("F3") + ", " + l.z.ToString("F3") + "), giro mirandote " + giro.ToString("F0"));
                Aviso("Apuntado en el log: " + raiz.name);
            }
        }
#endif
    }

    // ======================= El caballete =======================
    public class CaballeteItem : ShipItem
    {
        public static readonly List<CaballeteItem> Todos = new List<CaballeteItem>();
        public LienzoItem lienzo;
        private float desde, empezo = -1f, proxima;
        private static FieldInfo campoAtt;
        public bool Libre { get { return sold && lienzo == null && held == null; } }

        private void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        private void OnDisable() { Todos.Remove(this); }

        // El caballete siempre queda de pie: al soltarlo se endereza mirandote y solo puede girar sobre si mismo
        // (sin esto, sin un mod para girar objetos, era casi imposible dejarlo derecho; y tumbado se metia en el suelo)
        private bool llevado = true;
        private void DePie(Transform yo)
        {
            Rigidbody rb = yo.GetComponent<Rigidbody>();
            if (rb == null) return;
            if (held != null) { llevado = true; rb.constraints = RigidbodyConstraints.None; return; }
            if (llevado)
            {
                llevado = false;
                // Se queda tal como lo tenias en la mano, solo que enderezado (el giro sobre si mismo lo eliges tu)
                Vector3 arriba = yo.parent != null ? yo.parent.up : Vector3.up;   // en un barco: derecho respecto a la cubierta
                Quaternion derecho = Quaternion.FromToRotation(yo.up, arriba) * yo.rotation;
                rb.rotation = derecho; yo.rotation = derecho;
                rb.angularVelocity = Vector3.zero;
            }
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        // Con un lienzo en la mano, clic en el caballete: lo pone
        public override bool OnItemClick(PickupableItem heldItem)
        {
            LienzoItem l = heldItem as LienzoItem;
            if (l == null || !Libre || l.itemRigidbodyC == null) return base.OnItemClick(heldItem);
            lienzo = l; desde = Time.time;
            return true;   // el juego lo suelta de la mano; nosotros lo colocamos
        }

        private static void Sujetar(ShipItem s, bool si)
        {
            if (s == null || s.itemRigidbodyC == null) return;
            if (campoAtt == null) campoAtt = s.itemRigidbodyC.GetType().GetField("attached", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (campoAtt != null) campoAtt.SetValue(s.itemRigidbodyC, si);
            if (si) { Rigidbody r = s.itemRigidbodyC.GetComponent<Rigidbody>(); if (r != null) { r.velocity = Vector3.zero; r.angularVelocity = Vector3.zero; } }
        }

        private Vector3 SitioLienzo(Transform yo) { return yo.TransformPoint(Plugin.LienzoPos.Value); }

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            if (!sold || itemRigidbodyC == null) return;
            if (empezo < 0f) empezo = Time.time;
            Transform yo = itemRigidbodyC.transform;
            DePie(yo);
            if (held != null) { if (lienzo != null) { Sujetar(lienzo, false); lienzo = null; } return; }   // te llevas el caballete: el lienzo se cae
            if (lienzo != null)
            {
                if (lienzo.held != null && Time.time - desde > 0.4f) { Sujetar(lienzo, false); lienzo = null; return; }   // lo has cogido
                if (lienzo.held != null || lienzo.itemRigidbodyC == null) return;   // aun se esta soltando de la mano
                Sujetar(lienzo, true);
                Transform t = lienzo.itemRigidbodyC.transform;
                t.position = SitioLienzo(yo);
                t.rotation = yo.rotation * Quaternion.Euler(Plugin.LienzoGiro.Value);
                return;
            }
            // Al cargar la partida: durante unos segundos busca el lienzo que tenia puesto (antes de que se caiga)
            if (Time.time - empezo < 6f && Time.time >= proxima)
            {
                proxima = Time.time + 0.1f;
                Vector3 sitio = SitioLienzo(yo);
                foreach (LienzoItem l in LienzoItem.Todos)
                {
                    if (l == null || !l.sold || l.held != null || l.itemRigidbodyC == null) continue;
                    if (Vector3.Distance(l.itemRigidbodyC.transform.position, sitio) > 0.3f) continue;
                    bool ocupado = false;
                    foreach (CaballeteItem c in Todos) if (c != this && c.lienzo == l) ocupado = true;
                    if (ocupado) continue;
                    lienzo = l; desde = Time.time;
                    break;
                }
            }
        }
    }

    // ======================= El lienzo =======================
    public class LienzoItem : ShipItem
    {
        public static readonly List<LienzoItem> Todos = new List<LienzoItem>();
        public Texture2D tex;
        public Color32[] px;
        private SaveablePrefab sp;
        private bool intentado, mapa;
        private Material matPintura;
        private Transform malla;
        private Vector3 origen, ejeU, ejeV, normal;   // en la malla: donde esta la esquina (0,0) del cuadro y sus lados
        private int[] triPintura; private Vector3[] vertPintura; private Vector2[] uvPintura;   // la cara pintada, triangulo a triangulo

        public int Id { get { if (sp == null) sp = GetComponent<SaveablePrefab>(); return sp != null ? sp.instanceId : 0; } }
        private string Ruta() { return Path.Combine(Plugin.CarpetaCuadros(), Id + ".png"); }

        private void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        private void OnDisable() { Todos.Remove(this); }

        // Con el lienzo en la mano se puede "apuntar" a un caballete libre para ponerlo
        public override bool AllowOnItemClick(GoPointerButton apuntado)
        {
            CaballeteItem c = apuntado as CaballeteItem;
            if (c != null && c.Libre) return true;
            return base.AllowOnItemClick(apuntado);
        }

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            if (!intentado && sold && Id != 0) { intentado = true; if (File.Exists(Ruta())) Preparar(); }   // si tiene cuadro guardado, se ve
        }

        // Crea su textura (la del archivo guardado, o tela en blanco) y la pone en la cara de delante
        public bool Preparar()
        {
            if (!PrepararMapa()) return false;
            if (tex == null)
            {
                tex = new Texture2D(Plugin.Ancho, Plugin.Alto, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                bool cargado = false;
                if (Id != 0 && File.Exists(Ruta()))
                {
                    try
                    {
                        bool leido = tex.LoadImage(File.ReadAllBytes(Ruta()));
                        if (leido && (tex.width != Plugin.Ancho || tex.height != Plugin.Alto)) tex = Agrandar(tex);   // cuadro de antes, mas pequeno
                        cargado = leido && tex.width == Plugin.Ancho && tex.height == Plugin.Alto;
                    }
                    catch (System.Exception e) { Plugin.Log.LogWarning("LIENZO: no he podido leer " + Ruta() + ": " + e.Message); }
                    if (!cargado) tex.Resize(Plugin.Ancho, Plugin.Alto, TextureFormat.RGBA32, false);
                }
                if (cargado) px = tex.GetPixels32();
                else
                {
                    px = new Color32[Plugin.Ancho * Plugin.Alto];
                    for (int i = 0; i < px.Length; i++) px[i] = Plugin.Base(i);
                    tex.SetPixels32(px);
                    tex.Apply(false);
                }
            }
            if (px == null) px = tex.GetPixels32();
            if (matPintura != null) { matPintura.mainTexture = tex; matPintura.color = Color.white; }
            return true;
        }

        // Un cuadro guardado con otro tamano (los de antes eran de 512x384): se pasa al tamano de ahora
        private static Texture2D Agrandar(Texture2D vieja)
        {
            vieja.filterMode = FilterMode.Bilinear;
            RenderTexture rt = RenderTexture.GetTemporary(Plugin.Ancho, Plugin.Alto, 0);
            Graphics.Blit(vieja, rt);
            RenderTexture antes = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D nueva = new Texture2D(Plugin.Ancho, Plugin.Alto, TextureFormat.RGBA32, false);
            nueva.wrapMode = TextureWrapMode.Clamp;
            nueva.ReadPixels(new Rect(0, 0, Plugin.Ancho, Plugin.Alto), 0, 0);
            nueva.Apply(false);
            RenderTexture.active = antes;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(vieja);
            return nueva;
        }

        // Modo foto: la vista que se calca, guardada con el lienzo
        private string RutaFoto() { return Path.Combine(Plugin.CarpetaCuadros(), Id + "_foto.png"); }
        private int fotoMirada = -1;   // -1 = sin mirar, 0 = no tiene, 1 = tiene (para no mirar el disco a cada rato)
        public bool TieneFoto()
        {
            if (Id == 0) return false;
            if (fotoMirada < 0) fotoMirada = File.Exists(RutaFoto()) ? 1 : 0;
            return fotoMirada == 1;
        }
        public void GuardarFoto(Texture2D f)
        {
            if (f == null || Id == 0) return;
            try { Directory.CreateDirectory(Plugin.CarpetaCuadros()); File.WriteAllBytes(RutaFoto(), f.EncodeToPNG()); fotoMirada = 1; }
            catch (System.Exception e) { Plugin.Log.LogWarning("LIENZO: no he podido guardar la foto: " + e.Message); }
        }
        public Texture2D CargarFoto()
        {
            try
            {
                Texture2D f = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (f.LoadImage(File.ReadAllBytes(RutaFoto()))) return f;
                Object.Destroy(f);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("LIENZO: no he podido leer la foto: " + e.Message); }
            return null;
        }

        public void Guardar()
        {
            if (tex == null || Id == 0) return;
            try
            {
                Directory.CreateDirectory(Plugin.CarpetaCuadros());
                File.WriteAllBytes(Ruta(), tex.EncodeToPNG());
                Plugin.Log.LogInfo("LIENZO: cuadro guardado en " + Ruta());
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("LIENZO: no he podido guardar el cuadro: " + e.Message); }
        }

        // Lee la cara "pintura" del modelo: su esquina (0,0) y hacia donde van el ancho y el alto del cuadro
        private bool PrepararMapa()
        {
            if (mapa) return true;
            MeshFilter mf = GetComponentInChildren<MeshFilter>();
            MeshRenderer mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || mf.sharedMesh == null) { Plugin.Log.LogError("LIENZO: no tiene malla"); return false; }
            Mesh m = mf.sharedMesh;
            if (!m.isReadable) { Plugin.Log.LogError("LIENZO: la malla no se puede leer (falta Read/Write en Unity)"); return false; }
            Material[] mats = mr.sharedMaterials;
            int sub = -1;
            for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name.StartsWith("pintura")) sub = i;
            if (sub < 0 || sub >= m.subMeshCount) { Plugin.Log.LogError("LIENZO: no encuentro la cara 'pintura'"); return false; }
            int[] tri = m.GetTriangles(sub);
            Vector3[] v = m.vertices; Vector2[] uv = m.uv;
            if (tri.Length < 3 || uv == null || uv.Length != v.Length) { Plugin.Log.LogError("LIENZO: la cara 'pintura' no tiene UV"); return false; }
            int io = tri[0], ia = tri[0], ib = tri[0];
            foreach (int k in tri)
            {
                if (uv[k].x + uv[k].y < uv[io].x + uv[io].y) io = k;
                if (uv[k].x - uv[k].y > uv[ia].x - uv[ia].y) ia = k;
                if (uv[k].y - uv[k].x > uv[ib].y - uv[ib].x) ib = k;
            }
            float du = uv[ia].x - uv[io].x, dv = uv[ib].y - uv[io].y;
            if (Mathf.Abs(du) < 0.01f || Mathf.Abs(dv) < 0.01f) { Plugin.Log.LogError("LIENZO: el UV de la cara 'pintura' no sirve"); return false; }
            ejeU = (v[ia] - v[io]) / du;
            ejeV = (v[ib] - v[io]) / dv;
            origen = v[io] - ejeU * uv[io].x - ejeV * uv[io].y;
            normal = Vector3.Cross(ejeU, ejeV).normalized;
            malla = mf.transform;
            triPintura = tri; vertPintura = v; uvPintura = uv;
            Material[] propios = mr.materials;   // copia de los materiales solo para este lienzo
            matPintura = propios[sub];
            mapa = true;
            return true;
        }

        // Donde toca un rayo (del raton) en el cuadro: coordenadas 0..1 del cuadro
        public bool RayoAUV(Ray r, out Vector2 uv, out Vector3 punto)
        {
            uv = Vector2.zero; punto = Vector3.zero;
            if (!PrepararMapa()) return false;
            // Exacto: el rayo contra los triangulos de la cara pintada, y el UV de ese punto de la malla
            if (triPintura != null)
            {
                Vector3 oL = malla.InverseTransformPoint(r.origin), dL = malla.InverseTransformDirection(r.direction);
                float mejor = float.MaxValue; bool toca = false;
                for (int k = 0; k + 2 < triPintura.Length; k += 3)
                {
                    int i0 = triPintura[k], i1 = triPintura[k + 1], i2 = triPintura[k + 2];
                    Vector3 a = vertPintura[i0], e1 = vertPintura[i1] - a, e2 = vertPintura[i2] - a;
                    Vector3 pv = Vector3.Cross(dL, e2);
                    float det = Vector3.Dot(e1, pv);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    float inv = 1f / det;
                    Vector3 tv = oL - a;
                    float bu = Vector3.Dot(tv, pv) * inv;
                    if (bu < 0f || bu > 1f) continue;
                    Vector3 qv = Vector3.Cross(tv, e1);
                    float bv = Vector3.Dot(dL, qv) * inv;
                    if (bv < 0f || bu + bv > 1f) continue;
                    float t = Vector3.Dot(e2, qv) * inv;
                    if (t <= 0f || t >= mejor) continue;
                    mejor = t; toca = true;
                    uv = uvPintura[i0] * (1f - bu - bv) + uvPintura[i1] * bu + uvPintura[i2] * bv;
                    punto = malla.TransformPoint(oL + dL * t);
                }
                return toca;
            }
            Plane plano = new Plane(malla.TransformDirection(normal), malla.TransformPoint(origen));
            float d;
            if (!plano.Raycast(r, out d)) return false;
            punto = r.GetPoint(d);
            Vector3 l = malla.InverseTransformPoint(punto) - origen;
            float u = Vector3.Dot(l, ejeU) / ejeU.sqrMagnitude, w = Vector3.Dot(l, ejeV) / ejeV.sqrMagnitude;
            uv = new Vector2(u, w);
            return u >= 0f && u <= 1f && w >= 0f && w <= 1f;
        }

        // El ancho entero del cuadro, en el mundo (para dibujar el tamano del pincel)
        public Vector3 EjeU() { return mapa ? malla.TransformVector(ejeU) : Vector3.right; }
    }
}
