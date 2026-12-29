using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace BibliotecaMod
{
    // ======================= El barril de náufrago =======================
    // De vez en cuando, navegando por mar abierto (lejos de las islas), aparece por delante un barrilito flotando
    // con un palo, un trapo rojo que ondea con el viento y un farol que se enciende de noche.
    // Dentro lleva un libro: uno de la colección de libros de mar ("Sea books", junto a la DLL) o, si el jugador
    // tiene cuadernos de otros jugadores en MyBooks/LogBooks, a veces uno de esos (nunca uno suyo).
    // Se coge como una caja; con el barril en la mano, clic derecho lo rompe: 4 trozos de lena (firewood) y el libro.
    public partial class Plugin
    {
        public const int IndiceBarril = 24810;
        public static GameObject PrefabBarril;
        public static ConfigEntry<float> BarrilProb, BarrilCada, BarrilDistMin, BarrilDistMax, BarrilSinIslas, BarrilBorrar, BarrilVelMin, BarrilCuaderno;
        public static ConfigEntry<float> BarrilFlotMin, BarrilFlotMax, BarrilManoDist, BarrilManoAlto, BarrilAltura;
        public const string PrefijoColeccion = "sea:";

        public static string CarpetaColeccion { get { return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Sea books"); } }
        public static string CarpetaCuadernosAjenos { get { return Path.Combine(CarpetaPropios, "LogBooks"); } }

        // El archivo guardado de un libro convertido -> su ruta en el disco
        public static string RutaLibro(string archivo)
        {
            if (archivo != null && archivo.StartsWith(PrefijoColeccion)) return Path.Combine(CarpetaColeccion, archivo.Substring(PrefijoColeccion.Length));
            return Path.Combine(CarpetaPropios, archivo);
        }

        private void ConfigurarBarril()
        {
            BarrilProb = Config.Bind("Castaway barrel", "Chance", 0.02f, new ConfigDescription("Chance (0-1) of finding a castaway barrel at each check while sailing in open sea", new AcceptableValueRange<float>(0f, 1f)));
            BarrilCada = Config.Bind("Castaway barrel", "Check every seconds", 300f, "Seconds between checks");
            BarrilCuaderno = Config.Bind("Castaway barrel", "Logbook chance", 0.5f, new ConfigDescription("If you have logbooks from other players in MyBooks/LogBooks: chance (0-1) that a barrel brings one of them instead of a sea book", new AcceptableValueRange<float>(0f, 1f)));
            BarrilDistMin = Fijo("Castaway barrel", "Min distance", 100f, "Minimum distance ahead of you (m)");
            BarrilDistMax = Fijo("Castaway barrel", "Max distance", 220f, "Maximum distance ahead of you (m)");
            BarrilSinIslas = Fijo("Castaway barrel", "No land radius", 400f, "No land may be closer than this to the barrel (m)");
            BarrilBorrar = Fijo("Castaway barrel", "Remove distance", 600f, "A barrel you leave behind disappears at this distance (m)");
            BarrilVelMin = Fijo("Castaway barrel", "Min speed", 1.5f, "Only while moving at least this fast (m/s)");
            BarrilFlotMin = Fijo("Castaway barrel", "Floater min", 1.1f, "How high it floats (game floater, low end)");
            BarrilFlotMax = Fijo("Castaway barrel", "Floater max", 1.6f, "How high it floats (game floater, high end)");
            BarrilManoDist = Fijo("Castaway barrel", "Hand distance", 1.1f, "Distance from the camera when held");
            BarrilManoAlto = Fijo("Castaway barrel", "Hand height", -0.9f, "Height when held");
            BarrilAltura = Fijo("Castaway barrel", "Model lift", 0.7f, "The game floats items about 1 m under their centre: the model is raised this much (m) so the barrel shows above the water");
#if DEBUG
            // Pruebas en F1: la altura del dibujo y lo que flota se aplican en directo a los barriles que ya estan en el mar
            BarrilAltura.SettingChanged += (o, e) =>
            {
                // la caja de choque tambien (la del objeto y la copia que lleva su cuerpo fisico), para que en cubierta no se hunda
                foreach (BarrilItem b in BarrilItem.Todos) b.MoverCaja(BarrilAltura.Value - BarrilItem.AlturaPuesta);
                Log.LogInfo("BARRIL: Model lift = " + BarrilAltura.Value + " (" + BarrilItem.Todos.Count + " barriles)");
            };
            System.EventHandler flot = (o, e) =>
            {
                foreach (BarrilItem b in BarrilItem.Todos)
                {
                    b.floaterMin = BarrilFlotMin.Value; b.floaterHeight = BarrilFlotMax.Value;
                    if (b.itemRigidbodyC != null) b.itemRigidbodyC.UpdateMass();
                }
                Log.LogInfo("BARRIL: floater " + BarrilFlotMin.Value + " / " + BarrilFlotMax.Value + " (" + BarrilItem.Todos.Count + " barriles)");
            };
            BarrilFlotMin.SettingChanged += flot; BarrilFlotMax.SettingChanged += flot;
#endif
            try { Directory.CreateDirectory(CarpetaCuadernosAjenos); } catch { }   // que el jugador encuentre donde meter los cuadernos de otros
            gameObject.AddComponent<BarrilesMar>();
        }

        // Llamado desde CargarPaquete con el barril del paquete
        private void PrepararBarril(GameObject go)
        {
            AjustarColores(go);
            // El juego exige que el objeto tenga un dibujo propio: la raiz del barril esta vacia (el dibujo va en sus piezas)
            // Sin malla (no dibuja nada), pero con los materiales del barril: el contorno al mirarlo (cakeslice) los recorre y
            // con la lista vacia o nula daba errores sin parar. El contorno se dibuja con la malla del barril (ver BarrilItem).
            if (go.GetComponent<Renderer>() == null)
            {
                go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                Transform cuerpo = go.transform.Find("barril");
                Renderer rc = cuerpo != null ? cuerpo.GetComponent<Renderer>() : null;
                if (rc != null) mr.sharedMaterials = rc.sharedMaterials;
            }
            // El juego deja el centro de los objetos flotando ~1 m bajo el agua: subimos el dibujo y la caja de choque
            Transform modelo = go.transform.Find("barril");
            if (modelo != null) modelo.localPosition += Vector3.up * BarrilAltura.Value;
            BoxCollider caja = go.GetComponent<BoxCollider>();
            if (caja != null) caja.center += Vector3.up * BarrilAltura.Value;
            BarrilItem.AlturaPuesta = BarrilAltura.Value;
            BarrilItem bi = go.AddComponent<BarrilItem>();
            if (bi == null) throw new System.Exception("no se ha podido poner BarrilItem");
            Preparar(bi, "castaway barrel", 30, 8f, BarrilManoDist.Value, BarrilManoAlto.Value, IndiceBarril);
            bi.floaterMin = BarrilFlotMin.Value;
            bi.floaterHeight = BarrilFlotMax.Value;
            bi.buoyancy = bi.mass * 1.6f;
            PrefabBarril = go;
        }

        // ---------------- Qué libro trae ----------------
        private static string RutaEncontrados() { return Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "BooksAndPaints"), "found_in_barrels.txt"); }

        private static HashSet<string> Encontrados()
        {
            HashSet<string> h = new HashSet<string>();
            try { if (File.Exists(RutaEncontrados())) foreach (string l in File.ReadAllLines(RutaEncontrados())) if (l.Trim().Length > 0) h.Add(l.Trim()); }
            catch { }
            return h;
        }

        private static void ApuntarEncontrado(string archivo)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(RutaEncontrados())); File.AppendAllText(RutaEncontrados(), archivo + "\n"); }
            catch (System.Exception e) { Log.LogWarning("BARRIL: no he podido apuntar " + archivo + ": " + e.Message); }
        }

        // Cuadernos de otros jugadores: .epub de MyBooks/LogBooks con la marca de Books & Paints y otro número de jugador
        private static List<string> CuadernosAjenos()
        {
            List<string> l = new List<string>();
            try
            {
                string yo = EpubSalida.Jugador();
                // Los que has exportado tu (carpeta Exported logbooks): por su numero de cuaderno. Asi se reconocen tambien
                // los exportados antes de que el mod apuntara el jugador (1.1.0), que no llevan bnp:player
                HashSet<string> mios = new HashSet<string>();
                if (Directory.Exists(CarpetaExportados))
                    foreach (string f in Directory.GetFiles(CarpetaExportados, "*.epub"))
                    {
                        string id = IdCuaderno(Epub.Opf(f));
                        if (id != null) mios.Add(id);
                    }
                // en MyBooks/LogBooks, y tambien los que el jugador haya dejado sueltos en MyBooks
                List<string> archivos = new List<string>();
                if (Directory.Exists(CarpetaCuadernosAjenos)) archivos.AddRange(Directory.GetFiles(CarpetaCuadernosAjenos, "*.epub"));
                if (Directory.Exists(CarpetaPropios)) archivos.AddRange(Directory.GetFiles(CarpetaPropios, "*.epub"));
                foreach (string f in archivos)
                {
                    if (!EsCuadernoExportado(f)) continue;
                    string opf = Epub.Opf(f);
                    if (opf == null) continue;
                    System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(opf, "property=\"bnp:player\">([^<]*)<");
                    if (m.Success && yo.Length > 0 && m.Groups[1].Value.Trim() == yo) continue;   // es tuyo: no te sale a ti
                    string suId = IdCuaderno(opf);
                    if (suId != null && mios.Contains(suId)) continue;                              // tambien es tuyo (exportado por ti)
                    bool enLogBooks = Path.GetDirectoryName(f).TrimEnd('\\', '/').EndsWith("LogBooks");
                    l.Add(enLogBooks ? Path.Combine("LogBooks", Path.GetFileName(f)) : Path.GetFileName(f));
                }
            }
            catch (System.Exception e) { Log.LogWarning("BARRIL: no he podido mirar los cuadernos de otros: " + e.Message); }
            return l;
        }

        private static string IdCuaderno(string opf)
        {
            if (opf == null) return null;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(opf, "property=\"bnp:logbook-id\">([^<]*)<");
            return m.Success && m.Groups[1].Value.Trim().Length > 0 ? m.Groups[1].Value.Trim() : null;
        }

        private static List<string> LibrosColeccion()
        {
            List<string> l = new List<string>();
            try
            {
                if (Directory.Exists(CarpetaColeccion))
                    foreach (string f in Directory.GetFiles(CarpetaColeccion, "*.epub")) l.Add(PrefijoColeccion + Path.GetFileName(f));
            }
            catch (System.Exception e) { Log.LogWarning("BARRIL: no he podido mirar la colección: " + e.Message); }
            return l;
        }

        // Elige al azar, mejor uno que aún no hayas encontrado
        private static string AlAzar(List<string> lista, HashSet<string> vistos)
        {
            if (lista.Count == 0) return null;
            List<string> nuevos = lista.FindAll(x => !vistos.Contains(x));
            List<string> de = nuevos.Count > 0 ? nuevos : lista;
            return de[Random.Range(0, de.Count)];
        }

        public static string LibroDelBarril()
        {
            HashSet<string> vistos = Encontrados();
            List<string> ajenos = CuadernosAjenos();
            string a = null;
            if (ajenos.Count > 0 && Random.value < BarrilCuaderno.Value) a = AlAzar(ajenos, vistos);
            if (a == null) a = AlAzar(LibrosColeccion(), vistos);
            if (a == null && ajenos.Count > 0) a = AlAzar(ajenos, vistos);
            return a;
        }

        // La lena del juego (firewood, la que se mete en el fuego): los numeros 282 y 283, como al cortar con el hacha
        private static int Madera()
        {
            GameObject[] dir = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
            int i = Random.Range(282, 284);
            if (dir == null || i >= dir.Length || dir[i] == null || dir[i].GetComponent<ShipItem>() == null) { Log.LogWarning("BARRIL: no encuentro la lena del juego"); return -1; }
            return i;
        }

        private static IEnumerator Crear(int indice, Vector3 p, Quaternion giro, System.Action<ShipItem> listo)
        {
            GameObject g = Instantiate(PrefabsDirectory.instance.directory[indice], p, giro);
            ShipItem si = g.GetComponent<ShipItem>();
            si.sold = true;
            SaveablePrefab sp = g.GetComponent<SaveablePrefab>();
            MethodInfo registrar = AccessTools.Method(typeof(SaveablePrefab), "RegisterToSave");
            if (sp != null && registrar != null && registrar.GetParameters().Length == 0) { sp.Start(); registrar.Invoke(sp, null); }   // Start antes de apuntarlo: si el juego guarda en este mismo instante, el objeto ya esta preparado (aviso de JohnGilb)
#if DEBUG
            if (GuardarAlApuntar > 0 && SaveLoadManager.instance != null) { GuardarAlApuntar--; Log.LogInfo("PRUEBA GUARDADO: guardo en el mismo instante en que se apunta " + g.name); SaveLoadManager.instance.SaveGame(true); }
#endif
            for (int i = 0; i < 30 && si.itemRigidbodyC == null; i++) yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            listo(si);
        }

        // Para la puerta de otros mods (CastawayBarrels.SpawnGameItem)
        internal static IEnumerator CrearObjeto(int indice, Vector3 p, Quaternion giro, System.Action<ShipItem> listo)
        {
            GameObject[] dir = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
            if (dir == null || indice < 0 || indice >= dir.Length || dir[indice] == null || dir[indice].GetComponent<ShipItem>() == null)
            {
                Log.LogWarning("BARRIL: SpawnGameItem: no hay objeto del juego con el numero " + indice);
                yield break;
            }
            yield return Crear(indice, p, giro, listo);
        }

        // Rompe el barril: se hace pedazos (4 trozos de lena para el fuego) y sale el libro, ya convertido
        public IEnumerator RomperBarril(BarrilItem barril)
        {
            bool conLibro = barril.amount > 0.5f;
            barril.amount = 0f;
            Camera cam = Camera.main;
            // Donde se ve el barril, no su centro fisico: el juego hace flotar los objetos con el centro ~1 m bajo el agua y por eso
            // el dibujo va subido; usar el centro fisico dejaba la lena y el libro debajo de la cubierta, atravesando el casco
            Vector3 p = barril.CentroDibujo() + Vector3.up * 0.1f;
            Vector3 delante = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (UISoundPlayer.instance != null)
            {
                UISoundPlayer.instance.PlayUISound(UISounds.crateSealBreak, 1f, 0.75f);
                UISoundPlayer.instance.PlayUISound(UISounds.winchUnclick, 1f, 0.25f);   // el golpe de cortar lena con el hacha
                UISoundPlayer.instance.PlayBigItemDropSound();
            }
            // Esperamos al siguiente fotograma: el clic derecho llega desde el puntero del juego, que sigue usando el objeto
            // de la mano hasta el final de ese fotograma (soltarlo en ese momento le daba un error)
            yield return null;
            if (barril == null) yield break;
            // Primero se suelta de la mano (destruirlo en la mano tambien daba un error en el puntero del juego)
            if (barril.held != null) { try { barril.held.DropItem(); } catch (System.Exception e) { Log.LogWarning("BARRIL: soltar: " + e.Message); } }
            yield return null;
            try { AccessTools.Method(typeof(ShipItem), "DestroyItem").Invoke(barril, null); }
            catch { if (barril.itemRigidbodyC != null) Destroy(barril.itemRigidbodyC.gameObject); Destroy(barril.gameObject); }
            for (int k = 0; k < 4; k++)
            {
                int m = Madera();
                if (m < 0) break;
                Vector3 pm = p + Quaternion.Euler(0f, k * 90f + Random.Range(-25f, 25f), 0f) * Vector3.forward * 0.25f + Vector3.up * 0.1f * k;
                yield return Crear(m, pm, Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f), x => { });
            }
            if (!conLibro) { Log.LogInfo("BARRIL: roto (estaba vacio)"); yield break; }
            Quaternion haciaTi = Quaternion.LookRotation(delante, Vector3.up);
            // 1) El libro, siempre: de la colección o un cuaderno de otro jugador (como siempre)
            string texto = null;
            string archivo = LibroDelBarril();
            if (archivo != null)
            {
                ShipItem nuevo = null;
                yield return Crear(24806, p + Vector3.up * 0.2f, haciaTi, x => nuevo = x);
                LibroItem li = nuevo as LibroItem;
                if (li != null)
                {
                    li.Elegir(archivo, true);
                    ApuntarEncontrado(archivo);
                    string titulo = li.Datos != null ? li.Datos.Nombre : Path.GetFileNameWithoutExtension(archivo);
                    bool cuaderno = li.Datos != null && li.Datos.CuadernoExportado;
                    texto = (cuaderno ? "a logbook! \"" : "\"") + titulo + "\"";
                    Log.LogInfo("BARRIL: roto, trae " + archivo);
                }
            }
            // 2) Ademas, a veces, lo que hayan apuntado otros mods (la "puerta", ver BooksAndPaints.CastawayBarrels),
            //    un poco a un lado para que no caiga encima del libro
            List<string> extras = BooksAndPaints.CastawayBarrels.Sortear(p + Vector3.up * 0.35f + Quaternion.Euler(0f, 90f, 0f) * delante * 0.3f, haciaTi);
            foreach (string x in extras) if (x.Length > 0) texto = texto == null ? x : texto + " and " + x;
            if (texto == null) { Aviso("The barrel was empty... (no books in the Sea books folder)"); yield break; }
            aviso = "Inside the barrel: " + texto;
            avisoHasta = Time.time + 6f;
        }

#if DEBUG
        // Insert: un barril delante de ti
        public static void BarrilDePrueba() { if (BarrilesMar.Instancia != null) BarrilesMar.Instancia.Intentar(true); }
        // Solo pruebas (Shift + Insert): guarda la partida en el mismo instante en que se apunta el barril, y otra vez al romperlo
        public static int GuardarAlApuntar;
        public static void BarrilGuardando() { GuardarAlApuntar = 2; BarrilDePrueba(); }
        // Ctrl+Insert: hace como si otro mod hubiese apuntado su botin (probabilidad 0.75: sale 3 de cada 4 veces); otra vez lo quita
        private static bool botinPrueba;
        public static void BotinDePrueba()
        {
            botinPrueba = !botinPrueba;
            if (botinPrueba)
                BooksAndPaints.CastawayBarrels.AddLoot("prueba", 0.75f, (pos, giro) =>
                {
                    BooksAndPaints.CastawayBarrels.SpawnGameItem(282, pos, giro, si => Log.LogInfo("BARRIL: botin de prueba listo: " + si.name));
                    return "test loot from another mod";
                });
            else BooksAndPaints.CastawayBarrels.RemoveLoot("prueba");
            Instancia.AvisoLargo(botinPrueba ? "Test loot ON (Ctrl+Insert to turn off)" : "Test loot OFF");
        }
#endif
    }

    // ======================= Los barriles en el mar =======================
    public class BarrilesMar : MonoBehaviour
    {
        public static BarrilesMar Instancia;
        private readonly List<BarrilItem> flotando = new List<BarrilItem>();
        private readonly Dictionary<BarrilItem, float> lejosDesde = new Dictionary<BarrilItem, float>();
        private Vector3 posAnterior, rumbo = Vector3.forward;
        private float tAnterior, velocidad, proximaTirada = -1f;

        private void Awake() { Instancia = this; }

        private void Update()
        {
            Camera cam = Camera.main;
            if (cam == null || !GameState.playing || GameState.currentlyLoading) return;
            if (proximaTirada < 0f) proximaTirada = Time.time + Plugin.BarrilCada.Value;
            if (Time.time - tAnterior > 2f)
            {
                Vector3 d = cam.transform.position - posAnterior; d.y = 0f;
                float v = d.magnitude / Mathf.Max(0.01f, Time.time - tAnterior);
                if (v < 60f) { velocidad = v; if (d.sqrMagnitude > 0.04f) rumbo = d.normalized; }   // más de 60 m/s = salto del mundo
                posAnterior = cam.transform.position; tAnterior = Time.time;
            }
            Vigilar(cam);
            if (Time.time >= proximaTirada)
            {
                proximaTirada = Time.time + Mathf.Max(10f, Plugin.BarrilCada.Value);
                Intentar(false);
            }
        }

        public void Intentar(bool forzar)
        {
            Camera cam = Camera.main;
            if (cam == null || Plugin.PrefabBarril == null) return;
            if (!forzar)
            {
                if (velocidad < Plugin.BarrilVelMin.Value) return;
                if (flotando.Count > 0) return;   // ya hay uno esperando
                if (Random.value > Plugin.BarrilProb.Value) return;
            }
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * rumbo;
            if (forzar) dir = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            float dist = forzar ? 20f : Random.Range(Plugin.BarrilDistMin.Value, Plugin.BarrilDistMax.Value);
            Vector3 p = cam.transform.position + dir * dist; p.y = 1f;
            if (!forzar && !MarAbierto(p)) { Plugin.Log.LogInfo("BARRIL: tocaba, pero hay tierra cerca"); return; }
            Plugin.Log.LogInfo("BARRIL: aparece a " + dist.ToString("F0") + " m" + (forzar ? " (prueba)" : ""));
            StartCoroutine(Crear(p));
        }

        // Mar abierto: ni en el punto ni a su alrededor hay nada sólido por encima del agua
        private bool MarAbierto(Vector3 p)
        {
            for (int k = 0; k <= 8; k++)
            {
                Vector3 q = p;
                if (k > 0) q += Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * Plugin.BarrilSinIslas.Value;
                RaycastHit h;
                if (Physics.Raycast(new Vector3(q.x, 400f, q.z), Vector3.down, out h, 600f, ~0, QueryTriggerInteraction.Ignore) && h.point.y > -4f)
                    return false;
            }
            return true;
        }

        private IEnumerator Crear(Vector3 p)
        {
            GameObject g = Instantiate(PrefabsDirectory.instance.directory[Plugin.IndiceBarril], p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            BarrilItem b = g.GetComponent<BarrilItem>();
            b.sold = true;
            b.amount = 1f;   // lleva libro
            SaveablePrefab sp = g.GetComponent<SaveablePrefab>();
            MethodInfo registrar = AccessTools.Method(typeof(SaveablePrefab), "RegisterToSave");
            if (sp != null && registrar != null && registrar.GetParameters().Length == 0) { sp.Start(); registrar.Invoke(sp, null); }   // Start antes de apuntarlo: si el juego guarda en este mismo instante, el objeto ya esta preparado (aviso de JohnGilb)
#if DEBUG
            if (Plugin.GuardarAlApuntar > 0 && SaveLoadManager.instance != null) { Plugin.GuardarAlApuntar--; Plugin.Log.LogInfo("PRUEBA GUARDADO: guardo en el mismo instante en que se apunta " + g.name); SaveLoadManager.instance.SaveGame(true); }
#endif
            for (int i = 0; i < 30 && b.itemRigidbodyC == null; i++) yield return new WaitForFixedUpdate();
            flotando.Add(b);
            new GameObject("BooksAndPaints brillo del barril").AddComponent<BrilloBarril>().barril = b;
        }

        private void Vigilar(Camera cam)
        {
            for (int i = flotando.Count - 1; i >= 0; i--)
            {
                BarrilItem b = flotando[i];
                if (b == null || b.held != null || b.amount < 0.5f) { flotando.RemoveAt(i); if (b != null) lejosDesde.Remove(b); continue; }   // ya es tuyo
                float dist = Vector3.Distance(b.transform.position, cam.transform.position);
                if (dist > Plugin.BarrilBorrar.Value)
                {
                    if (!lejosDesde.ContainsKey(b)) lejosDesde[b] = Time.time;
                    if (Time.time - lejosDesde[b] > 5f)   // lejos de verdad (no un salto momentáneo del mundo)
                    {
                        Plugin.Log.LogInfo("BARRIL: lo dejas atrás y desaparece (a " + dist.ToString("F0") + " m)");
                        lejosDesde.Remove(b); flotando.RemoveAt(i);
                        try { AccessTools.Method(typeof(ShipItem), "DestroyItem").Invoke(b, null); }
                        catch { if (b.itemRigidbodyC != null) Destroy(b.itemRigidbodyC.gameObject); Destroy(b.gameObject); }
                    }
                }
                else lejosDesde.Remove(b);
            }
        }
    }

    // ======================= El barril =======================
    public class BarrilItem : ShipItem
    {
        public static readonly List<BarrilItem> Todos = new List<BarrilItem>();
        private void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        private void OnDisable() { Todos.Remove(this); }
        public static float AlturaPuesta;
        public Vector3 CentroDibujo() { return modelo != null ? modelo.position : transform.position + Vector3.up * AlturaPuesta; }
        private Vector3 cajaBase, cajaCuerpoBase; private bool cajasVistas;
        public void MoverCaja(float extra)
        {
            BoxCollider c = GetComponent<BoxCollider>();
            BoxCollider cc = itemRigidbodyC != null ? itemRigidbodyC.GetComponent<BoxCollider>() : null;
            if (!cajasVistas) { cajasVistas = true; if (c != null) cajaBase = c.center; if (cc != null) cajaCuerpoBase = cc.center; }
            if (c != null) c.center = cajaBase + Vector3.up * extra;
            if (cc != null) cc.center = cajaCuerpoBase + Vector3.up * extra;
        }   // lo que se subio el dibujo en el molde (en pruebas se puede cambiar en F1)
        private Transform modelo, trapo, farol, cristal;
        private Vector3 posModelo;
        // La tela: cada punto se mueve segun lo lejos que esta del palo (pegado al palo no se mueve)
        private Mesh tela;
        private Vector3[] tela0, telaAhora, telaNormal;
        private float[] telaDist, telaAlto;
        private float telaMax, telaFase, telaFuerza = 0.5f;
        private Quaternion baseModelo, baseTrapo, farolEnRaiz;
        private Vector3 ejeTrapo, dirTrapo;
        private Light luz;
        private Material luzVela;
        private bool listo, avisado, rompiendo, contorno;
        private float fase, giroViento, proximoLog, caida;
        private Vector3 posAnterior, velocidad;

        private static Transform Buscar(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform h in t) { Transform r = Buscar(h, n); if (r != null) return r; }
            return null;
        }

        private void Preparar()
        {
            listo = true;
            fase = Random.Range(0f, 100f);
            modelo = Buscar(transform, "barril"); trapo = Buscar(transform, "trapo"); farol = Buscar(transform, "farol"); cristal = Buscar(transform, "cristal");
            if (modelo != null && modelo != transform) { baseModelo = modelo.localRotation; posModelo = modelo.localPosition; } else modelo = null;
            ColocarCristal();
            CuerpoDelJuego();
            if (trapo != null)
            {
                baseTrapo = trapo.localRotation;
                ejeTrapo = trapo.parent.InverseTransformDirection(transform.up);   // el palo: el trapo gira alrededor de él
                Renderer r = trapo.GetComponent<Renderer>();
                Vector3 centro = r != null ? r.bounds.center : trapo.position;
                dirTrapo = transform.InverseTransformDirection(Vector3.ProjectOnPlane(centro - trapo.position, transform.up).normalized);
                PrepararTela();
            }
            if (farol != null) farolEnRaiz = Quaternion.Inverse(transform.rotation) * farol.rotation;
            if (cristal != null)
            {
                GameObject l = new GameObject("luz del farol");
                l.transform.SetParent(cristal, false);
                Renderer rc = cristal.GetComponent<Renderer>();
                if (rc != null) { l.transform.position = rc.bounds.center; luzVela = rc.material; }
                luz = l.AddComponent<Light>();
                luz.type = LightType.Point; luz.range = 7f; luz.intensity = 1.3f; luz.color = new Color(1f, 0.75f, 0.4f);
                luz.shadows = LightShadows.None;
                luz.enabled = false;
                if (luzVela != null) { luzVela.EnableKeyword("_EMISSION"); luzVela.SetColor("_EmissionColor", Color.black); }   // de día, apagado
            }
        }

        // El cristal salia del FBX fuera de su sitio (lio de Blender al emparentarlo con el farol): lo ponemos dentro del farol.
        // Sitio medido en Blender: el centro del cristal esta 3 cm hacia fuera del palo y 11 cm por debajo del atado.
        private static readonly Vector3 SitioCristal = new Vector3(0.0299f, -0.1107f, -0.004f);
        private void ColocarCristal()
        {
            if (cristal == null || farol == null || cristal.parent != farol) return;
            MeshFilter mf = cristal.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            Bounds b = mf.sharedMesh.bounds;
            if (cristal.localPosition.magnitude < 0.2f) return;   // ya esta bien puesto
            // De pie: el giro que deja su lado mas largo (el alto del cristal) en vertical
            Quaternion[] giros = { Quaternion.identity, Quaternion.Euler(90f, 0f, 0f), Quaternion.Euler(-90f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f) };
            Quaternion mejor = Quaternion.identity; float alto = -1f;
            foreach (Quaternion q in giros)
            {
                Vector3 t = q * b.size;
                if (Mathf.Abs(t.y) > alto + 0.001f) { alto = Mathf.Abs(t.y); mejor = q; }
            }
            cristal.localRotation = mejor;
            cristal.localPosition = SitioCristal - mejor * b.center;
        }

        // El cuerpo del barril con el aspecto de los barriles del juego: su malla y su material (duelas, aros de hierro),
        // encogidos a nuestro tamano. Nuestro barril de Blender queda oculto (si algo falla, se ve el nuestro).
        public const int BarrilDelJuego = 10;   // el barril de agua
        private Renderer cuerpo;
        private void CuerpoDelJuego()
        {
            if (modelo == null || PrefabsDirectory.instance == null) return;
            try
            {
                GameObject[] dir = PrefabsDirectory.instance.directory;
                if (BarrilDelJuego >= dir.Length || dir[BarrilDelJuego] == null) return;
                MeshFilter mfJ = dir[BarrilDelJuego].GetComponent<MeshFilter>() ?? dir[BarrilDelJuego].GetComponentInChildren<MeshFilter>();
                Renderer rJ = mfJ != null ? mfJ.GetComponent<Renderer>() : null;
                MeshFilter mfN = modelo.GetComponent<MeshFilter>();
                Renderer rN = modelo.GetComponent<Renderer>();
                if (mfJ == null || rJ == null || mfJ.sharedMesh == null || mfN == null || mfN.sharedMesh == null || rN == null) return;
                Bounds bJ = mfJ.sharedMesh.bounds, bN = mfN.sharedMesh.bounds;
                // Con el mismo giro que lleva en el juego (por si su malla viene tumbada) y encogido hasta tener nuestra altura
                GameObject g = new GameObject("cuerpo del juego");
                g.transform.SetParent(modelo, false);
                g.transform.localRotation = mfJ.transform.localRotation;
                Vector3 tamJ = Vector3.Scale(bJ.size, mfJ.transform.localScale);
                Vector3 tamJGirado = g.transform.localRotation * tamJ;
                float esc = bN.size.y / Mathf.Max(0.01f, Mathf.Abs(tamJGirado.y));
                g.transform.localScale = mfJ.transform.localScale * esc;
                g.AddComponent<MeshFilter>().sharedMesh = mfJ.sharedMesh;
                MeshRenderer mr = g.AddComponent<MeshRenderer>();
                mr.sharedMaterials = rJ.sharedMaterials;
                // centrado en el sitio del nuestro
                g.transform.localPosition = bN.center - g.transform.localRotation * Vector3.Scale(bJ.center, g.transform.localScale);
                rN.enabled = false;
                cuerpo = mr;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("BARRIL: no he podido ponerle el aspecto del barril del juego: " + e.Message); }
        }

        private void PrepararTela()
        {
            MeshFilter mf = trapo.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            if (!mf.sharedMesh.isReadable) { Plugin.Log.LogWarning("BARRIL: la malla del trapo no se puede leer (Read/Write): no ondeara como tela"); return; }
            tela = mf.mesh;   // copia solo para este barril
            tela.MarkDynamic();
            tela0 = tela.vertices;
            telaAhora = new Vector3[tela0.Length]; telaNormal = new Vector3[tela0.Length];
            telaDist = new float[tela0.Length]; telaAlto = new float[tela0.Length];
            Vector3 eje = trapo.InverseTransformDirection(transform.up).normalized;   // el palo, visto desde el trapo
            telaMax = 0.01f;
            for (int i = 0; i < tela0.Length; i++)
            {
                Vector3 v = tela0[i];
                float h = Vector3.Dot(v, eje);
                Vector3 radial = v - eje * h;
                float d = radial.magnitude;
                telaDist[i] = d; telaAlto[i] = h;
                telaNormal[i] = d > 0.0001f ? Vector3.Cross(eje, radial / d).normalized : Vector3.zero;
                if (d > telaMax) telaMax = d;
            }
        }

        // Olas que corren por la tela desde el palo hacia la punta, mas fuertes cuanto mas lejos del palo y cuanto mas viento
        private void Ondear(float t, float fuerza)
        {
            if (tela == null) return;
            Camera cam = Camera.main;
            if (cam != null && (cam.transform.position - trapo.position).sqrMagnitude > 120f * 120f) return;   // lejos: no se nota
            // La fuerza cambia poco a poco y la ola avanza sumando su velocidad (si se multiplicara el tiempo por la velocidad,
            // cada cambio de viento hacia saltar la ola y parecia que la tela se aceleraba de golpe)
            telaFuerza = Mathf.MoveTowards(telaFuerza, fuerza, Time.deltaTime * 0.2f);
            telaFase += Time.deltaTime * (3.5f + 2f * telaFuerza);
            float amp = 0.045f * telaFuerza;
            for (int i = 0; i < tela0.Length; i++)
            {
                float w = telaDist[i] / telaMax;
                float ola = Mathf.Sin(telaDist[i] * 16f - telaFase + telaAlto[i] * 5f) + 0.35f * Mathf.Sin(telaDist[i] * 27f - telaFase * 1.5f + telaAlto[i] * 11f);
                telaAhora[i] = tela0[i] + telaNormal[i] * (ola * amp * w * w);
            }
            tela.vertices = telaAhora;
            tela.RecalculateNormals();
            tela.RecalculateBounds();
        }

        // Siempre de pie (como el caballete): en el agua flota derecho y en cubierta no se tumba
        private bool llevado = true;
        private void DePie(Transform yo)
        {
            Rigidbody rb = yo.GetComponent<Rigidbody>();
            if (rb == null) return;
            if (held != null) { llevado = true; rb.constraints = RigidbodyConstraints.None; return; }
            if (llevado)
            {
                llevado = false;
                Vector3 arriba = yo.parent != null ? yo.parent.up : Vector3.up;
                Quaternion derecho = Quaternion.FromToRotation(yo.up, arriba) * yo.rotation;
                rb.rotation = derecho; yo.rotation = derecho;
                rb.angularVelocity = Vector3.zero;
            }
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        // Al mirarlo suelto: que diga que se puede romper
        public override void UpdateLookText()
        {
            base.UpdateLookText();
            if (sold && held == null && !rompiendo) lookText = amount > 0.5f ? "castaway barrel\nright click: break it open" : "castaway barrel";
        }

        public override void OnPickup()
        {
            base.OnPickup();
            if (sold && amount > 0.5f && !avisado && Plugin.Instancia != null)
            {
                avisado = true;
                Plugin.Instancia.AvisoLargo("Something knocks inside the barrel... (right click to break it open)");
            }
        }

        public override void OnAltActivate()
        {
            if (!sold) { base.OnAltActivate(); return; }
            // En la mano o mirandolo en el suelo / la cubierta: clic derecho lo rompe
            if (!rompiendo && Plugin.Instancia != null)
            {
                rompiendo = true;
                Plugin.Instancia.StartCoroutine(Plugin.Instancia.RomperBarril(this));
            }
        }

        public override void ExtraLateUpdate()
        {
            base.ExtraLateUpdate();
            if (!listo) Preparar();
            // El contorno blanco al mirarlo: que dibuje el cuerpo del barril (la raiz no tiene malla)
            if (!contorno && modelo != null)
            {
                cakeslice.Outline o = GetComponent<cakeslice.Outline>();
                Renderer r = cuerpo != null ? cuerpo : modelo.GetComponent<MeshRenderer>();
                if (o != null) { o.meshFilter = r.GetComponent<MeshFilter>(); o.meshRenderer = r; contorno = true; }
            }
            if (sold && itemRigidbodyC != null) DePie(itemRigidbodyC.transform);
            float t = Time.time + fase;
            // En el agua: suelto, sin barco debajo (los objetos sueltos van colgados del "mundo que se desplaza", no de un barco)
            bool enAgua = held == null && currentActualBoat == null && Mathf.Abs(transform.position.y) < 3f;
#if DEBUG
            if (modelo != null) modelo.localPosition = posModelo + Vector3.up * (Plugin.BarrilAltura.Value - AlturaPuesta);   // probar la altura en F1
#endif

            // El barril se mece un poco con las olas (solo el dibujo; la física lo mantiene derecho)
            if (modelo != null)
            {
                Quaternion mecer = enAgua ? Quaternion.Euler(Mathf.Sin(t * 0.9f) * 6f + Mathf.Sin(t * 2.1f) * 2f, 0f, Mathf.Sin(t * 0.7f + 1f) * 6f) : Quaternion.identity;
                modelo.localRotation = Quaternion.Slerp(modelo.localRotation, mecer * baseModelo, Time.deltaTime * 3f);
            }

            // El trapo apunta hacia donde va el viento y ondea
            if (trapo != null)
            {
                // El viento que nota la bandera: el del juego menos lo que se mueve el barril (en un barco navegando
                // cambia mucho). La velocidad se mide por lo que se desplaza; los saltos del mundo (enormes) no cuentan.
                Vector3 paso = transform.position - posAnterior; posAnterior = transform.position;
                if (Time.deltaTime > 0f && paso.magnitude / Time.deltaTime < 30f) velocidad = Vector3.Lerp(velocidad, paso / Time.deltaTime, Time.deltaTime * 2f);
                Vector3 viento = Wind.currentWind - velocidad; viento.y = 0f;
                if (viento.sqrMagnitude > 0.04f)
                {
                    Vector3 ahora = Vector3.ProjectOnPlane(transform.TransformDirection(dirTrapo), Vector3.up);
                    float objetivo = Vector3.SignedAngle(ahora, viento.normalized, Vector3.up);   // la bandera apunta hacia donde va el viento
                    giroViento = Mathf.Repeat(Mathf.LerpAngle(giroViento, objetivo, Time.deltaTime * 2f), 360f);
                }
#if DEBUG
                if (Time.time > proximoLog) { proximoLog = Time.time + 5f; Plugin.Log.LogInfo("BARRIL: viento " + viento.magnitude.ToString("F1") + " m/s, bandera girada " + giroViento.ToString("F0") + " grados"); }
#endif
                float fuerza = Mathf.Clamp(viento.magnitude / 25f, 0.08f, 1.3f);   // el viento del juego va de 0 a ~35
                float ondear = (Mathf.Sin(t * 2.3f) * 4f + Mathf.Sin(t * 5.3f) * 2f) * fuerza;   // poco: lo que ondea es la tela
                // Sin viento (o muy poco) el trapo cae colgando del palo; con viento se levanta y se estira
                float caido = Mathf.Lerp(72f, 0f, Mathf.InverseLerp(3f, 12f, viento.magnitude));
                caida = Mathf.Lerp(caida, caido, Time.deltaTime * 1.2f);
                Quaternion giro = Quaternion.AngleAxis(giroViento + ondear, transform.up);
                Vector3 fuera = Vector3.ProjectOnPlane(giro * transform.TransformDirection(dirTrapo), Vector3.up);
                Quaternion bajar = fuera.sqrMagnitude > 0.0001f ? Quaternion.AngleAxis(caida, Vector3.Cross(Vector3.up, fuera.normalized)) : Quaternion.identity;
                trapo.rotation = bajar * giro * (trapo.parent.rotation * baseTrapo);
                Ondear(t, fuerza);
            }

            // El farol cuelga derecho aunque el barril se meza, con un poco de vaivén
            if (farol != null)
            {
                Quaternion colgado = Quaternion.FromToRotation((transform.rotation * farolEnRaiz) * Vector3.up, Vector3.up) * (transform.rotation * farolEnRaiz);
                Quaternion vaiven = Quaternion.Euler(Mathf.Sin(t * 1.7f) * 5f, 0f, Mathf.Sin(t * 1.3f + 2f) * 5f);
                farol.rotation = Quaternion.Slerp(farol.rotation, vaiven * colgado, Time.deltaTime * 4f);
            }

            // De noche el farol se enciende
            if (luz != null && Sun.sun != null)
            {
                float h = Sun.sun.localTime;
                bool noche = h < 6.3f || h > 18.7f;
                if (luz.enabled != noche)
                {
                    luz.enabled = noche;
                    if (luzVela != null)
                    {
                        if (noche) { luzVela.EnableKeyword("_EMISSION"); luzVela.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.35f) * 1.5f); }
                        else luzVela.SetColor("_EmissionColor", Color.black);
                    }
                }
                if (noche) luz.intensity = 1.2f + Mathf.PerlinNoise(t * 3f, 0f) * 0.3f;   // la llama tiembla
            }
        }
    }
}

namespace BibliotecaMod
{
    // Para poder ver el barril de lejos (el juego deja de dibujar los objetos lejanos): de dia, de vez en cuando
    // (cada medio minuto o mas) un destello suave del sol en el farol; de noche, el resplandor calido del farol.
    // Va suelto en el mundo, no dentro del barril, para que se vea aunque el barril ya no se dibuje.
    public class BrilloBarril : MonoBehaviour
    {
        private static Material material;
        private static Mesh malla;
        public BarrilItem barril;
        private Renderer dibujo;
        private float proximo, inicio = -10f;
        private const float Duracion = 0.6f;

        private void Start()
        {
            if (material == null) CrearRecursos();
            gameObject.AddComponent<MeshFilter>().sharedMesh = malla;
            MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            dibujo = mr;
            dibujo.enabled = false;
            proximo = Time.time + Random.Range(5f, 15f);
        }

        private void LateUpdate()
        {
            if (barril == null) { Destroy(gameObject); return; }   // roto o borrado
            Camera cam = Camera.main;
            if (dibujo == null || cam == null) return;
            float y = barril.transform.position.y;
            bool enInventario = barril.itemRigidbodyC != null && barril.itemRigidbodyC.GetCurrentInventorySlot() != null;
            bool flota = barril.held == null && !enInventario && barril.currentActualBoat == null && y > -4f && y < 1.5f;
            if (!flota) { dibujo.enabled = false; return; }

            // a la altura del farol (el dibujo del barril va subido sobre su centro)
            Vector3 pos = barril.transform.position + Vector3.up * (Plugin.BarrilAltura.Value + 0.35f);
            float dist = Vector3.Distance(cam.transform.position, pos);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(pos - cam.transform.position, cam.transform.up);

            bool noche = Sun.sun != null && (Sun.sun.localTime < 6.3f || Sun.sun.localTime > 18.7f);
            float tam, alfa;
            Color color;
            if (noche)
            {
                if (dist < 15f) { dibujo.enabled = false; return; }   // de cerca ya se ve la luz de verdad
                float temblor = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 2.5f, 0f);
                tam = Mathf.Clamp(dist * 0.012f, 0.3f, 3.5f);
                alfa = 0.55f * temblor * Mathf.InverseLerp(15f, 40f, dist);
                color = new Color(1f, 0.72f, 0.38f, alfa);
            }
            else
            {
                // destello muy de vez en cuando (la botella de Message in a Bottle brilla cada 2-4 s; esto, unas 15 veces menos)
                if (Time.time >= proximo) { inicio = Time.time; proximo = Time.time + Random.Range(30f, 60f); }
                float t = (Time.time - inicio) / Duracion;
                if (t < 0f || t > 1f || dist < 25f) { dibujo.enabled = false; return; }
                float curva = Mathf.Sin(t * Mathf.PI);
                tam = Mathf.Clamp(0.8f + dist * 0.045f, 0.8f, 10f) * (0.5f + 0.5f * curva);
                alfa = 0.7f * curva;
                color = new Color(1f, 0.95f, 0.8f, alfa);
            }
            dibujo.enabled = true;
            transform.localScale = Vector3.one * tam;
            material.color = color;
        }

        // Un cuadrado con una estrella de 4 puntas difuminada (dibujada aqui, sin archivos de imagen)
        private static void CrearRecursos()
        {
            int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float x = (i - n / 2f + 0.5f) / (n / 2f), z = (j - n / 2f + 0.5f) / (n / 2f);
                    float r = Mathf.Sqrt(x * x + z * z);
                    float nucleo = Mathf.Clamp01(1f - r * 2.2f);
                    float rayos = Mathf.Clamp01(1f - Mathf.Abs(x) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(z)) +
                                  Mathf.Clamp01(1f - Mathf.Abs(z) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(x));
                    float a = Mathf.Clamp01(nucleo * nucleo + rayos * 0.8f + Mathf.Clamp01(1f - r) * 0.15f);
                    tex.SetPixel(i, j, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            material = new Material(Shader.Find("Sprites/Default"));
            material.mainTexture = tex;
            material.renderQueue = 3100;
            malla = new Mesh();
            malla.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            malla.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            malla.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            malla.RecalculateBounds();
        }
    }
}

// ======================= La "puerta" para otros mods =======================
// Para que otros mods (por ejemplo Chartroom, con sus cartas exportadas) metan sus cosas en los barriles de naufrago.
// Va en ingles y con un nombre facil porque la usaran otros modders.
namespace BooksAndPaints
{
    /// <summary>
    /// Lets other mods put their own loot inside Books &amp; Paints castaway barrels.
    /// Use it as a soft dependency (see the README): your mod keeps working without Books &amp; Paints.
    /// </summary>
    public static class CastawayBarrels
    {
        /// <summary>Goes up if this API ever changes.</summary>
        public const int ApiVersion = 1;

        private class Botin { public string Id; public System.Func<float> Peso; public System.Func<UnityEngine.Vector3, UnityEngine.Quaternion, string> Crear; }
        private static readonly System.Collections.Generic.List<Botin> botines = new System.Collections.Generic.List<Botin>();

        /// <summary>
        /// Adds (or replaces, if the id already exists) loot that can come out of a castaway barrel.
        /// The barrel always gives its firewood and its book; your loot comes out as an extra.
        /// <para><paramref name="chance"/>: chance (0-1) that your loot also comes out when a barrel is opened. Asked every
        /// time, so it can change (for example return 0 when the player has nothing of yours to find).</para>
        /// <para><paramref name="spawn"/>: called when your loot comes out, with a position just above the opened barrel
        /// (a little to the side of the book) and a rotation facing the player. Spawn your item there (see
        /// <see cref="SpawnGameItem"/>) and return a short text for the notice, which reads
        /// "Inside the barrel: "Book title" and [your text]" (for example "a sea chart"). Return "" to add nothing to the notice,
        /// or null if you did not spawn anything.</para>
        /// </summary>
        public static void AddLoot(string id, System.Func<float> chance, System.Func<UnityEngine.Vector3, UnityEngine.Quaternion, string> spawn)
        {
            if (string.IsNullOrEmpty(id) || chance == null || spawn == null) throw new System.ArgumentException("CastawayBarrels.AddLoot: id, chance and spawn are needed");
            RemoveLoot(id);
            botines.Add(new Botin { Id = id, Peso = chance, Crear = spawn });
            UnityEngine.Debug.Log("Books & Paints: '" + id + "' added loot to castaway barrels");   // log de Unity: funciona aunque el otro mod se apunte antes de que arranque el nuestro
        }

        /// <summary>Same as the other AddLoot, with a fixed chance (0-1).</summary>
        public static void AddLoot(string id, float chance, System.Func<UnityEngine.Vector3, UnityEngine.Quaternion, string> spawn)
        {
            AddLoot(id, () => chance, spawn);
        }

        /// <summary>Removes loot added with this id. Does nothing if it is not there.</summary>
        public static void RemoveLoot(string id) { botines.RemoveAll(b => b.Id == id); }

        /// <summary>
        /// Helper: spawns a game item (index in the game's PrefabsDirectory) as a bought item, registered to be saved with the game.
        /// <paramref name="ready"/> (optional) gets the item a moment later, once its physics are ready.
        /// </summary>
        public static void SpawnGameItem(int prefabIndex, UnityEngine.Vector3 position, UnityEngine.Quaternion rotation, System.Action<ShipItem> ready = null)
        {
            BibliotecaMod.Plugin.Instancia.StartCoroutine(BibliotecaMod.Plugin.CrearObjeto(prefabIndex, position, rotation, ready ?? (x => { })));
        }

        // Al romper un barril con libro: cada mod apuntado tira su dado (su probabilidad, 0-1) y, si le toca, saca lo suyo.
        // Devuelve los textos para el aviso. Si un mod falla, se apunta en el registro y se sigue con los demas.
        internal static System.Collections.Generic.List<string> Sortear(UnityEngine.Vector3 p, UnityEngine.Quaternion giro)
        {
            System.Collections.Generic.List<string> textos = new System.Collections.Generic.List<string>();
            UnityEngine.Vector3 lado = giro * UnityEngine.Vector3.right * 0.25f;
            foreach (Botin b in botines.ToArray())
            {
                try
                {
                    float prob = b.Peso();
                    if (float.IsNaN(prob) || prob <= 0f || UnityEngine.Random.value >= prob) continue;
                    string t = b.Crear(p + lado * textos.Count, giro);
                    if (t == null) { BibliotecaMod.Plugin.Log.LogInfo("BARRIL: '" + b.Id + "' no ha sacado nada"); continue; }
                    BibliotecaMod.Plugin.Log.LogInfo("BARRIL: ademas trae botin de '" + b.Id + "'");
                    textos.Add(t);
                }
                catch (System.Exception e) { BibliotecaMod.Plugin.Log.LogWarning("BARRIL: el botin de '" + b.Id + "' ha fallado: " + e); }
            }
            return textos;
        }
    }
}
