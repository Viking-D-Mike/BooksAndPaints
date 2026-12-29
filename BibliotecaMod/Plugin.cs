using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BibliotecaMod
{
    // BOOKS & PAINTS (de momento, la parte de pintura).
    //   Objetos: caballete (24800) y lienzo (24801), del paquete pintura_bundle. Se compran, se cogen y se dejan.
    //   Con un lienzo en la mano, clic en un caballete libre: se pone en el caballete.
    //   P  = pintar en el caballete que tienes delante (la vista se queda quieta y pintas con el raton).
    //   O  = modo foto: 1) encuadras; 2) O fija la vista y sale el lienzo semitransparente para calcar; 3) O termina.
    //   Cada lienzo guarda su cuadro en la carpeta de partidas: BooksAndPaints/slotN/<numero del lienzo>.png
    [BepInPlugin(ID, "Books & Paints", "1.3.1")]
    public partial class Plugin : BaseUnityPlugin
    {
        public const string ID = "vikingdmike.booksandpaints";

        public const int Ancho = 1024, Alto = 768;                 // puntos del lienzo (4:3); los cuadros viejos de 512x384 se agrandan al abrirlos
        public static readonly Color32 ColorLienzo = new Color32(236, 229, 212, 255);

        // Pigmentos de la epoca (siglos XVII-XVIII)
        private static readonly string[] nombres = {
            "Lead white", "Naples yellow", "Yellow ochre", "Red ochre", "Vermilion", "Madder lake", "Burnt sienna", "Burnt umber",
            "Ultramarine", "Prussian blue", "Indigo", "Smalt", "Green earth", "Verdigris", "Pearl grey", "Lamp black",
            "Gamboge", "Lead-tin yellow", "Sap green", "Malachite green" };
        private static readonly Color32[] colores = {
            new Color32(242, 237, 224, 255), new Color32(240, 205, 120, 255), new Color32(204, 158, 64, 255), new Color32(170, 80, 45, 255),
            new Color32(217, 51, 31, 255), new Color32(165, 30, 60, 255), new Color32(140, 70, 31, 255), new Color32(89, 66, 46, 255),
            new Color32(38, 56, 153, 255), new Color32(20, 45, 80, 255), new Color32(40, 40, 75, 255), new Color32(128, 173, 217, 255),
            new Color32(77, 107, 64, 255), new Color32(60, 140, 115, 255), new Color32(150, 150, 150, 255), new Color32(20, 20, 23, 255),
            new Color32(245, 185, 20, 255), new Color32(247, 226, 72, 255), new Color32(88, 140, 38, 255), new Color32(38, 150, 88, 255) };
        private float tono;   // -1 = mezclado con negro (mas oscuro), 0 = puro, 1 = mezclado con blanco (mas claro)
        private int colorB = -1;      // segundo pigmento para mezclar (-1 = ninguno)
        private float mezcla = 0.5f;  // 0 = todo el primero, 1 = todo el segundo
        private bool recogido;        // color cogido del cuadro con el cuentagotas
        private Color colorRecogido;
        private Color ColorBase()
        {
            if (recogido) return colorRecogido;
            if (colorB >= 0) return MezclarPigmentos(colores[color], colores[colorB], mezcla);
            return colores[color];
        }
        // Mezcla como pigmentos (rueda de pintor rojo-amarillo-azul), no como luces de pantalla:
        // azul + amarillo = verde, rojo + azul = violeta, y los opuestos (rojo + verde) se apagan hacia pardo.
        private static readonly float[] tonoPantalla = { 0f, 30f, 60f, 120f, 240f, 280f, 360f }, tonoPintor = { 0f, 60f, 120f, 180f, 240f, 300f, 360f };
        private static float Mapa(float h, float[] de, float[] a)
        {
            for (int i = 0; i < de.Length - 1; i++)
                if (h >= de[i] && h <= de[i + 1]) return a[i] + (h - de[i]) / (de[i + 1] - de[i]) * (a[i + 1] - a[i]);
            return h;
        }
        private static Color MezclarPigmentos(Color A, Color B, float t)
        {
            float ha, sa, va, hb, sb, vb;
            Color.RGBToHSV(A, out ha, out sa, out va);
            Color.RGBToHSV(B, out hb, out sb, out vb);
            float ra = Mapa(ha * 360f, tonoPantalla, tonoPintor) * Mathf.Deg2Rad, rb = Mapa(hb * 360f, tonoPantalla, tonoPintor) * Mathf.Deg2Rad;
            float x = (1f - t) * sa * Mathf.Cos(ra) + t * sb * Mathf.Cos(rb), y = (1f - t) * sa * Mathf.Sin(ra) + t * sb * Mathf.Sin(rb);
            float L = (1f - t) * sa + t * sb, mag = Mathf.Sqrt(x * x + y * y);
            float k = L > 0.0001f ? mag / L : 1f;   // 1 = colores vecinos; 0 = opuestos (se apagan)
            float h = mag > 0.0001f ? Mathf.Repeat(Mathf.Atan2(y, x) * Mathf.Rad2Deg, 360f) : Mapa(ha * 360f, tonoPantalla, tonoPintor);
            float v = ((1f - t) * va + t * vb) * (1f - 0.15f * (1f - k));
            return Color.HSVToRGB(Mapa(h, tonoPintor, tonoPantalla) / 360f, L * Mathf.Sqrt(k), v);
        }
        private Color ColorActual()
        {
            Color c = ColorBase();
            if (tono > 0f) return Color.Lerp(c, new Color(0.95f, 0.93f, 0.88f), tono * 0.8f);
            return Color.Lerp(c, new Color(0.08f, 0.08f, 0.09f), -tono * 0.8f);
        }
        private bool cercaCaballete, cercaConFoto;
        private float proximaCerca;

        private enum Modo { Nada, Caballete, Encuadrar, Calcar }
        // Herramientas: pincel de cerdas, dedo (difumina lo pintado), espatula (pintura espesa y plana), esponja (punteado)
        // y para dibujar: carboncillo y pastel (barras secas que se agarran al grano), goma (miga de pan) y tinta (plumilla).
        // Raspar es una espatula sin pintura: quita pintura con el filo de la hoja.
        private enum Herramienta { Pincel, Dedo, Raspar, Esponja, Cera, Carboncillo, Pastel, Goma, Tinta }
        private Herramienta herr = Herramienta.Pincel;
        private static readonly string[] nombresHerr = { "Brush", "Finger", "Scrape", "Sponge", "Wax", "Charcoal", "Pastel", "Eraser", "Ink" };
        private static readonly Color colorCarbon = new Color(0.13f, 0.12f, 0.12f);
        // El color con el que pinta la herramienta (el carboncillo es siempre negro; el pastel, del color de la paleta)
        private Color ColorHerramienta()
        {
            if (herr == Herramienta.Carboncillo) return colorCarbon;
            return ColorActual();
        }
        private float semillaTrazo;
        // Angulo de la hoja de la espatula: automatico (atravesada al movimiento) o fijo (Shift + rueda lo gira)
        private bool hojaFija;
        private float anguloHoja;   // grados: hacia donde apunta el lado largo de la hoja, sobre el lienzo
        private bool EsEspatula() { return herr == Herramienta.Raspar; }
        // Lado largo de la hoja y direccion en la que "corta", sobre el lienzo
        private void Hoja(out Vector2 largo, out Vector2 dir)
        {
            if (hojaFija) { float r = anguloHoja * Mathf.Deg2Rad; largo = new Vector2(Mathf.Cos(r), Mathf.Sin(r)); dir = new Vector2(largo.y, -largo.x); }
            else { dir = dirTrazo; largo = new Vector2(-dirTrazo.y, dirTrazo.x); }
        }   // para que cada pasada de espatula tenga sus propias vetas
        private Color[] parche;   // dedo: la pintura fresca que arrastra
        private int parcheR = -1;
        private Modo modo = Modo.Nada;

        private LienzoItem actual;         // el lienzo que estas pintando
        private CaballeteItem caballeteActual;
        private Texture2D tex;
        private Color32[] px;
        private bool sucio, trazando;
        private Vector2 ultimo;
        private int color = 8;
        private float radio = 12f;
        // Suavizado del trazo: la punta sigue al raton con un poco de retraso y se comen los temblores de la mano
        private float suavizado = 0.06f;   // segundos (0 = sin suavizar)
        private Vector2 suave;
        private float recorrido, velocidad;   // tinta: lo que lleva el trazo (para afinarlo) y lo rapido que va
        // Pincel de cerdas: cada cerda deja su raya; la pintura se va gastando a lo largo del trazo (al final
        // solo pinta en los relieves de la tela, como pincel seco o cera) y se mezcla un poco con lo de debajo.
        public static float[] grano;                 // relieve de la tela del lienzo (0..1), igual para todos
        private Vector2 dirTrazo = Vector2.right;
        private float carga;
        private Color colorPincel;
        private readonly float[] cerdaLado = new float[32], cerdaFuerza = new float[32];
        private int cerdas;
        private float opacidadCalco = 0.4f;          // modo foto: lo opaco que se ve el lienzo encima de la vista
        private GUIStyle estilo;
        private Texture2D foto;       // modo foto: la vista guardada que se calca
        private bool capturando;

        // Modo foto: hace una foto de lo que hay dentro del marco (sin nuestro dibujo encima), la guarda con el lienzo
        // y empieza a calcar sobre ella. Asi se puede seguir calcando la misma vista en cualquier sitio.
        private IEnumerator FijarVista()
        {
            capturando = true;
            yield return new WaitForEndOfFrame();
            try
            {
                Rect m = Marco();
                int w = Mathf.RoundToInt(m.width), h = Mathf.RoundToInt(m.height);
                Texture2D grande = new Texture2D(w, h, TextureFormat.RGB24, false);
                grande.ReadPixels(new Rect(m.x, Screen.height - m.yMax, w, h), 0, 0);
                grande.Apply(false);
                // a 1024 x 768 como mucho: de sobra para calcar y ocupa poco
                int fw = Mathf.Min(w, 1024), fh = Mathf.RoundToInt(fw * (float)h / w);
                RenderTexture rt = RenderTexture.GetTemporary(fw, fh, 0);
                Graphics.Blit(grande, rt);
                RenderTexture antes = RenderTexture.active;
                RenderTexture.active = rt;
                if (foto != null) Destroy(foto);
                foto = new Texture2D(fw, fh, TextureFormat.RGB24, false);
                foto.ReadPixels(new Rect(0, 0, fw, fh), 0, 0);
                foto.Apply(false);
                RenderTexture.active = antes;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(grande);
                if (actual != null) actual.GuardarFoto(foto);
            }
            catch (System.Exception ex) { Logger.LogWarning("PINTURA: no he podido hacer la foto: " + ex.Message); }
            capturando = false;
            if (modo == Modo.Encuadrar) { modo = Modo.Calcar; MouseLook.ToggleMouseLookAndCursor(false); }
        }
        private string aviso; private float avisoHasta;
        private LibroItem ultimoLeido; private float ayudaLecturaHasta;
        private void Aviso(string t) { aviso = t; avisoHasta = Time.time + 3f; Logger.LogInfo("PINTURA: " + t); }
        public static Plugin Instancia;
        public void AvisoLargo(string t) { aviso = t; avisoHasta = Time.time + 6f; }

        private void Awake()
        {
            Log = Logger;
#if DEBUG
            // Prueba de la puerta del logbook (como si fuera el mod de Dixie): apunta en el log lo que recibiria
            BooksAndPaints.Logbooks.PhotoTaken += f =>
            {
                Log.LogInfo("PUERTA LOGBOOK: foto del logbook " + f.LogbookId + ", dibujo " + f.Sketch + ", pagina " + f.Page + ", recuadro " + f.ScreenRect +
                            ", " + (f.AutoSketch ? "Sketch" : "Trace") + ", camara " + (f.Camera != null ? f.Camera.name + " en " + f.Camera.transform.position : "ninguna"));
                BooksAndPaints.Logbooks.PageInfo pg = BooksAndPaints.Logbooks.GetPage(f.LogbookId, f.Page);
                string dib = ""; foreach (BooksAndPaints.Logbooks.SketchInfo si in pg.Sketches) dib += si.Number + (si.Finished ? " (terminado) " : " (a medias) ");
                Log.LogInfo("PUERTA LOGBOOK: la pagina " + f.Page + " tiene " + pg.Text.Length + " letras de texto y estos dibujos: " + dib);
            };
            BooksAndPaints.Logbooks.SketchRemoved += (lb, n) => Log.LogInfo("PUERTA LOGBOOK: borrado el dibujo " + n + " del logbook " + lb);
#endif
            Instancia = this;
            useGUILayout = false;
            GenerarGrano();
            Configurar();
            CargarPaquete();
            PrepararLibros();
            PrepararEstanterias();
            Harmony.CreateAndPatchAll(typeof(ParcheDirectorio), ID);
            if (PrefabsDirectory.instance != null)
            {
                Insertar(PrefabsDirectory.instance);
                AccessTools.Method(typeof(PrefabsDirectory), "PopulateShipItems").Invoke(PrefabsDirectory.instance, null);
            }
            SceneManager.sceneLoaded += (e, m) => { foreach (Puesto t in puestos) if (t.Escena.Value == e.name) StartCoroutine(PonerEnTienda(t)); StartCoroutine(MesaSiFalta(e.name)); };
            Logger.LogInfo("Books & Paints cargado: P pintar en el caballete, O modo foto");
        }

        private static void GenerarGrano()
        {
            grano = new float[Ancho * Alto];
            System.Random azar = new System.Random(1234);   // siempre la misma tela
            for (int y = 0; y < Alto; y++)
                for (int x = 0; x < Ancho; x++)
                {
                    float trama = 0.5f + 0.25f * Mathf.Sin(x * 0.95f) + 0.25f * Mathf.Sin(y * 0.95f);   // hilos de la tela
                    grano[y * Ancho + x] = Mathf.Clamp01(trama * 0.6f + Mathf.PerlinNoise(x * 0.075f, y * 0.075f) * 0.4f + ((float)azar.NextDouble() - 0.5f) * 0.16f);
                }
        }

        // ---------------- Teclas ----------------
        private void Update()
        {
            VigilarDiario();
            if (md != ModoDiario.Nada) return;   // escribiendo en el cuaderno: las teclas son suyas
            MirarCaballete();
#if DEBUG
            if (Input.GetKeyDown(KeyCode.F8) && modo == Modo.Nada) StartCoroutine(CrearDePrueba());
            if (Input.GetKeyDown(KeyCode.F10)) Localizar();
            if (Input.GetKeyDown(KeyCode.F9) && modo == Modo.Nada) StartCoroutine(LibrosDePrueba());
            if (Input.GetKeyDown(KeyCode.F11) && modo == Modo.Nada) StartCoroutine(EstanteriasDePrueba());
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shiftI = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.Insert) && modo == Modo.Nada && !ctrl && !shiftI) BarrilDePrueba();   // F7 es de TeleportVDM
            if (Input.GetKeyDown(KeyCode.Insert) && modo == Modo.Nada && shiftI) BarrilGuardando();             // prueba del aviso de JohnGilb
            if (Input.GetKeyDown(KeyCode.Insert) && modo == Modo.Nada && ctrl) BotinDePrueba();      // la puerta para otros mods
#endif
            // Leyendo: + y - cambian el tamano de la letra (sin perder por donde vas)
            if (Leyendo != null && modo == Modo.Nada && !Leyendo.EsDiario)
            {
                int cambio = 0;
                if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.RightBracket)) cambio = 2;
                if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus) || Input.GetKeyDown(KeyCode.Slash)) cambio = -2;   // en teclado espanol el - esta donde la barra
                if (cambio != 0)
                {
                    int nuevo = Mathf.Clamp(TamLetra + cambio, 20, 44);
                    if (nuevo != TamLetra)
                    {
                        DatosLibro d = Leyendo.Datos;
                        int tot = d != null ? Pliegos(d) : 0;
                        SitioPendiente = tot > 1 ? Mathf.Clamp01(Leyendo.amount / (tot - 1f)) : 0f;
                        TamLetra = nuevo; LetraLectura.Value = nuevo;
                        PaginasSucias = true;
                    }
                }
            }
            if (modo != Modo.Nada && (actual == null || actual.held != null || caballeteActual == null || caballeteActual.lienzo != actual)) { Salir(); return; }
            if (Input.GetKeyDown(KeyCode.P) && (modo != Modo.Nada || !TocandoInstrumento()))
            {
                if (modo == Modo.Caballete) Salir();
                else if (modo == Modo.Nada) EntrarCaballete();
            }
            // Intro: seguir calcando con la foto guardada del lienzo (desde fuera o al encuadrar)
            if (((modo == Modo.Nada && Leyendo == null) || modo == Modo.Encuadrar) && !capturando && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                if (modo == Modo.Nada && cercaConFoto) Elegir(3.5f);
                if (actual != null && actual.TieneFoto())
                {
                    foto = actual.CargarFoto();
                    if (foto != null) { modo = Modo.Calcar; MouseLook.ToggleMouseLookAndCursor(false); }
                }
            }
            if (Input.GetKeyDown(KeyCode.O) && !capturando && (modo != Modo.Nada || !TocandoInstrumento()))
            {
                if (modo == Modo.Nada) { if (Elegir(6f)) modo = Modo.Encuadrar; }
                else if (modo == Modo.Encuadrar) StartCoroutine(FijarVista());   // hace la foto y empieza a calcar
                else if (modo == Modo.Calcar) Salir();
            }
            if (modo == Modo.Caballete || modo == Modo.Calcar)
            {
                KeyCode[] teclas = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9 };
                for (int k = 0; k < teclas.Length && k < nombresHerr.Length; k++) if (Input.GetKeyDown(teclas[k])) herr = (Herramienta)k;
                float rueda = Input.mouseScrollDelta.y;
                bool mayus = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (rueda != 0f && mayus && EsEspatula())
                {
                    if (!hojaFija) { Vector2 l, d; Hoja(out l, out d); anguloHoja = Mathf.Atan2(l.y, l.x) * Mathf.Rad2Deg; hojaFija = true; }
                    anguloHoja = Mathf.Repeat(Mathf.Round((anguloHoja + rueda * 15f) / 15f) * 15f, 180f);   // de 15 en 15 grados
                }
                else if (rueda != 0f) radio = Mathf.Clamp(radio * Mathf.Pow(1.15f, rueda), 1.2f, 80f);   // de poco en poco cuando es fino
                if (modo == Modo.Caballete && Vector3.Distance(Camera.main.transform.position, actual.transform.position) > 4f) { Salir(); return; }
                Pintar();
            }
        }

        // Si miras un caballete con lienzo de cerca, sale la ayuda de las teclas
        private void MirarCaballete()
        {
            if (Time.time < proximaCerca) return;
            proximaCerca = Time.time + 0.25f;
            CaballeteItem c = modo == Modo.Nada ? Buscar(3.5f, 25f) : null;
            cercaCaballete = c != null;
            cercaConFoto = c != null && c.lienzo.TieneFoto();
        }

        // El caballete con lienzo mas cercano delante de ti (a menos de "lejos" metros y "angulo" grados de donde miras)
        private static CaballeteItem Buscar(float lejos, float angulo)
        {
            Camera cam = Camera.main;
            if (cam == null) return null;
            CaballeteItem mejor = null; float mejorD = lejos;
            foreach (CaballeteItem c in CaballeteItem.Todos)
            {
                if (c == null || c.lienzo == null || c.held != null || !c.sold) continue;
                Vector3 hacia = c.lienzo.transform.position - cam.transform.position;
                float d = hacia.magnitude;
                if (d < mejorD && Vector3.Angle(cam.transform.forward, hacia) < angulo && SeVe(c, cam.transform.position)) { mejor = c; mejorD = d; }
            }
            return mejor;
        }

        private static string tapado;
        // Que no haya un techo, una pared o una cubierta entre tus ojos y el lienzo
        private static bool SeVe(CaballeteItem c, Vector3 ojos)
        {
            Vector3 hacia = c.lienzo.transform.position - ojos;
            foreach (RaycastHit h in Physics.RaycastAll(ojos, hacia.normalized, hacia.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform t = h.collider.transform;
                if (Es(t, c) || Es(t, c.lienzo)) continue;   // el propio caballete o el lienzo
                ShipItem otro = h.collider.GetComponentInParent<ShipItem>();
                if (otro != null && otro.held != null) continue;   // lo que llevas en la mano
                tapado = h.collider.name;
                return false;
            }
            return true;
        }
        private static bool Es(Transform t, ShipItem item)
        {
            if (item == null) return false;
            if (t.IsChildOf(item.transform)) return true;
            return item.itemRigidbodyC != null && t.IsChildOf(item.itemRigidbodyC.transform);
        }

        // Hay algun caballete con lienzo cerca y mas o menos delante de ti?
        // (si no lo estas mirando, no avisamos: P y O tambien las usan otros mods)
        private static bool HayCaballeteCerca(float lejos)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            foreach (CaballeteItem c in CaballeteItem.Todos)
            {
                if (c == null || c.lienzo == null || c.held != null || !c.sold) continue;
                Vector3 hacia = c.lienzo.transform.position - cam.transform.position;
                if (hacia.magnitude < lejos && Vector3.Angle(cam.transform.forward, hacia) < 35f) return true;
            }
            return false;
        }

        // Estas tocando un instrumento de MusicMod? Entonces P y O son notas, no pintura.
        // Se mira sin depender de MusicMod: si no esta instalado, simplemente devuelve falso.
        private static System.Type tipoInstrumento;
        private static System.Reflection.FieldInfo campoTocando;
        private static bool buscadoInstrumento;
        private static bool TocandoInstrumento()
        {
            if (!buscadoInstrumento)
            {
                buscadoInstrumento = true;
                foreach (System.Reflection.Assembly a in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    tipoInstrumento = a.GetType("LaudMod.InstrumentoItem");
                    if (tipoInstrumento != null) break;
                }
                if (tipoInstrumento != null)
                    campoTocando = tipoInstrumento.GetField("tocando", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            }
            if (tipoInstrumento == null || campoTocando == null) return false;
            foreach (Object o in Object.FindObjectsOfType(tipoInstrumento))
            {
                object v = campoTocando.GetValue(o);
                if (v is bool && (bool)v) return true;
            }
            return false;
        }

        // Texto con un fondo oscuro detras, para que se lea aunque detras haya algo blanco (como el lienzo)
        private void Etiqueta(Rect r, string t)
        {
            GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none);
            TextAnchor a = estilo.alignment; estilo.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, t, estilo);
            estilo.alignment = a;
        }

        // Prepara el lienzo del caballete que tienes delante para pintarlo
        private bool Elegir(float lejos)
        {
            tapado = null;
            CaballeteItem c = Buscar(lejos, 60f);
            if (c == null)
            {
                if (tapado != null) Logger.LogDebug("CABALLETE: hay uno cerca pero no se ve, lo tapa " + tapado);
                // Solo avisamos si hay un caballete con lienzo cerca: si no, P y O no hacen nada (otros mods usan esas teclas)
                if (HayCaballeteCerca(8f)) Aviso("Get close to an easel with a canvas on it");
                return false;
            }
            if (!c.lienzo.Preparar()) { Aviso("This canvas cannot be painted (see the log)"); return false; }
            caballeteActual = c; actual = c.lienzo;
            tex = actual.tex; px = actual.px;
            return true;
        }

        private void LateUpdate()
        {
            if (sucio && tex != null) { tex.SetPixels32(px); tex.Apply(false); sucio = false; }
        }

        private void EntrarCaballete()
        {
            if (!Elegir(3.5f)) return;
            modo = Modo.Caballete;
            MouseLook.ToggleMouseLookAndCursor(false);
        }

        private void Salir()
        {
            bool pintaba = modo == Modo.Caballete || modo == Modo.Calcar;
            modo = Modo.Nada;
            trazando = false;
            MouseLook.ToggleMouseLookAndCursor(true);
            if (sucio && tex != null) { tex.SetPixels32(px); tex.Apply(false); sucio = false; }
            if (pintaba && actual != null) actual.Guardar();
            actual = null; caballeteActual = null; tex = null; px = null;
            if (foto != null) { Destroy(foto); foto = null; }
        }

        // ---------------- Pintar ----------------
        private void Pintar()
        {
            bool izq = Input.GetMouseButton(0), der = Input.GetMouseButton(1), med = Input.GetMouseButton(2);
            if (!izq && !der && !med) { trazando = false; return; }
            Vector2 raton = Input.mousePosition;
            Vector2 enGui = new Vector2(raton.x, Screen.height - raton.y);
            if (Panel().Contains(enGui)) { trazando = false; return; }

            Vector2 uv;
            if (modo == Modo.Calcar)
            {
                Rect m = Marco();
                if (!m.Contains(enGui)) { trazando = false; return; }
                uv = new Vector2((enGui.x - m.x) / m.width, 1f - (enGui.y - m.y) / m.height);
            }
            else
            {
                Vector3 punto;
                if (!actual.RayoAUV(Camera.main.ScreenPointToRay(raton), out uv, out punto)) { trazando = false; return; }
            }
            Vector2 crudo = new Vector2(uv.x * Ancho, uv.y * Alto);
            Vector2 p = crudo;
            // Cuentagotas: rueda pulsada, o Alt + clic: coge el color de ese punto del cuadro
            if (med || (izq && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))))
            {
                int ix = Mathf.Clamp((int)crudo.x, 0, Ancho - 1), iy = Mathf.Clamp((int)crudo.y, 0, Alto - 1);
                colorRecogido = px[iy * Ancho + ix]; recogido = true; colorB = -1; tono = 0f;
                trazando = false;
                return;
            }
            if (!trazando)
            {
                suave = crudo; velocidad = 0f;
                EmpezarTrazo(der ? (Color)ColorLienzo : ColorHerramienta());
                if (herr == Herramienta.Dedo && !der) CogerParche(p);
                ultimo = p; trazando = true; Toque(p, der); return;
            }
            // la punta va detras del raton, suavizada (sigue acercandose aunque dejes el raton quieto)
            if (suavizado > 0.005f) suave = Vector2.Lerp(suave, crudo, 1f - Mathf.Exp(-Time.deltaTime / suavizado));
            else suave = crudo;
            p = suave;
            Vector2 mov = p - ultimo;
            float dist = mov.magnitude;
            if (dist < 0.5f) return;
            velocidad = Mathf.Lerp(velocidad, dist / Mathf.Max(0.001f, Time.deltaTime), 0.3f);
            dirTrazo = Vector2.Lerp(dirTrazo, mov / dist, 0.5f).normalized;
            float paso = herr == Herramienta.Esponja && !der ? Mathf.Max(1f, radio * 0.6f) : Mathf.Max(0.5f, radio * 0.15f);
            int n = Mathf.CeilToInt(dist / paso);
            float gasto = herr == Herramienta.Pincel || der ? 1f : 0f;
            for (int i = 1; i <= n; i++)
            {
                recorrido += dist / n;
                Toque(Vector2.Lerp(ultimo, p, (float)i / n), der);
                carga = Mathf.Max(0.1f, carga - gasto * paso / (radio * 60f + 400f));   // se va quedando sin pintura
            }
            ultimo = p;
        }

        // Al apoyar el pincel: lleno de pintura y con sus cerdas repartidas (cada una algo distinta)
        private void EmpezarTrazo(Color c)
        {
            colorPincel = c;
            carga = 1f;
            recorrido = 0f;
            semillaTrazo = Random.Range(0f, 100f);
            cerdas = Mathf.Clamp(Mathf.RoundToInt(radio * 0.65f), 3, cerdaLado.Length);
            for (int i = 0; i < cerdas; i++)
            {
                cerdaLado[i] = -1f + 2f * (i + 0.5f) / cerdas + Random.Range(-0.3f, 0.3f) / cerdas;
                cerdaFuerza[i] = Random.Range(0.55f, 1f);
            }
        }

        private void Toque(Vector2 p, bool borrar)
        {
            if (!borrar)
            {
                if (herr == Herramienta.Dedo) { Dedo(p); return; }
                if (herr == Herramienta.Raspar) { Espatula(p, true); return; }
                if (herr == Herramienta.Esponja) { Esponja(p); return; }
                if (herr == Herramienta.Cera) { Cera(p); return; }
                if (herr == Herramienta.Carboncillo) { Barra(p, 0.22f); return; }
                if (herr == Herramienta.Pastel) { Barra(p, 0.38f); return; }
                if (herr == Herramienta.Goma) { Goma(p); return; }
                if (herr == Herramienta.Tinta) { Tinta(p); return; }
            }
            Vector2 perp = new Vector2(-dirTrazo.y, dirTrazo.x);
            int ix = Mathf.Clamp((int)p.x, 0, Ancho - 1), iy = Mathf.Clamp((int)p.y, 0, Alto - 1);
            colorPincel = MezclaReal(colorPincel, px[iy * Ancho + ix], 0.015f);   // el pincel se mancha un poco de la pintura de debajo
            float rc = Mathf.Max(0.9f, radio * 0.22f);
            for (int b = 0; b < cerdas; b++) Punto(p + perp * (cerdaLado[b] * radio), rc, cerdaFuerza[b]);
            sucio = true;
        }

        // DEDO: arrastra la pintura fresca que toca y la mezcla con la de alrededor (difumina y emborrona)
        private void CogerParche(Vector2 p)
        {
            int r = Mathf.CeilToInt(radio), n = 2 * r + 1;
            if (parche == null || parcheR != r) { parche = new Color[n * n]; parcheR = r; }
            int cx = (int)p.x, cy = (int)p.y;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = Mathf.Clamp(cx + dx, 0, Ancho - 1), y = Mathf.Clamp(cy + dy, 0, Alto - 1);
                    parche[(dy + r) * n + dx + r] = px[y * Ancho + x];
                }
        }

        private void Dedo(Vector2 p)
        {
            int r = parcheR, n = 2 * r + 1, cx = (int)p.x, cy = (int)p.y;
            float r2 = radio * radio;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    float dd = dx * dx + dy * dy;
                    if (dd > r2) continue;
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= Ancho || y >= Alto) continue;
                    int i = y * Ancho + x, j = (dy + r) * n + dx + r;
                    Color lienzoC = px[i];
                    px[i] = MezclaReal(lienzoC, parche[j], 0.55f * (1f - dd / r2));
                    parche[j] = MezclaReal(parche[j], lienzoC, 0.2f);   // el dedo se va manchando de lo que toca
                }
            sucio = true;
        }

        // ESPATULA: una franja plana de pasta espesa. Arrastra algo de la pintura de debajo (fresco sobre fresco),
        // deja vetas a lo largo de la pasada y bordes con relieve; al gastarse, la pasta se rompe en calvas.
        // RASPAR (espatula sin pintura): quita pintura, mas en los relieves de la tela que en los huecos.
        private void Espatula(Vector2 p, bool raspar)
        {
            Vector2 perp, dirH;
            Hoja(out perp, out dirH);
            float grueso = Mathf.Max(1.5f, radio * 0.3f);
            int x0 = Mathf.Max(0, (int)(p.x - radio - 1)), x1 = Mathf.Min(Ancho - 1, (int)(p.x + radio + 1));
            int y0 = Mathf.Max(0, (int)(p.y - radio - 1)), y1 = Mathf.Min(Alto - 1, (int)(p.y + radio + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 d = new Vector2(x + 0.5f - p.x, y + 0.5f - p.y);
                    float t = Vector2.Dot(d, perp), a1 = Mathf.Abs(t), a2 = Mathf.Abs(Vector2.Dot(d, dirH));
                    if (a1 > radio || a2 > grueso) continue;
                    int i = y * Ancho + x;
                    float veta = Mathf.PerlinNoise(t * 0.175f + semillaTrazo, semillaTrazo * 0.5f);   // vetas a lo largo de la pasada
                    Color32 o = px[i];
                    if (raspar)
                    {
                        float quita = 0.35f * (0.4f + 0.6f * grano[i]) * (0.7f + 0.6f * veta);
                        Color32 b = Base(i);
                        px[i] = new Color32(Mezcla(o.r, b.r, quita), Mezcla(o.g, b.g, quita), Mezcla(o.b, b.b, quita), 255);
                        continue;
                    }
                    float cubre = Mathf.Clamp01((carga * 1.6f + grano[i] * 0.3f + (veta - 0.5f) * 0.6f - 0.35f) * 2.5f);
                    float a = 0.9f * cubre;
                    if (a <= 0.003f) continue;
                    float luz = (0.94f + 0.12f * veta) * (a1 > radio * 0.85f ? 1.08f : 1f);
                    Color c = Color.Lerp(colorPincel, o, 0.2f);   // fresco sobre fresco: se lleva un poco de lo de debajo
                    px[i] = new Color32(Mezcla(o.r, c.r * 255f * luz, a), Mezcla(o.g, c.g * 255f * luz, a), Mezcla(o.b, c.b * 255f * luz, a), 255);
                }
            sucio = true;
        }

        // CERA: color puro y espeso que se agarra a los hilos de la tela; no se seca ni se mezcla.
        // Apretando poco (al empezar el trazo) solo marca los relieves; enseguida cubre mas, pero siempre deja grano.
        private void Cera(Vector2 p)
        {
            int x0 = Mathf.Max(0, (int)(p.x - radio)), x1 = Mathf.Min(Ancho - 1, (int)(p.x + radio));
            int y0 = Mathf.Max(0, (int)(p.y - radio)), y1 = Mathf.Min(Alto - 1, (int)(p.y + radio));
            float r2 = Mathf.Max(0.36f, radio * radio);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y, dd = dx * dx + dy * dy;
                    if (dd > r2) continue;
                    int i = y * Ancho + x;
                    float g = grano[i] + (Mathf.PerlinNoise(x * 0.3f + semillaTrazo, y * 0.3f) - 0.5f) * 0.3f;
                    float a = Mathf.Clamp01((g - 0.3f) * 3f) * 0.92f * (1f - 0.3f * dd / r2);
                    if (a <= 0.003f) continue;
                    Color32 o = px[i];
                    px[i] = new Color32(Mezcla(o.r, colorPincel.r * 255f, a), Mezcla(o.g, colorPincel.g * 255f, a), Mezcla(o.b, colorPincel.b * 255f, a), 255);
                }
            sucio = true;
        }

        // CARBONCILLO y PASTEL: barra seca. Solo deja polvo en los relieves de la tela; pasando otra vez por
        // encima cubre mas (se va acumulando). Borde suave y algo irregular. Se difumina con el dedo.
        // El pastel (tiza de color) cubre mas que el carboncillo; con ocre rojo o bermellon oscurecido es una sanguina.
        private void Barra(Vector2 p, float fuerza)
        {
            int x0 = Mathf.Max(0, (int)(p.x - radio)), x1 = Mathf.Min(Ancho - 1, (int)(p.x + radio));
            int y0 = Mathf.Max(0, (int)(p.y - radio)), y1 = Mathf.Min(Alto - 1, (int)(p.y + radio));
            float r2 = Mathf.Max(0.36f, radio * radio);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y, dd = dx * dx + dy * dy;
                    if (dd > r2) continue;
                    int i = y * Ancho + x;
                    float g = grano[i] + (Mathf.PerlinNoise(x * 0.45f + semillaTrazo, y * 0.45f) - 0.5f) * 0.4f;
                    float a = Mathf.Clamp01((g - 0.2f) * 2.2f) * fuerza * (1f - 0.7f * dd / r2);
                    if (a <= 0.003f) continue;
                    Color32 o = px[i];
                    px[i] = new Color32(Mezcla(o.r, colorPincel.r * 255f, a), Mezcla(o.g, colorPincel.g * 255f, a), Mezcla(o.b, colorPincel.b * 255f, a), 255);
                }
            sucio = true;
        }

        // GOMA (miga de pan, como en la epoca): aclara poco a poco hacia la tela limpia, con el borde suave.
        // Va bien para sacar luces en el carboncillo; con pintura espesa apenas hace nada.
        private void Goma(Vector2 p)
        {
            int x0 = Mathf.Max(0, (int)(p.x - radio)), x1 = Mathf.Min(Ancho - 1, (int)(p.x + radio));
            int y0 = Mathf.Max(0, (int)(p.y - radio)), y1 = Mathf.Min(Alto - 1, (int)(p.y + radio));
            float r2 = Mathf.Max(0.36f, radio * radio);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - p.x, dy = y + 0.5f - p.y, dd = dx * dx + dy * dy;
                    if (dd > r2) continue;
                    int i = y * Ancho + x;
                    float quita = 0.12f * (1f - dd / r2);
                    Color32 o = px[i], b = Base(i);
                    px[i] = new Color32(Mezcla(o.r, b.r, quita), Mezcla(o.g, b.g, quita), Mezcla(o.b, b.b, quita), 255);
                }
            sucio = true;
        }

        // TINTA (plumilla): linea limpia y del todo opaca, sin grano, con el borde suavizado. Del color elegido
        // (negro de humo para tinta negra, sombra tostada para sepia).
        private void Tinta(Vector2 p)
        {
            // como una plumilla: empieza con su grosor y se va afinando a lo largo del trazo; deprisa sale mas fina
            float forma = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(recorrido / (radio * 40f)));
            forma *= Mathf.Clamp(1.15f - velocidad / 3000f, 0.55f, 1.15f);
            float rc = Mathf.Max(0.5f, radio * 0.5f * forma);
            int x0 = Mathf.Max(0, (int)(p.x - rc - 1)), x1 = Mathf.Min(Ancho - 1, (int)(p.x + rc + 1));
            int y0 = Mathf.Max(0, (int)(p.y - rc - 1)), y1 = Mathf.Min(Alto - 1, (int)(p.y + rc + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - p.x) * (x + 0.5f - p.x) + (y + 0.5f - p.y) * (y + 0.5f - p.y));
                    float a = Mathf.Clamp01(rc + 0.5f - d) * 0.95f;
                    if (a <= 0.003f) continue;
                    int i = y * Ancho + x;
                    Color32 o = px[i];
                    px[i] = new Color32(Mezcla(o.r, colorPincel.r * 255f, a), Mezcla(o.g, colorPincel.g * 255f, a), Mezcla(o.b, colorPincel.b * 255f, a), 255);
                }
            sucio = true;
        }

        // ESPONJA: toquecitos sueltos con un poco de variacion de tono (follaje, espuma, piedra...)
        private void Esponja(Vector2 p)
        {
            int k = Mathf.Max(3, Mathf.RoundToInt(radio * 0.8f));
            for (int n = 0; n < k; n++)
            {
                Vector2 q = p + Random.insideUnitCircle * radio;
                float v = Random.Range(0.9f, 1.1f);
                Color guarda = colorPincel;
                colorPincel = new Color(guarda.r * v, guarda.g * v, guarda.b * v);
                Punto(q, Random.Range(0.6f, Mathf.Max(0.8f, radio * 0.2f)), Random.Range(0.6f, 1f));
                colorPincel = guarda;
            }
            sucio = true;
        }

        // La huella de una cerda. Con mucha pintura cubre todo; con poca, solo los relieves de la tela.
        private void Punto(Vector2 q, float rc, float fuerza)
        {
            int x0 = Mathf.Max(0, (int)(q.x - rc)), x1 = Mathf.Min(Ancho - 1, (int)(q.x + rc));
            int y0 = Mathf.Max(0, (int)(q.y - rc)), y1 = Mathf.Min(Alto - 1, (int)(q.y + rc));
            float r2 = rc * rc;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - q.x, dy = y + 0.5f - q.y, dd = dx * dx + dy * dy;
                    if (dd > r2) continue;
                    int i = y * Ancho + x;
                    float g = grano[i];
                    float cubre = Mathf.Clamp01((carga * 1.3f + g * 0.45f - 0.45f) * 2f);
                    float a = 0.6f * fuerza * cubre * (1f - 0.5f * dd / r2);
                    if (a <= 0.003f) continue;
                    float luz = 0.97f + 0.06f * g;   // un poco de relieve en la pintura
                    Color32 o = px[i];
                    px[i] = Depositar(i, o, new Color(Mathf.Clamp01(colorPincel.r * luz), Mathf.Clamp01(colorPincel.g * luz), Mathf.Clamp01(colorPincel.b * luz)), a);
                }
        }

        private static byte Mezcla(byte o, float c, float a) { return (byte)Mathf.Clamp(o + (c - o) * a, 0f, 255f); }

        // MEZCLA REAL DE PINTURA (Kubelka-Munk): cada pintura absorbe parte de la luz, y al juntarlas se suman
        // lo que absorben. Asi azul + amarillo da verde (y no gris, como al mezclar luces de pantalla).
        private static float Absorbe(float r) { r = Mathf.Clamp(r, 0.004f, 0.996f); float u = 1f - r; return u * u / (2f * r); }
        private static float Refleja(float k) { return 1f + k - Mathf.Sqrt(k * k + 2f * k); }
        public static Color MezclaReal(Color a, Color b, float t)
        {
            return new Color(Refleja(Mathf.Lerp(Absorbe(a.r), Absorbe(b.r), t)),
                             Refleja(Mathf.Lerp(Absorbe(a.g), Absorbe(b.g), t)),
                             Refleja(Mathf.Lerp(Absorbe(a.b), Absorbe(b.b), t)), 1f);
        }
        // Pintura fresca sobre lo que ya hay: sobre tela limpia se pone normal; sobre otra pintura se mezcla de verdad
        private static Color32 Depositar(int i, Color32 o, Color c, float a)
        {
            Color32 b = Base(i);
            float pintado = Mathf.Clamp01(Mathf.Max(Mathf.Abs(o.r - b.r), Mathf.Max(Mathf.Abs(o.g - b.g), Mathf.Abs(o.b - b.b))) / 255f * 5f);
            Color normal = Color.Lerp(o, c, a);
            if (pintado > 0.01f) normal = Color.Lerp(normal, MezclaReal(o, c, a), pintado);
            return normal;
        }

        // El lienzo en blanco, con la trama de la tela
        public static Color32 Base(int i)
        {
            float f = 0.93f + 0.07f * grano[i];
            return new Color32((byte)(ColorLienzo.r * f), (byte)(ColorLienzo.g * f), (byte)(ColorLienzo.b * f), 255);
        }

        private void Borrar()
        {
            for (int i = 0; i < px.Length; i++) px[i] = Base(i);
            sucio = true;
        }

        // ---------------- Pantalla ----------------
        private static float Escala() { return Mathf.Max(1f, Screen.height / 1080f); }

        // Modo foto: el marco del cuadro en el centro de la pantalla (4:3, el 70 % del alto)
        private static Rect Marco()
        {
            float h = Screen.height * 0.7f, w = h * 4f / 3f;
            return new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f - Screen.height * 0.05f, w, h);
        }

        private static Rect Panel()
        {
            float e = Escala(), w = 720f * e, h = 236f * e;
            return new Rect((Screen.width - w) / 2f, Screen.height - h - 8f * e, w, h);
        }

        private void OnGUI()
        {
            GuiTodo();
            // Lo ultimo: imprimir cambia las medidas de la interfaz hasta que acaba este repintado
            if (exportando != null && Event.current.type == EventType.Repaint) PasoExportar();   // exportando el cuaderno: una hoja cada vez
            if (PaginasSucias && Event.current.type == EventType.Repaint) ImprimirPaginas();   // libro abierto: imprimir sus dos paginas
            if (TapasPendientes.Count > 0 && Event.current.type == EventType.Repaint) ImprimirTapas();   // titulos de los libros propios
        }

        private void GuiTodo()
        {
            if (GuiDiario()) { AvisoDiario(); return; }
            if (Eligiendo != null) { DibujarLista(); return; }   // eligiendo que libro sera un libro en blanco
            float e = Escala();
            if (estilo == null) estilo = new GUIStyle(GUI.skin.label);
            estilo.fontSize = Mathf.RoundToInt(15f * e);
            Color antes = GUI.color;
            if (capturando) return;   // mientras se hace la foto no se dibuja nada nuestro

            // Al abrir un libro, unos segundos de ayuda abajo
            if (Leyendo != ultimoLeido) { ultimoLeido = Leyendo; if (Leyendo != null) ayudaLecturaHasta = Time.time + 6f; }
            if (Leyendo != null && Time.time < ayudaLecturaHasta)
                GUI.Label(new Rect(Screen.width / 2f - 330f * e, Screen.height - 40f * e, 660f * e, 26f * e),
                    Leyendo.EsDiario ? "Enter: write and draw     Wheel: turn page     Shift + wheel: closer / further" :
                    "Wheel: turn page     Shift + wheel: closer / further     + / - : text size", estilo);
            if (aviso != null && Time.time < avisoHasta)
                Etiqueta(new Rect(Screen.width / 2f - 260f * e, Screen.height * 0.56f, 520f * e, 26f * e), aviso);
            if (modo == Modo.Nada)
            {
                if (cercaCaballete)
                {
                    Etiqueta(new Rect(Screen.width / 2f - 380f * e, Screen.height * 0.62f, 760f * e, 26f * e),
                        cercaConFoto ? "P  paint without picture     O  take a new picture     Enter  keep tracing the saved picture"
                                     : "P  paint on the easel     O  picture mode (trace a view)");
                }
                return;
            }
            if (modo == Modo.Encuadrar)
            {
                Rect m = Marco();
                GUI.color = new Color(1f, 1f, 1f, 0.8f);
                Borde(m, Mathf.Round(2f * e));
                GUI.color = antes;
                GUI.Label(new Rect(m.x, m.yMax + 6f * e, m.width, 30f * e), "Frame the view you like and press O to take the picture", estilo);
                if (actual != null && actual.TieneFoto())
                    GUI.Label(new Rect(m.x, m.yMax + 30f * e, m.width, 30f * e), "or press Enter to keep tracing the saved picture of this canvas (a new one replaces it)", estilo);
                return;
            }
            if (Event.current.type == EventType.Repaint && modo == Modo.Calcar && tex != null)
            {
                Rect m = Marco();
                if (foto != null) { GUI.color = Color.white; GUI.DrawTexture(m, foto); }   // la vista guardada, quieta
                GUI.color = new Color(1f, 1f, 1f, opacidadCalco);
                GUI.DrawTexture(m, tex);
                GUI.color = new Color(1f, 1f, 1f, 0.8f);
                Borde(m, Mathf.Round(2f * e));
                GUI.color = antes;
            }

            DibujarPincel(e);

            Rect p = Panel();
            GUI.Box(p, GUIContent.none);
            float lado = 32f * e, hueco = 5f * e, x = p.x + 10f * e, y = p.y + 10f * e;
            // Paleta: 16 pigmentos en dos filas
            for (int i = 0; i < colores.Length; i++)
            {
                Rect r = new Rect(x + (i % 10) * (lado + hueco), y + (i / 10) * (lado + hueco), lado, lado);
                if (i == color && !recogido) { GUI.color = Color.white; GUI.DrawTexture(new Rect(r.x - 3f * e, r.y - 3f * e, r.width + 6f * e, r.height + 6f * e), Texture2D.whiteTexture); }
                if (i == colorB && !recogido) { GUI.color = Color.black; GUI.DrawTexture(new Rect(r.x - 3f * e, r.y - 3f * e, r.width + 6f * e, r.height + 6f * e), Texture2D.whiteTexture); }
                GUI.color = colores[i];
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = antes;
                Event ev = Event.current;
                if (ev.type == EventType.MouseDown && r.Contains(ev.mousePosition))
                {
                    if (ev.button == 1 || ev.control) { if (i != color) { colorB = i; recogido = false; } }   // clic derecho: mezclar con este
                    else { color = i; colorB = -1; recogido = false; tono = 0f; }
                    ev.Use();
                }
            }
            // El color que llevas en el pincel (con el tono) y la barra para aclararlo u oscurecerlo
            float cx = x + 10f * (lado + hueco) + 10f * e;
            Rect muestra = new Rect(cx, y, lado * 2f + hueco, lado * 2f + hueco);
            GUI.color = Color.white; GUI.DrawTexture(new Rect(muestra.x - 2f * e, muestra.y - 2f * e, muestra.width + 4f * e, muestra.height + 4f * e), Texture2D.whiteTexture);
            GUI.color = ColorActual(); GUI.DrawTexture(muestra, Texture2D.whiteTexture);
            GUI.color = antes;
            float bx = muestra.xMax + 14f * e, bw = p.xMax - bx - 10f * e;
            GUI.Label(new Rect(bx, y - 4f * e, bw, 22f * e), "Darker  <  shade  >  Lighter", estilo);
            tono = GUI.HorizontalSlider(new Rect(bx, y + 20f * e, bw, 20f * e), tono, -1f, 1f);
            if (colorB >= 0 && !recogido)
            {
                GUI.Label(new Rect(bx, y + 40f * e, bw, 22f * e), "Mix:  " + Corto(nombres[color]) + "  <  >  " + Corto(nombres[colorB]), estilo);
                mezcla = GUI.HorizontalSlider(new Rect(bx, y + 64f * e, bw, 20f * e), mezcla, 0f, 1f);
            }
            float by = y + 2f * (lado + hueco) + 16f * e;
            if (GUI.Button(new Rect(bx, by, bw / 2f - 3f * e, 24f * e), "Finish (" + (modo == Modo.Calcar ? "O" : "P") + ")")) { Salir(); return; }
            if (GUI.Button(new Rect(bx + bw / 2f + 3f * e, by, bw / 2f - 3f * e, 24f * e), "Clear all")) Borrar();

            float anchoBarra = 10f * (lado + hueco) - hueco;
            if (EsEspatula()) anchoBarra -= 84f * e;
            int nueva = GUI.SelectionGrid(new Rect(x, by, anchoBarra, 52f * e), (int)herr, nombresHerr, 5);   // dos filas de 5
            if (EsEspatula() && GUI.Button(new Rect(x + anchoBarra + 6f * e, by, 78f * e, 24f * e), hojaFija ? "Blade: auto" : "(auto)")) hojaFija = false;
            if (nueva != (int)herr) herr = (Herramienta)nueva;
            GUI.Label(new Rect(bx, by + 28f * e, 110f * e, 22f * e), "Smoothing", estilo);
            suavizado = GUI.HorizontalSlider(new Rect(bx + 100f * e, by + 34f * e, bw - 100f * e, 20f * e), suavizado, 0f, 0.25f);
            float ly = by + 60f * e;   // los textos, debajo de todo
            string nombre = recogido ? "Colour picked from the painting" : colorB >= 0 ? nombres[color] + " + " + nombres[colorB] : nombres[color];
            GUI.Label(new Rect(x, ly, 340f * e, 22f * e), nombre + (Mathf.Abs(tono) > 0.02f ? (tono > 0f ? " (lighter)" : " (darker)") : ""), estilo);
            GUI.Label(new Rect(x + 340f * e, ly, 360f * e, 22f * e), "Size: " + (radio < 3f ? radio.ToString("0.0") : Mathf.RoundToInt(radio).ToString()) + (EsEspatula() ? "     Blade: " + (hojaFija ? Mathf.RoundToInt(anguloHoja) + " degrees" : "follows the stroke") + " (Shift + wheel)" : ""), estilo);
            GUI.Label(new Rect(x, ly + 22f * e, p.width - 20f * e, 22f * e), "Left click: paint    Right click: erase    Wheel: size    " + (modo == Modo.Calcar ? "O" : "P") + ": finish", estilo);
            GUI.Label(new Rect(x, ly + 44f * e, p.width - 20f * e, 22f * e), "Right click a pigment: mix     Alt + click: pick a colour from the painting     1-9: tool", estilo);
            if (modo == Modo.Calcar)
            {
                Rect m = Marco();
                GUI.Label(new Rect(m.x, m.y - 26f * e, 160f * e, 24f * e), "Transparency", estilo);
                opacidadCalco = GUI.HorizontalSlider(new Rect(m.x + 130f * e, m.y - 20f * e, 220f * e, 20f * e), opacidadCalco, 0.05f, 1f);
            }
        }

        // Un circulo donde esta el raton, del tamano real del pincel sobre el cuadro (y del color que lleva)
        private static Texture2D aro;
        private void DibujarPincel(float e)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 raton = Event.current.mousePosition;   // coordenadas de pantalla (arriba = 0)
            if (Panel().Contains(raton)) return;
            float radioPantalla;
            if (modo == Modo.Calcar)
            {
                Rect m = Marco();
                if (!m.Contains(raton)) return;
                radioPantalla = radio / Ancho * m.width;
            }
            else
            {
                Camera cam = Camera.main;
                if (cam == null || actual == null) return;
                Vector2 uvR; Vector3 punto;
                if (!actual.RayoAUV(cam.ScreenPointToRay(new Vector3(raton.x, Screen.height - raton.y, 0f)), out uvR, out punto)) return;
                Vector3 ancho = actual.EjeU();   // el ancho entero del cuadro, en el mundo
                Vector3 a = cam.WorldToScreenPoint(punto), b = cam.WorldToScreenPoint(punto + ancho * (radio / Ancho));
                radioPantalla = Vector2.Distance(a, b);
            }
            Aro();
            radioPantalla = Mathf.Max(radioPantalla, 3f);
            Color antes = GUI.color;
            if (herr == Herramienta.Raspar)
            {
                // La espatula: un rectangulo atravesado a la direccion en la que mueves (como la hoja)
                float ancho = radioPantalla * 2f, grueso = Mathf.Max(4f * e, radioPantalla * 0.6f);
                Vector2 largoH, dirH;
                Hoja(out largoH, out dirH);
                float angulo = -Mathf.Atan2(largoH.y, largoH.x) * Mathf.Rad2Deg;   // en pantalla el eje y va hacia abajo
                Matrix4x4 m0 = GUI.matrix;
                GUIUtility.RotateAroundPivot(angulo, raton);
                Rect hoja = new Rect(raton.x - ancho / 2f, raton.y - grueso / 2f, ancho, grueso);
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                Borde(new Rect(hoja.x - 1f, hoja.y - 1f, hoja.width + 2f, hoja.height + 2f), Mathf.Max(1f, 3f * e));
                Color cr = herr == Herramienta.Raspar ? Color.white : ColorActual(); cr.a = 1f;
                GUI.color = cr;
                Borde(hoja, Mathf.Max(1f, 2f * e));
                GUI.matrix = m0;
                GUI.color = antes;
                return;
            }
            float f = radioPantalla + 2f * e;   // borde oscuro por fuera, para que se vea sobre colores claros
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(raton.x - f, raton.y - f, f * 2f, f * 2f), aro);
            Color c2 = herr == Herramienta.Goma ? Color.white : ColorHerramienta(); c2.a = 1f;
            GUI.color = c2;
            GUI.DrawTexture(new Rect(raton.x - radioPantalla, raton.y - radioPantalla, radioPantalla * 2f, radioPantalla * 2f), aro);
            GUI.color = antes;
        }

        private static Texture2D Aro()
        {
            if (aro == null)
            {
                const int n = 128;
                aro = new Texture2D(n, n, TextureFormat.RGBA32, false);
                Color32[] c = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dd = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                        byte al = (byte)(255f * Mathf.Clamp01(1f - Mathf.Abs(dd - 0.9f) / 0.07f));
                        c[y * n + x] = new Color32(255, 255, 255, al);
                    }
                aro.SetPixels32(c);
                aro.Apply(false, true);
            }
            return aro;
        }

        private void AvisoDiario()
        {
            float e = Escala();
            if (aviso != null && Time.time < avisoHasta && !capturando)
            {
                Rect r = new Rect(Screen.width / 2f - 330f * e, Screen.height - 80f * e, 660f * e, 28f * e);
                GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none);
                TextAnchor a = estilo.alignment; estilo.alignment = TextAnchor.MiddleCenter;
                GUI.Label(r, aviso, estilo);
                estilo.alignment = a;
            }
        }

        private static string Corto(string n) { int i = n.IndexOf(' '); return n.Length > 12 && i > 0 ? n.Substring(i + 1) : n; }

        private static void Borde(Rect m, float g)
        {
            Texture2D t = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(m.x, m.y, m.width, g), t);
            GUI.DrawTexture(new Rect(m.x, m.yMax - g, m.width, g), t);
            GUI.DrawTexture(new Rect(m.x, m.y, g, m.height), t);
            GUI.DrawTexture(new Rect(m.xMax - g, m.y, g, m.height), t);
        }
    }
}
