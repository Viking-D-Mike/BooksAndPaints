using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace BibliotecaMod
{
    // ======================= El cuaderno (logbook): un libro para escribir y dibujar =======================
    // Abierto en la mano: Intro = empezar a escribir. Abajo sale una barra con los modos, que trabajan sobre las mismas hojas:
    //  - Write: teclear.   - Draw: pluma, lapiz y goma, directamente en la hoja.
    //  - Sketch: igual que Trace, pero el dibujo a lapiz se hace solo (Lapiz.cs).
    //  - Trace: haces un recuadro en la hoja; luego encuadras una vista (con la forma del recuadro) y la calcas a pantalla
    //    completa. Al acabar, el dibujo se ve en el recuadro. Se puede dejar a medias y seguir otro dia con la misma foto.
    // Se guarda en BooksAndPaints/slotN/logbook_<numero>: text.txt (el texto), page_NNN.png (lo dibujado en cada hoja),
    // sketches.txt (donde va cada recuadro), sketch_NNN.png (su dibujo) y sketch_NNN_photo.jpg (la foto, hasta terminarlo).

    // Lo que hay dentro de un cuaderno
    public class Cuaderno
    {
        public const int Paginas = 100;
        public readonly string[] Texto = new string[Paginas], Estilo = new string[Paginas];   // el texto, y el estilo de cada letra (ver Maqueta.cs)
        // Como va el texto con los dibujos en cada hoja: 0 = los rodea con el margen recto, 1 = sigue su forma, 2 = va por encima
        public readonly int[] Rodeo = new int[Paginas];
        public bool TextoSucio;
        private readonly string carpeta;
        public readonly int Id;   // el numero del cuaderno (cada uno tiene sus manchas)
        private bool soloLeer;   // si no se pudo leer lo guardado, no se escribe encima

        public class Dibujo
        {
            public Texture2D Tex; public Color32[] Px; public bool Subir, Guardar;
            public int W { get { return Tex.width; } }
            public int H { get { return Tex.height; } }
        }
        // Un recuadro calcado: en que hoja y donde va (en puntos de la hoja), su dibujo en grande y la foto que se calca
        public class Boceto { public int N, Pag; public Rect R; public Dibujo D; public Texture2D Foto; public int[] Izq, Der; /* lo que ocupa su dibujo (Maqueta.Forma); null = por calcular */ }
        public readonly List<Boceto> Bocetos = new List<Boceto>();
        private bool bocetosSucio;
        private readonly Dictionary<int, Dibujo> dibujos = new Dictionary<int, Dibujo>();   // solo las hojas a la vista (null = sin dibujo)

        public Cuaderno(int id)
        {
            Id = id;
            for (int i = 0; i < Paginas; i++) Texto[i] = Estilo[i] = "";
            carpeta = Path.Combine(Plugin.CarpetaCuadros(), "logbook_" + id);
            string ruta = Path.Combine(carpeta, "text.txt");
            try
            {
                LeerBocetos();
                if (!File.Exists(ruta)) return;
                string todo = File.ReadAllText(ruta).Replace("\r", "");
                viejo = !todo.StartsWith(Cabecera);
                int p = -1; System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (string l in todo.Split('\n'))
                {
                    Match m = Regex.Match(l, @"^=== page (\d+)( follow shape| over drawings)? ===$");
                    if (!m.Success) { sb.Append(l).Append('\n'); continue; }
                    Poner(p, sb);
                    p = int.Parse(m.Groups[1].Value) - 1;
                    if (p >= 0 && p < Paginas) Rodeo[p] = m.Groups[2].Value == " follow shape" ? 1 : m.Groups[2].Success ? 2 : 0;
                }
                Poner(p, sb);
            }
            catch (System.Exception e) { soloLeer = true; Plugin.Log.LogError("CUADERNO: no he podido leer " + ruta + " (no guardare encima): " + e.Message); }
        }
        private const string Cabecera = "=== logbook 2 ===\n";
        private bool viejo;   // guardado con la primera version
        private void Poner(int p, System.Text.StringBuilder sb)
        {
            if (p >= 0 && p < Paginas) Maqueta.DeArchivo(sb.ToString().TrimEnd('\n'), viejo, out Texto[p], out Estilo[p]);
            sb.Length = 0;
        }

        private string RutaDibujo(int p) { return Path.Combine(carpeta, "page_" + (p + 1).ToString("000") + ".png"); }

        // Lee un dibujo guardado (null si no hay). Los recuadros llevan versiones reducidas (mip) para verse bien en pequeno
        private Dibujo Leer(string ruta, int w, int h, bool reducidas)
        {
            try
            {
                if (!File.Exists(ruta)) return null;
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, reducidas);
                if (t.LoadImage(File.ReadAllBytes(ruta)) && t.width == w && t.height == h) { t.wrapMode = TextureWrapMode.Clamp; t.anisoLevel = 4; return new Dibujo { Tex = t }; }
                Object.Destroy(t);
                throw new System.Exception("imagen estropeada o de otro tamano");
            }
            catch (System.Exception e) { soloLeer = true; Plugin.Log.LogError("CUADERNO: no he podido leer " + ruta + " (no guardare encima): " + e.Message); return null; }
        }
        private static Dibujo Vacio(int w, int h, bool reducidas)
        {
            Dibujo d = new Dibujo { Tex = new Texture2D(w, h, TextureFormat.RGBA32, reducidas), Px = new Color32[w * h], Subir = true };
            d.Tex.wrapMode = TextureWrapMode.Clamp; d.Tex.anisoLevel = 4;
            for (int i = 0; i < d.Px.Length; i++) d.Px[i] = new Color32(40, 30, 24, 0);
            return d;
        }

        // El dibujo de una hoja, o null si no tiene
        public Dibujo Ver(int p)
        {
            Dibujo d;
            if (dibujos.TryGetValue(p, out d)) return d;
            return dibujos[p] = Leer(RutaDibujo(p), Plugin.PagAncho, Plugin.PagAlto, false);
        }

        // El dibujo de una hoja listo para pintar en el (si no tiene, uno transparente)
        public Dibujo Para(int p)
        {
            Dibujo d = Ver(p);
            if (d == null) d = dibujos[p] = Vacio(Plugin.PagAncho, Plugin.PagAlto, false);
            if (d.Px == null) d.Px = d.Tex.GetPixels32();
            return d;
        }

        // ---- El texto repartido alrededor de los dibujos ----
        private readonly Dictionary<int, bool[]> ocupado = new Dictionary<int, bool[]>();
        public void DibujoCambiado(int p) { ocupado.Remove(p * 2); ocupado.Remove(p * 2 + 1); }
        private bool[] OcupadoDe(int p, int modo)
        {
            bool[] o;
            if (ocupado.TryGetValue(p * 2 + modo, out o)) return o;
            Dibujo d = Ver(p);
            return ocupado[p * 2 + modo] = d == null ? null : Maqueta.Ocupado(d.Px ?? d.Tex.GetPixels32(), modo == 0);
        }
        private readonly List<Rect> cajas = new List<Rect>();
        private List<Maqueta.Renglon> Repartir(int p, string t, string e, int modo, out bool cabe)
        {
            cajas.Clear();
            if (modo == 2) return Maqueta.Hacer(t, e, null, null, out cabe);
            // De los recuadros cuenta lo dibujado, no el recuadro entero: el cielo vacio de un boceto se puede aprovechar
            bool[] o = OcupadoDe(p, modo); bool copia = false;
            foreach (Boceto b in Bocetos)
            {
                if (b.Pag != p) continue;
                if (b.Izq == null) { Dibujo d = Ver(b); Maqueta.Forma(d.Px ?? d.Tex.GetPixels32(), d.W, d.H, b.R, out b.Izq, out b.Der); }
                if (b.Izq.Length == 0) { cajas.Add(b.R); continue; }   // aun sin dibujo: se guarda el sitio
                if (!copia) { o = o == null ? new bool[Maqueta.CW * Maqueta.CH] : (bool[])o.Clone(); copia = true; }
                Maqueta.Marcar(o, b.Izq, b.Der, b.R, modo == 0);
            }
            return Maqueta.Hacer(t, e, o, cajas, out cabe);
        }
        // El modo que se usa de verdad: si el texto no cabe con el margen recto, sigue la forma; y si tampoco, va por
        // encima (por ejemplo, al dibujar en una hoja llena). Asi nunca se pierde nada
        // En una hoja sin texto no se cambia nada: si no queda sitio, no se deja escribir (antes se escribia encima)
        public int ModoReal(int p) { if (Texto[p].Trim().Length == 0) return Rodeo[p]; for (int m = Rodeo[p]; m < 2; m++) { bool cabe; Repartir(p, Texto[p], Estilo[p], m, out cabe); if (cabe) return m; } return 2; }
        public List<Maqueta.Renglon> Renglones(int p)
        {
            bool cabe;
            if (Texto[p].Trim().Length == 0) return Repartir(p, Texto[p], Estilo[p], Rodeo[p], out cabe);
            for (int m = Rodeo[p]; m < 2; m++) { List<Maqueta.Renglon> l = Repartir(p, Texto[p], Estilo[p], m, out cabe); if (cabe) return l; }
            return Repartir(p, Texto[p], Estilo[p], 2, out cabe);
        }
        // Como quedaria la hoja con otro texto (repartido igual que ahora)
        public List<Maqueta.Renglon> Probar(int p, string t, string e, out bool cabe) { return Repartir(p, t, e, ModoReal(p), out cabe); }

        // ---- Recuadros calcados ----
        private string RutaBoceto(Boceto b) { return Path.Combine(carpeta, "sketch_" + b.N.ToString("000") + ".png"); }
        private string RutaFoto(Boceto b) { return Path.Combine(carpeta, "sketch_" + b.N.ToString("000") + "_photo.jpg"); }
        private void LeerBocetos()
        {
            string ruta = Path.Combine(carpeta, "sketches.txt");
            if (!File.Exists(ruta)) return;
            foreach (string l in File.ReadAllLines(ruta))
            {
                string[] n = l.Trim().Split(' ');   // numero hoja x y ancho alto
                if (n.Length < 6) continue;
                Bocetos.Add(new Boceto { N = int.Parse(n[0]), Pag = int.Parse(n[1]) - 1, R = new Rect(int.Parse(n[2]), int.Parse(n[3]), int.Parse(n[4]), int.Parse(n[5])) });
            }
        }
        public Boceto NuevoBoceto(int p, Rect r)
        {
            Boceto b = new Boceto { N = 1, Pag = p, R = r };
            foreach (Boceto o in Bocetos) b.N = Mathf.Max(b.N, o.N + 1);
            Bocetos.Add(b); bocetosSucio = true;
            return b;
        }
        public void Movido() { bocetosSucio = true; }
        // Tamano del dibujo: el lado largo 1024, con la forma del recuadro
        public static void Medidas(Boceto b, out int w, out int h)
        {
            float k = 1024f / Mathf.Max(b.R.width, b.R.height);
            w = Mathf.Max(32, Mathf.RoundToInt(b.R.width * k)); h = Mathf.Max(32, Mathf.RoundToInt(b.R.height * k));
        }
        public Dibujo Ver(Boceto b)
        {
            if (b.D != null) return b.D;
            int w, h;
            Medidas(b, out w, out h);
            b.D = Leer(RutaBoceto(b), w, h, true);
            if (b.D == null) b.D = Vacio(w, h, true);
            return b.D;
        }
        public Dibujo Para(Boceto b) { Dibujo d = Ver(b); if (d.Px == null) d.Px = d.Tex.GetPixels32(); return d; }
        public Texture2D FotoDe(Boceto b)
        {
            if (b.Foto != null) return b.Foto;
            try
            {
                if (!File.Exists(RutaFoto(b))) return null;
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (t.LoadImage(File.ReadAllBytes(RutaFoto(b)))) { t.wrapMode = TextureWrapMode.Clamp; b.Foto = t; } else Object.Destroy(t);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("CUADERNO: foto: " + e.Message); }
            return b.Foto;
        }
        public void PonerFoto(Boceto b, Texture2D f)
        {
            SoltarFoto(b);
            b.Foto = f;
            try { if (!soloLeer) Escribir(RutaFoto(b), f.EncodeToJPG(88)); }
            catch (System.Exception e) { Plugin.Log.LogError("CUADERNO: no he podido guardar la foto: " + e.Message); }
        }
        public void SoltarFoto(Boceto b) { if (b.Foto != null) Object.Destroy(b.Foto); b.Foto = null; }
        // Terminado: la foto ya no hace falta
        public void Terminar(Boceto b)
        {
            SoltarFoto(b);
            try { if (!soloLeer && File.Exists(RutaFoto(b))) File.Delete(RutaFoto(b)); }
            catch (System.Exception e) { Plugin.Log.LogWarning("CUADERNO: foto: " + e.Message); }
        }
        // Terminado: ya no tiene foto de la que calcar (Finished, o el Sketch ha acabado de dibujarse solo)
        public bool Terminado(Boceto b) { return b.Foto == null && !File.Exists(RutaFoto(b)); }
        public void Quitar(Boceto b)
        {
            BooksAndPaints.Logbooks.AvisarQuitado(Id, b.N);   // la puerta para otros mods (ver el final de este archivo)
            Terminar(b);
            if (b.D != null) Object.Destroy(b.D.Tex);
            b.D = null;
            Bocetos.Remove(b); bocetosSucio = true;
            try { if (!soloLeer && File.Exists(RutaBoceto(b))) File.Delete(RutaBoceto(b)); }
            catch (System.Exception e) { Plugin.Log.LogWarning("CUADERNO: recuadro: " + e.Message); }
            GuardarBocetos();
        }
        private void GuardarBocetos()
        {
            if (!bocetosSucio || soloLeer) return;
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (Boceto b in Bocetos)
                    sb.Append(b.N).Append(' ').Append(b.Pag + 1).Append(' ').Append((int)b.R.x).Append(' ').Append((int)b.R.y).Append(' ').Append((int)b.R.width).Append(' ').Append((int)b.R.height).Append('\n');
                Escribir(Path.Combine(carpeta, "sketches.txt"), System.Text.Encoding.ASCII.GetBytes(sb.ToString()));
                bocetosSucio = false;
            }
            catch (System.Exception e) { Plugin.Log.LogError("CUADERNO: no he podido guardar los recuadros: " + e.Message); }
        }

        public static void Actualizar(Dibujo d)
        {
            if (d == null || !d.Subir) return;
            d.Tex.SetPixels32(d.Px); d.Tex.Apply(true); d.Subir = false;
        }

        public void Guardar()
        {
            GuardarTexto();
            foreach (KeyValuePair<int, Dibujo> k in dibujos) GuardarDibujo(RutaDibujo(k.Key), k.Value);
            foreach (Boceto b in Bocetos) GuardarDibujo(RutaBoceto(b), b.D);
            GuardarBocetos();
        }

        public void GuardarTexto()
        {
            if (!TextoSucio || soloLeer) return;
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.Append(Cabecera);
                for (int p = 0; p < Paginas; p++)
                    if (Texto[p].Trim().Length > 0) sb.Append("=== page ").Append(p + 1).Append(Rodeo[p] == 1 ? " follow shape" : Rodeo[p] == 2 ? " over drawings" : "").Append(" ===\n").Append(Maqueta.AArchivo(Texto[p].TrimEnd(), Estilo[p])).Append('\n');
                Escribir(Path.Combine(carpeta, "text.txt"), System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
                TextoSucio = false;
            }
            catch (System.Exception e) { Plugin.Log.LogError("CUADERNO: no he podido guardar el texto: " + e.Message); }
        }

        private void GuardarDibujo(string ruta, Dibujo d)
        {
            if (d == null || !d.Guardar || soloLeer) return;
            try
            {
                Actualizar(d);
                bool vacio = true;
                foreach (Color32 c in d.Px) if (c.a > 0) { vacio = false; break; }
                if (vacio) { if (File.Exists(ruta)) File.Delete(ruta); }   // lo has borrado entero
                else Escribir(ruta, d.Tex.EncodeToPNG());
                d.Guardar = false;
            }
            catch (System.Exception e) { Plugin.Log.LogError("CUADERNO: no he podido guardar el dibujo: " + e.Message); }
        }

        // Primero a un archivo aparte: si algo falla a medias, lo que habia sigue entero
        private void Escribir(string ruta, byte[] datos)
        {
            Directory.CreateDirectory(carpeta);
            File.WriteAllBytes(ruta + ".tmp", datos);
            File.Copy(ruta + ".tmp", ruta, true);
            File.Delete(ruta + ".tmp");
        }

        // Guarda y suelta de la memoria las hojas que no se ven (pliego -1 = todas)
        // Si la hoja tiene algo: texto, dibujo o recuadros (para exportar)
        public bool TieneAlgo(int p)
        {
            if (Texto[p].Trim().Length > 0) return true;
            foreach (Boceto b in Bocetos) if (b.Pag == p) return true;
            try { return File.Exists(RutaDibujo(p)); } catch { return false; }
        }

        public void SoltarMenos(int pliego)
        {
            List<int> sobran = new List<int>();
            foreach (int p in dibujos.Keys) if (pliego < 0 || p / 2 != pliego) sobran.Add(p);
            foreach (int p in sobran)
            {
                Dibujo d = dibujos[p];
                GuardarDibujo(RutaDibujo(p), d);
                if (d != null && d.Guardar && !soloLeer) continue;   // no se pudo guardar: no lo tiramos
                if (d != null) Object.Destroy(d.Tex);
                dibujos.Remove(p);
            }
            foreach (Boceto b in Bocetos)
            {
                if (b.D == null || (pliego >= 0 && b.Pag / 2 == pliego)) continue;
                GuardarDibujo(RutaBoceto(b), b.D);
                if (b.D.Guardar && !soloLeer) continue;
                Object.Destroy(b.D.Tex); b.D = null;
                SoltarFoto(b);
            }
            GuardarBocetos();
        }
    }

    // Va antes que todo lo demas: mientras escribes, el juego (y los otros mods) no se enteran de las teclas
    [DefaultExecutionOrder(-32000)]
    public class PrimeroDiario : MonoBehaviour
    {
        private void Update()
        {
            if (Plugin.SoloMirar && Input.GetKeyDown(KeyCode.Escape)) Input.ResetInputAxes();   // Esc al encuadrar: vuelve al cuaderno (GuiEncuadrar), sin abrir el menu del juego
            if (Plugin.TecladoNuestro) Input.ResetInputAxes();
        }
        private void LateUpdate() { if (Plugin.TecladoNuestro) Input.ResetInputAxes(); }
    }

    public partial class Plugin
    {
        public const int IndiceDiario = 24809;
        public static bool TecladoNuestro;   // escribiendo o dibujando: el teclado y el raton son del cuaderno
        public static bool SoloMirar;        // eligiendo la vista para calcar: puedes mirar y andar, pero no coger ni soltar nada

        private enum ModoDiario { Nada, Escribir, Dibujar, Recuadro, Encuadrar, Calcar }
        private enum Util { Pluma, Lapiz, Goma }
        private static readonly string[] nombresUtil = { "Pen", "Pencil", "Eraser" };
        private ModoDiario md = ModoDiario.Nada, ultimoMd = ModoDiario.Escribir;
        private LibroItem diario;            // el cuaderno en el que estas escribiendo
        private Util util = Util.Pluma;
        private readonly float[] tamHoja = { 2f, 2.4f, 16f }, tamMin = { 1f, 1.2f, 5f }, tamMaxHoja = { 7f, 14f, 70f };
        private readonly float[] tamCalco = { 2f, 2.4f, 20f }, tamMaxCalco = { 14f, 28f, 130f };   // calcando en grande
        private float[] tamUtil { get { return md == ModoDiario.Calcar ? tamCalco : tamHoja; } }
        private float[] tamMax { get { return md == ModoDiario.Calcar ? tamMaxCalco : tamMaxHoja; } }
        private int pagA, cursorT;           // la hoja en la que estas, y donde va el cursor en su texto
        private float ayudaDiarioHasta, parpadeo, proximoGuardado;
        private static float velo = 0.35f;   // calcando: cuanto papel se pone encima de la foto (0 = foto entera)
        private Cuaderno.Boceto boc;         // el recuadro elegido, o el que se esta calcando
        private bool creando, moviendo;      // haciendo un recuadro nuevo / cambiando uno de sitio
        private Vector2 esquina, agarre; private Rect nuevoR;
        private float seguroHasta;           // Delete pide pulsar dos veces
        private int boton = -1;              // boton del raton apretado sobre la hoja
        private Cuaderno.Dibujo trazoD; private int trazoPag; private Vector2 trazoSuave, trazoUltimo, trazoRaton; private float trazoLargo, trazoVel;
        private class Paso { public int Pag; public Cuaderno.Dibujo D; public Color32[] Px; }
        private readonly List<Paso> deshacer = new List<Paso>();
        private static float[] granoPapel;

        // ---------------- La tapa de cada logbook: titulo y color del cuero (boton Cover) ----------------
        // Se guarda en BooksAndPaints/slotN/logbook_<numero>/cover.txt: primera linea el titulo, segunda el numero del color
        public static readonly string[] NombresColor = { "Navy blue", "Brown", "Black", "Oxblood", "Green", "Tan", "Grey", "Purple" };
        public static readonly Color32[] ColoresTapa = {
            // Bastante vivos: con la luz del juego el cuero se ve mucho mas oscuro que aqui (los primeros parecian todos negros)
            new Color32(0x22, 0x2C, 0x48, 255), new Color32(0x9A, 0x5C, 0x2A, 255), new Color32(0x26, 0x26, 0x28, 255), new Color32(0xA8, 0x22, 0x26, 255),
            new Color32(0x2E, 0x7A, 0x3C, 255), new Color32(0xD8, 0xA8, 0x68, 255), new Color32(0x8C, 0x92, 0x9A, 255), new Color32(0x74, 0x40, 0x9C, 255) };
        public class TapaPropia
        {
            public string Titulo = ""; public int Color;
            public bool Vacia { get { return Titulo.Trim().Length == 0 && Color == 0; } }
        }
        private static string RutaTapa(int id) { return Path.Combine(Path.Combine(CarpetaCuadros(), "logbook_" + id), "cover.txt"); }
        public static TapaPropia LeerTapa(int id)
        {
            TapaPropia t = new TapaPropia();
            try
            {
                string r = RutaTapa(id);
                if (!File.Exists(r)) return t;
                string[] l = File.ReadAllText(r).Replace("\r", "").Split('\n');
                t.Titulo = l.Length > 0 ? l[0].Trim() : "";
                int c; if (l.Length > 1 && int.TryParse(l[1].Trim(), out c) && c >= 0 && c < ColoresTapa.Length) t.Color = c;
            }
            catch (System.Exception e) { Log.LogWarning("CUADERNO: no he podido leer la tapa: " + e.Message); }
            return t;
        }
        public static void GuardarTapa(int id, TapaPropia t)
        {
            try
            {
                string r = RutaTapa(id);
                Directory.CreateDirectory(Path.GetDirectoryName(r));
                File.WriteAllText(r, t.Titulo.Trim() + "\n" + t.Color + "\n");
            }
            catch (System.Exception e) { Log.LogWarning("CUADERNO: no he podido guardar la tapa: " + e.Message); }
        }

        // La imagen del logbook con otro color de cuero (y sin el "SHIP'S LOG", si lleva titulo propio). Se hace una vez por color
        private static readonly Dictionary<int, Texture2D> basesTapa = new Dictionary<int, Texture2D>();
        public static Texture BaseTapa(Texture original, int color, bool sinTitulo)
        {
            Texture2D o = original as Texture2D;
            if (o == null || (color == 0 && !sinTitulo)) return original;
            int clave = color * 2 + (sinTitulo ? 1 : 0);
            Texture2D t;
            if (basesTapa.TryGetValue(clave, out t) && t != null) return t;
            try
            {
                int W = o.width, H = o.height;
                if (W != 1024 || H != 1024) return original;
                Color32[] px = o.GetPixels32();
                // Puntos de la imagen como en los dibujos (y hacia abajo); en la textura la fila 0 es la de abajo
                System.Func<int, int, int> at = (x, y) => (H - 1 - y) * W + x;
                if (sinTitulo)
                {
                    // Tapa: el titulo se tapa con el mismo trozo de la contracubierta (tiene el mismo marco, sin letras)
                    for (int y = 88; y < 236; y++) for (int x = 64; x < 322; x++) px[at(x, y)] = px[at(x + 384, y)];
                    // Lomo: se tapa con un trozo liso de la contracubierta, a la misma altura (sin juntas que se noten)
                    for (int y = 104; y < 462; y++) for (int x = 782; x < 882; x++) px[at(x, y)] = px[at(x - 182, y)];
                }
                if (color != 0)
                {
                    // Lo azul oscuro es cuero: se pinta del color nuevo conservando su luz (el grano); el dorado y el papel no se tocan
                    float lumRef = 0f; int n = 0;
                    for (int y = TCuero.y; y < TCuero.yMax; y++) for (int x = TCuero.x; x < TCuero.xMax; x++) { Color32 c = px[at(x, y)]; lumRef += 0.3f * c.r + 0.59f * c.g + 0.11f * c.b; n++; }
                    lumRef = Mathf.Max(1f, lumRef / n);
                    Color32 dest = ColoresTapa[color];
                    for (int i = 0; i < px.Length; i++)
                    {
                        Color32 c = px[i];
                        float w = Mathf.Clamp01((c.b - c.r - 6f) / 24f);
                        if (w <= 0f) continue;
                        float k = (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / lumRef;
                        px[i] = Color32.Lerp(c, new Color32((byte)Mathf.Min(255f, dest.r * k), (byte)Mathf.Min(255f, dest.g * k), (byte)Mathf.Min(255f, dest.b * k), 255), w);
                    }
                }
                t = new Texture2D(W, H, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, name = "logbook cover " + clave };
                t.SetPixels32(px);
                t.Apply(true);
                basesTapa[clave] = t;
                return t;
            }
            catch (System.Exception e) { Log.LogWarning("CUADERNO: no he podido cambiar el color de la tapa: " + e.Message); return original; }
        }

        // ---------------- Preparar ----------------
        private void PrepararDiario()
        {
            NuevoLibro("logbook", "Logbook", IndiceDiario, 45, 0.052f, 1.35f);   // libro de mesa: mas grande y con laton
            Libros[Libros.Count - 1].Diario = true;
            HojasGastadas = Config.Bind("Logbook", "Worn pages", true, "Coffee stains, torn edges and folded corners on the pages of the logbook (only for looks)");
            HojasGastadas.SettingChanged += (o, e) => PaginasSucias = Leyendo != null;
            TituloExport = Config.Bind("Logbook", "Export title", "", "Title of the logbook when you export it as an .epub (also asked when you press Export). Leave it empty to call it \"<your name>'s logbook\"");
            AutorExport = Config.Bind("Logbook", "Export author", "", "Your name, shown as the author of the logbooks you export (also asked when you press Export)");
            gameObject.AddComponent<PrimeroDiario>();
            System.Random azar = new System.Random(77);
            granoPapel = new float[256 * 256];
            for (int i = 0; i < granoPapel.Length; i++) granoPapel[i] = Mathf.Clamp01(Mathf.PerlinNoise((i % 256) * 0.37f, (i / 256) * 0.37f) * 0.6f + (float)azar.NextDouble() * 0.5f);

            SilenciarTeclas();
        }

        private bool silenciadas;
        private void SilenciarTeclas()
        {
            // Las teclas del juego (andar, agacharse, soltar...) pasan por GameInput: se callan mientras escribes
            if (silenciadas) return;
            System.Type gi = AccessTools.TypeByName("GameInput");
            if (gi == null) { Logger.LogDebug("CUADERNO: GameInput aun no esta cargado"); return; }   // se vuelve a probar al abrir un cuaderno
            silenciadas = true;
            Harmony h = new Harmony(ID + ".logbook");
                foreach (MethodInfo m in gi.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    bool tecla = m.ReturnType == typeof(bool) && (m.Name == "GetKey" || m.Name == "GetKeyDown" || m.Name == "GetKeyUp");
                    bool eje = m.ReturnType == typeof(float) && (m.Name == "GetScrollAxis" || m.Name == "GetPrimaryHorizontal" || m.Name == "GetPrimaryVertical");
                    if (!tecla && !eje) continue;
                    try { h.Patch(m, new HarmonyMethod(typeof(Plugin), tecla ? "SinTecla" : "SinEje")); }
                    catch (System.Exception e) { Logger.LogWarning("CUADERNO: " + m.Name + ": " + e.Message); }
                }
            try { h.Patch(AccessTools.Method(typeof(GoPointer), "LateUpdate"), new HarmonyMethod(typeof(Plugin), "ManoQuieta")); }
            catch (System.Exception e) { Logger.LogWarning("CUADERNO: mano: " + e.Message); }
            try { h.Patch(AccessTools.Method(typeof(InventoryHotkeys), "Update"), new HarmonyMethod(typeof(Plugin), "SinAtajos")); }
            catch (System.Exception e) { Logger.LogWarning("CUADERNO: atajos del inventario: " + e.Message); }
        }
        private static bool SinTecla(ref bool __result) { if (!TecladoNuestro) return true; __result = false; return false; }
        private static bool SinEje(ref float __result) { if (!TecladoNuestro) return true; __result = 0f; return false; }
        // Eligiendo la vista se puede andar, pero la mano esta quieta: los clics son para la foto, no para soltar el libro
        // ni tocar cosas. El cuaderno (que no se ve) sigue contigo.
        private static bool ManoQuieta(GoPointer __instance)
        {
            if (!SoloMirar) return true;
            PickupableItem it = __instance.GetHeldItem();
            if (it == null) return true;
            it.transform.position = __instance.transform.position + __instance.transform.forward * it.holdDistance + __instance.transform.up * it.holdHeight;
            it.transform.rotation = __instance.transform.rotation;
            return false;
        }
        private static bool SinAtajos() { return !TecladoNuestro && !SoloMirar; }

        // ---------------- Entrar y salir ----------------
        private void EntrarDiario(LibroItem l)
        {
            if (glifos == null) return;   // aun no se han impreso las hojas
            SilenciarTeclas();
            diario = l;
            int izq = Mathf.RoundToInt(l.amount) * 2;
            if (pagA / 2 != izq / 2) pagA = l.Hojas.Texto[izq + 1].Length > 0 ? izq + 1 : izq;
            cursorT = l.Hojas.Texto[pagA].Length;
            deshacer.Clear(); boton = -1; boc = null; creando = moviendo = false;
            proximoGuardado = Time.unscaledTime + 20f;
            MouseLook.ToggleMouseLookAndCursor(false);
            TecladoNuestro = true;
            PonerModo(ultimoMd);
        }
        private void PonerModo(ModoDiario m)
        {
            if (m == ModoDiario.Escribir || m == ModoDiario.Dibujar) ultimoMd = m;
            md = m; boton = -1; creando = moviendo = seleccionando = false; ancla = -1;
            if (m == ModoDiario.Escribir) Mover(TextoP.Length, false);
            ayudaDiarioHasta = Time.unscaledTime + 8f;
            PaginasSucias = true;
        }
        private void SalirDiario()
        {
            if (md == ModoDiario.Nada) return;
            if (diario != null)
            {
                VerLibro(true);
                if (boc != null) boc.Izq = null;
                diario.Hojas.Guardar();
            }
            md = ModoDiario.Nada; diario = null; boton = -1; boc = null; creando = moviendo = false; pidiendoNombre = false; pidiendoTapa = false;
            TecladoNuestro = false; SoloMirar = false;
            deshacer.Clear();
            MouseLook.ToggleMouseLookAndCursor(true);
            PaginasSucias = Leyendo != null;   // sin los bordes de los recuadros
        }
        private void VerLibro(bool si) { Renderer r = diario != null ? diario.GetComponent<Renderer>() : null; if (r != null) r.enabled = si; }
        // Cada fotograma: si el cuaderno ya no esta en la mano, se acabo de escribir
        private void VigilarDiario()
        {
            if (md == ModoDiario.Nada) return;
            if (diario == null || diario.held == null || Leyendo != diario) { SalirDiario(); return; }
            if (Time.unscaledTime > proximoGuardado) { proximoGuardado = Time.unscaledTime + 20f; diario.Hojas.GuardarTexto(); }
        }
        private void OnApplicationQuit() { if (md != ModoDiario.Nada) SalirDiario(); }

        // Lo lejos que se pone el cuaderno al escribir: que quepan las dos hojas enteras y la barra de abajo
        public static float DistEscribir(float escala)
        {
            Camera cam = Camera.main;
            float t = Mathf.Tan((cam != null ? cam.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad);
            // Los bordes de fuera de las hojas estan mas cerca de ti que el lomo (el libro abierto hace una V): mandan ellos
            const float bordes = 0.061f;
            float alto = 0.162f / t, ancho = (AnchoLibro + 0.01f) / (t * Screen.width / Screen.height);
            return escala * (bordes + Mathf.Max(alto, ancho));
        }

        // ---------------- La pantalla: barra, raton y teclas ----------------
        // Devuelve true si el cuaderno se queda con la pantalla
        private bool GuiDiario()
        {
            Event ev = Event.current;
            if (md == ModoDiario.Nada)
            {
                if (Leyendo != null && Leyendo.EsDiario && Leyendo.held != null && modo == Modo.Nada && !GameState.inCursorMenu
                    && ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter))
                { if (exportando != null) Aviso("Wait a moment: the logbook is being exported"); else EntrarDiario(Leyendo); ev.Use(); }
                return false;
            }
            if (capturando || diario == null) return true;
            float e = Escala();
            if (estilo == null) estilo = new GUIStyle(GUI.skin.label);
            estilo.fontSize = Mathf.RoundToInt(15f * e);
            if (md == ModoDiario.Encuadrar) { GuiEncuadrar(ev, e); return true; }
            if (pidiendoNombre) { GuiExportar(ev, e); return true; }   // la ventanita de exportar: el teclado es suyo
            if (pidiendoTapa) { GuiTapa(ev, e); return true; }         // la ventanita de la tapa (titulo y color)

            if (ev.rawType == EventType.MouseUp) { if (seleccionando) { seleccionando = false; if (ancla == cursorT) ancla = -1; } if (boton >= 0 && md == ModoDiario.Dibujar) { diario.Hojas.DibujoCambiado(trazoPag); PaginasSucias = true; } boton = -1; SoltarRecuadro(); if (md == ModoDiario.Encuadrar) return true; }
            if (md == ModoDiario.Calcar && ev.type == EventType.Repaint) FondoCalco(e);
            Rect barra = new Rect((Screen.width - 1220f * e) / 2f, Screen.height - 48f * e, 1220f * e, 44f * e);
            GuiBarra(barra, e);
            if (md == ModoDiario.Nada || md == ModoDiario.Encuadrar) return true;   // un boton ha cambiado de modo o ha terminado

            switch (ev.type)
            {
                case EventType.MouseDown:
                    if (!barra.Contains(Raton())) Pulsar(ev.button);
                    ev.Use();
                    break;
                case EventType.ScrollWheel:
                    if (ev.delta.y != 0f) Rueda(ev.delta.y < 0f ? 1 : -1);
                    ev.Use();
                    break;
                case EventType.KeyDown:
                    Teclear(ev);
                    ev.Use();
                    break;
                case EventType.Repaint:
                    if (md == ModoDiario.Escribir) { SeguirSeleccion(); DibujarCursor(e); }
                    else if (md == ModoDiario.Recuadro) SeguirRecuadro();
                    else { if (boton >= 0) SeguirTrazo(); DibujarPunta(barra, e); }
                    if (Time.unscaledTime < ayudaDiarioHasta) Ayuda(e);
                    break;
            }
            return true;
        }

        private void Ayuda(float e)
        {
            string t = md == ModoDiario.Escribir ? "Click a line to write there     Drag to select: change its size or underline it     Wheel: turn page     Esc: finish"
                     : md == ModoDiario.Recuadro && solo ? "Drag a box on the page, then choose a view: it draws itself     Click a box to choose it, drag it to move it"
                     : md == ModoDiario.Recuadro ? "Drag a box on the page: your traced drawing will go there     Click a box to choose it, drag it to move it"
                     : "Left click: draw     Right click: erase     Wheel: size     Ctrl + Z: undo     Esc: " + (md == ModoDiario.Calcar ? "save for later" : "finish");
            Rect r = new Rect(Screen.width / 2f - 400f * e, 6f * e, 800f * e, 28f * e);
            GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none);
            TextAnchor a = estilo.alignment; estilo.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, t, estilo);
            estilo.alignment = a;
        }

        private void GuiBarra(Rect b, float e)
        {
            GUI.Box(b, GUIContent.none); GUI.Box(b, GUIContent.none);
            float x = b.x + 8f * e, y = b.y + 8f * e, h = 28f * e;
            System.Func<string, float, bool, bool> bot = (t, w, puesto) =>
            {
                Color antes = GUI.backgroundColor;
                if (puesto) GUI.backgroundColor = new Color(1f, 0.8f, 0.35f);
                bool si = GUI.Button(new Rect(x, y, w * e, h), t);
                GUI.backgroundColor = antes;
                x += (w + 4f) * e;
                return si;
            };
            bool calco = md == ModoDiario.Calcar;
            if (!calco)
            {
                if (bot("Write", 62f, md == ModoDiario.Escribir) && md != ModoDiario.Escribir) { PonerModo(ModoDiario.Escribir); return; }
                if (bot("Draw", 62f, md == ModoDiario.Dibujar) && md != ModoDiario.Dibujar) { PonerModo(ModoDiario.Dibujar); return; }
                bool enR = md == ModoDiario.Recuadro;
                if (bot("Trace", 62f, enR && !solo) && !(enR && !solo)) { solo = false; boc = null; PonerModo(ModoDiario.Recuadro); return; }
                if (bot("Sketch", 62f, enR && solo) && !(enR && solo)) { solo = true; boc = null; PonerModo(ModoDiario.Recuadro); return; }
                x += 14f * e;
            }
            if (calco || md == ModoDiario.Dibujar)
            {
                for (int i = 0; i < 3; i++) if (bot(nombresUtil[i], 62f, (int)util == i)) util = (Util)i;
                int u = (int)util;
                GUI.Label(new Rect(x + 4f * e, y + 3f * e, 40f * e, h), "Size", estilo); x += 42f * e;
                tamUtil[u] = GUI.HorizontalSlider(new Rect(x, y + 9f * e, 90f * e, 18f * e), tamUtil[u], tamMin[u], tamMax[u]); x += 98f * e;
                if (bot("Undo", 56f, false)) Deshacer();
            }
            if (calco)
            {
                if (diario.Hojas.FotoDe(boc) != null)
                {
                    x += 8f * e;
                    GUI.Label(new Rect(x, y + 3f * e, 60f * e, h), "Picture", estilo); x += 58f * e;
                    velo = 1f - GUI.HorizontalSlider(new Rect(x, y + 9f * e, 90f * e, 18f * e), 1f - velo, 0f, 1f); x += 98f * e;
                }
                if (bot("New picture", 92f, false)) { EmpezarEncuadre(); return; }
                x = b.xMax - 228f * e;
                if (bot("Save for later", 112f, false)) { DejarCalco(false); return; }
                if (bot("Finished", 96f, false)) { DejarCalco(true); return; }
                return;
            }
            if (md == ModoDiario.Escribir)
            {
                GUI.Label(new Rect(x, y + 3f * e, 50f * e, h), "Letter", estilo); x += 48f * e;
                if (bot("-", 30f, false)) CambiarTam(-1);
                char es = HaySel ? EstiloP[SelIni] : pluma;
                TextAnchor an = estilo.alignment; estilo.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(x, y, 62f * e, h), Maqueta.Nombres[Maqueta.Tam(es)], estilo); x += 66f * e;
                estilo.alignment = an;
                if (bot("+", 30f, false)) CambiarTam(1);
                x += 6f * e;
                if (bot("Underline", 80f, Maqueta.Sub(es))) Subrayar();
                x += 10f * e;
                int ro = diario.Hojas.Rodeo[pagA];
                if (bot(ro == 0 ? "Around drawings: straight" : ro == 1 ? "Around drawings: shape" : "Over drawings", 186f, false))
                {
                    diario.Hojas.Rodeo[pagA] = ro = (ro + 1) % 3; diario.Hojas.TextoSucio = true; PaginasSucias = true;
                    if (ro < 2 && diario.Hojas.ModoReal(pagA) != ro) Aviso("There is too much text for that on this page");
                }
            }
            if (md == ModoDiario.Recuadro)
            {
                if (abocetando != null) GUI.Label(new Rect(x, y + 3f * e, 420f * e, h), "Drawing...", estilo);
                else if (boc == null) GUI.Label(new Rect(x, y + 3f * e, 420f * e, h), "Drag a box where the drawing will go", estilo);
                else
                {
                    if (solo && bot("New sketch", 96f, false)) { EmpezarEncuadre(); return; }
                    if (bot("Keep drawing", 112f, false)) { Calcar(); return; }
                    bool seguro = Time.unscaledTime < seguroHasta;
                    if (bot(seguro ? "Sure? Delete" : "Delete", 100f, seguro))
                    {
                        if (seguro) { diario.Hojas.Quitar(boc); boc = null; seguroHasta = 0f; PaginasSucias = true; }
                        else seguroHasta = Time.unscaledTime + 4f;
                    }
                }
            }
            x = b.xMax - 424f * e;
            if (bot("Cover", 80f, false)) { EmpezarTapa(); return; }
            x = b.xMax - 340f * e;
            if (bot("Export", 80f, false)) { EmpezarExportar(); return; }
            x = b.xMax - 252f * e;
            int pl = Mathf.RoundToInt(diario.amount);
            if (bot("<", 32f, false)) PasarHoja(-1);
            TextAnchor al = estilo.alignment; estilo.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(x, y, 90f * e, h), (pl * 2 + 1) + " - " + (pl * 2 + 2), estilo); x += 94f * e;
            estilo.alignment = al;
            if (bot(">", 32f, false)) PasarHoja(1);
            if (bot("Done", 70f, false)) SalirDiario();
        }

        private void Pulsar(int b)
        {
            int p = -1; Vector2 q;
            if (b > 1) return;
            if (md == ModoDiario.Calcar) { if (!EnMarco(out q)) return; }
            else if (!EnHoja(Raton(), -1, out p, out q)) return;
            if (md == ModoDiario.Escribir) { if (b == 0) ClicTexto(p, q); return; }
            if (p >= 0) pagA = p;
            if (md == ModoDiario.Recuadro) { if (b == 0) PulsarRecuadro(p, q); return; }
            // empieza un trazo
            boton = b; trazoPag = p;
            trazoD = md == ModoDiario.Calcar ? diario.Hojas.Para(boc) : diario.Hojas.Para(p);
            deshacer.Add(new Paso { Pag = p, D = trazoD, Px = (Color32[])trazoD.Px.Clone() });
            if (deshacer.Count > 8) deshacer.RemoveAt(0);
            trazoSuave = trazoUltimo = trazoRaton = q; trazoLargo = 0f; trazoVel = 0f;
            Sello(trazoD, q);
        }

        private void Rueda(int s)
        {
            if (md == ModoDiario.Escribir || md == ModoDiario.Recuadro) { if (!creando && !moviendo) PasarHoja(-s); return; }
            int u = (int)util;
            tamUtil[u] = Mathf.Clamp(tamUtil[u] * (s > 0 ? 1.12f : 1f / 1.12f), tamMin[u], tamMax[u]);
        }

        private void PasarHoja(int s)
        {
            int antes = Mathf.RoundToInt(diario.amount), ahora = Mathf.Clamp(antes + s, 0, Cuaderno.Paginas / 2 - 1);
            if (antes == ahora) return;
            boton = -1; deshacer.Clear(); boc = null; creando = moviendo = false;
            diario.amount = ahora;
            diario.Hojas.GuardarTexto();
            pagA = ahora * 2; seleccionando = false; Mover(TextoP.Length, false);
            PaginasSucias = true;
            if (UISoundPlayer.instance != null) UISoundPlayer.instance.PlayParchmentSound();
        }

        // ---------------- Del raton a la hoja y al reves ----------------
        // En puntos de la pantalla. No vale Event.mousePosition: imprimir las hojas le cambia la escala
        private static Vector2 Raton() { Vector3 m = Input.mousePosition; return new Vector2(m.x, Screen.height - m.y); }
        // Las hojas son rectangulos del libro abierto: esquina de abajo a la izquierda (o), ancho (r) y alto (u)
        private static void Hoja(DatosLibro d, int lado, out Vector3 o, out Vector3 r, out Vector3 u)
        {
            if (d.EsquinasHoja == null)
            {
                d.EsquinasHoja = new Vector3[6];
                Vector3[] v = d.Abierto.vertices;
                for (int k = 0; k < 2; k++)
                {
                    int i = d.Abierto.GetTriangles(k + 1)[0];
                    d.EsquinasHoja[k * 3] = v[i]; d.EsquinasHoja[k * 3 + 1] = v[i + 1] - v[i]; d.EsquinasHoja[k * 3 + 2] = v[i + 3] - v[i];
                }
            }
            o = d.EsquinasHoja[lado * 3]; r = d.EsquinasHoja[lado * 3 + 1]; u = d.EsquinasHoja[lado * 3 + 2];
        }
        // Que hoja y que punto de ella (en puntos, desde arriba a la izquierda). Con 'fija' sigue esa hoja aunque te salgas
        private bool EnHoja(Vector2 raton, int fija, out int pag, out Vector2 q)
        {
            pag = 0; q = Vector2.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(new Vector3(raton.x, Screen.height - raton.y, 0f));
            Vector3 ol = diario.transform.InverseTransformPoint(ray.origin), dl = diario.transform.InverseTransformDirection(ray.direction);
            int izq = Mathf.RoundToInt(diario.amount) * 2;
            for (int lado = 0; lado < 2; lado++)
            {
                if (fija >= 0 && fija != izq + lado) continue;
                Vector3 o, r, u;
                Hoja(diario.Datos, lado, out o, out r, out u);
                Vector3 n = Vector3.Cross(r, u);
                float den = Vector3.Dot(dl, n);
                if (Mathf.Abs(den) < 1e-9f) continue;
                float t = Vector3.Dot(o - ol, n) / den;
                if (t <= 0f) continue;
                Vector3 p = ol + dl * t - o;
                float a = Vector3.Dot(p, r) / r.sqrMagnitude, b = Vector3.Dot(p, u) / u.sqrMagnitude;
                if (fija < 0 && (a < 0f || a > 1f || b < 0f || b > 1f)) continue;
                pag = izq + lado; q = new Vector2(a * PagAncho, (1f - b) * PagAlto);
                return true;
            }
            return false;
        }
        private Vector2 EnPantalla(int pag, Vector2 q)
        {
            Vector3 o, r, u;
            Hoja(diario.Datos, pag % 2, out o, out r, out u);
            Vector3 s = Camera.main.WorldToScreenPoint(diario.transform.TransformPoint(o + r * (q.x / PagAncho) + u * (1f - q.y / PagAlto)));
            return new Vector2(s.x, Screen.height - s.y);
        }

        // ---------------- Escribir ----------------
        // La letra del cuaderno: "La Belle Aurore" de Kimberly Geswein (licencia libre OFL). Va ya dibujada en dos imagenes
        // con todas sus letras (hechas con BibliotecaMod_recursos/letras.py), porque el juego no sabe cargar el .ttf:
        // una de 42 puntos para la pequena y la normal, y otra de 72 para la grande y los titulos.
        // Las que no tiene (ruso, griego...) salen con la letra de los libros.
        private class Glifo { public int X, Y, W, H, Ox, Oy; public float Av; }
        private static readonly float[] escalaLetra = { 32f / 42f, 1f, 54f / 72f, 1f };
        private static Dictionary<char, Glifo>[] glifos;
        private static readonly Texture2D[] texLetra = new Texture2D[2];
        private static readonly Material[] matLetraD = new Material[2];
        private static Material matOtraD;
        private static void PrepararLetraDiario()
        {
            if (glifos != null) return;
            glifos = new[] { new Dictionary<char, Glifo>(), new Dictionary<char, Glifo>() };
            Maqueta.Avance = Avance;
            for (int k = 0; k < 2; k++)
            {
                string nombre = k == 0 ? "letra_diario" : "letra_grande";
                try
                {
                    Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!t.LoadImage(Recurso(nombre + ".png"))) throw new System.Exception("la imagen no se puede leer");
                    // solo hace falta la transparencia: ocupa cuatro veces menos memoria
                    Texture2D a = new Texture2D(t.width, t.height, TextureFormat.Alpha8, true);
                    a.SetPixels32(t.GetPixels32()); a.Apply(true, true);
                    a.wrapMode = TextureWrapMode.Clamp;
                    UnityEngine.Object.Destroy(t);
                    texLetra[k] = a;
                    matLetraD[k] = new Material(letra.material) { mainTexture = a };
                    foreach (string l in System.Text.Encoding.ASCII.GetString(Recurso(nombre + ".txt")).Split('\n'))
                    {
                        string[] n = l.Trim().Split(' ');
                        if (n.Length != 8) continue;
                        glifos[k][(char)int.Parse(n[0])] = new Glifo { X = int.Parse(n[1]), Y = int.Parse(n[2]), W = int.Parse(n[3]), H = int.Parse(n[4]), Ox = int.Parse(n[5]), Oy = int.Parse(n[6]),
                            Av = float.Parse(n[7], System.Globalization.CultureInfo.InvariantCulture) };
                    }
                }
                catch (System.Exception e) { glifos[k].Clear(); Log.LogError("CUADERNO: no he podido preparar la letra; uso la de los libros: " + e.Message); }
            }
            matOtraD = new Material(letra.material);
        }
        private static readonly Dictionary<int, float> avances = new Dictionary<int, float>();
        private static float Avance(char c, int tam)
        {
            float a; int clave = c * 4 + tam;
            if (avances.TryGetValue(clave, out a)) return a;
            CharacterInfo ci; Glifo g;
            if (glifos[tam / 2].TryGetValue(c, out g)) a = g.Av * escalaLetra[tam];
            else
            {
                letra.RequestCharactersInTexture(c.ToString(), Maqueta.Otra[tam], FontStyle.Normal);
                a = letra.GetCharacterInfo(c, out ci, Maqueta.Otra[tam], FontStyle.Normal) ? ci.advance : 0f;
            }
            avances[clave] = a;
            return a;
        }

        private string TextoP { get { return diario.Hojas.Texto[pagA]; } }
        private string EstiloP { get { return diario.Hojas.Estilo[pagA]; } }
        private char pluma = Maqueta.Normal;   // el estilo de lo que se escriba ahora
        private int ancla = -1;                // seleccion: desde aqui hasta el cursor (-1 = nada)
        private bool seleccionando;            // arrastrando el raton por el texto
        private int SelIni { get { return Mathf.Min(ancla, cursorT); } }
        private int SelFin { get { return Mathf.Max(ancla, cursorT); } }
        private bool HaySel { get { return ancla >= 0 && ancla != cursorT; } }

        private void CambiaTexto(string t, string e, int c)
        {
            diario.Hojas.Texto[pagA] = t; diario.Hojas.Estilo[pagA] = e; diario.Hojas.TextoSucio = true;
            cursorT = Mathf.Clamp(c, 0, t.Length); ancla = -1; parpadeo = Time.unscaledTime; PaginasSucias = true;
        }
        // Lleva el cursor a otro sitio (seleccionando = estira la seleccion). La pluma toma el estilo de lo que hay ahi
        private void Mover(int c, bool estirar)
        {
            string t = TextoP, e = EstiloP;
            if (HaySel || estirar) PaginasSucias = true;
            if (!estirar) ancla = -1; else if (ancla < 0) ancla = cursorT;
            cursorT = Mathf.Clamp(c, 0, t.Length); parpadeo = Time.unscaledTime;
            if (cursorT > 0 && t[cursorT - 1] != '\n') pluma = e[cursorT - 1];
            else if (cursorT < t.Length) pluma = e[cursorT];
            else if (cursorT > 0) pluma = e[cursorT - 1];
            else pluma = Maqueta.Normal;
        }
        private void QuitarTrozo(int a, int b) { string t = TextoP, e = EstiloP; CambiaTexto(t.Remove(a, b - a), e.Remove(a, b - a), a); }

        // Que letra hay en ese punto de la hoja
        private int LetraDe(Vector2 q)
        {
            List<Maqueta.Renglon> l = diario.Hojas.Renglones(pagA);
            Maqueta.Renglon r = l[0];
            foreach (Maqueta.Renglon o in l) if (o.Y <= q.y) r = o;
            return Maqueta.LetraEn(TextoP, EstiloP, r, q.x - r.X);
        }

        // Clic: pone ahi el cursor (dos clics = la palabra, tres = el parrafo; con Mayus estira la seleccion).
        // Mas abajo del texto, se llena con renglones en blanco
        private void ClicTexto(int p, Vector2 q)
        {
            if (p != pagA) { pagA = p; ancla = -1; cursorT = 0; PaginasSucias = true; }
            List<Maqueta.Renglon> l = diario.Hojas.Renglones(p);
            Maqueta.Renglon ultimo = l[l.Count - 1];
            if (q.y < ultimo.Y + ultimo.Alto)
            {
                string t = TextoP;
                int c = LetraDe(q), veces = Event.current.clickCount;
                if (veces >= 2 && t.Length > 0)
                {
                    int a = c, b = c;
                    if (veces == 2)
                    {
                        while (a > 0 && !char.IsWhiteSpace(t[a - 1])) a--;
                        while (b < t.Length && !char.IsWhiteSpace(t[b])) b++;
                    }
                    else { a = c == 0 ? 0 : t.LastIndexOf('\n', c - 1) + 1; b = t.IndexOf('\n', c); if (b < 0) b = t.Length; }
                    Mover(a, false); Mover(b, true);
                    return;
                }
                Mover(c, Event.current.shift);
                if (ancla < 0) ancla = cursorT;
                seleccionando = true;
                return;
            }
            string nt = TextoP, ne = EstiloP;
            for (int i = 0; i < 80; i++)
            {
                bool cabe;
                l = diario.Hojas.Probar(p, nt + "\n", ne + Maqueta.Normal, out cabe);
                if (!cabe) break;
                nt += "\n"; ne += Maqueta.Normal; ultimo = l[l.Count - 1];
                if (q.y < ultimo.Y + ultimo.Alto) break;
            }
            if (nt.Length != TextoP.Length) CambiaTexto(nt, ne, nt.Length);
            Mover(nt.Length, false);
        }
        private void SeguirSeleccion()
        {
            int p; Vector2 q;
            if (!seleccionando || !EnHoja(Raton(), pagA, out p, out q)) return;
            int c = LetraDe(q);
            if (c != cursorT) Mover(c, true);
        }

        // Mete letras con el estilo de la pluma (en lugar de lo seleccionado, si lo hay). Si la hoja esta llena y escribes
        // al final, sigue en la siguiente (si esta libre).
        private bool Insertar(string ins)
        {
            char pl = pluma;
            if (HaySel) { pl = EstiloP[SelIni]; QuitarTrozo(SelIni, SelFin); pluma = pl; }
            string t = TextoP, e = EstiloP;
            bool cabe;
            string nt = t.Insert(cursorT, ins), ne = e.Insert(cursorT, new string(pl, ins.Length));
            List<Maqueta.Renglon> l = diario.Hojas.Probar(pagA, nt, ne, out cabe);
            if (cabe) { CambiaTexto(nt, ne, cursorT + ins.Length); return true; }
            // Los renglones en blanco que quedan por debajo no cuentan: fuera, y se prueba otra vez
            if (cursorT < t.Length && t.Substring(cursorT).Trim().Length == 0) { CambiaTexto(t.Substring(0, cursorT), e.Substring(0, cursorT), cursorT); pluma = pl; return Insertar(ins); }
            if (t.Length > 0 && t.Trim().Length == 0) { CambiaTexto("", "", 0); pluma = pl; return Insertar(ins); }   // solo habia renglones en blanco
            if (t.Length == 0 && diario.Hojas.Rodeo[pagA] < 2) { Aviso("No room left on this page. To write over the drawings, change 'Around drawings' below"); return false; }
            // Lo que no cabe pasa al principio de la hoja siguiente, delante de lo que ya haya alli (si tiene sitio)
            Cuaderno h = diario.Hojas;
            Maqueta.Renglon f = l.Find(o => o.Fuera);
            int sig = pagA + 1, cur = cursorT + ins.Length;
            if (f == null || f.Ini == 0 || sig >= Cuaderno.Paginas) { Aviso("This page is full"); return false; }
            string rt = nt.Substring(f.Ini), re = ne.Substring(f.Ini), st = h.Texto[sig], se = h.Estilo[sig];
            if (st.Trim().Length == 0) st = se = "";
            else if (rt.Length > 0 && !char.IsWhiteSpace(rt[rt.Length - 1])) { rt += " "; re += re[re.Length - 1]; }
            h.Probar(sig, rt + st, re + se, out cabe);
            if (!cabe) { Aviso("This page is full, and the next one too"); return false; }
            int hasta = nt.Substring(0, f.Ini).TrimEnd('\n').Length;
            h.Texto[sig] = rt + st; h.Estilo[sig] = re + se;
            CambiaTexto(nt.Substring(0, hasta), ne.Substring(0, hasta), Mathf.Min(cur, hasta));
            if (cur >= f.Ini)   // el cursor se va con lo que ha pasado
            {
                if (pagA % 2 == 1) PasarHoja(1); else pagA++;
                cursorT = cur - f.Ini; ancla = -1; PaginasSucias = true;
            }
            pluma = pl;
            return true;
        }
        // Intro: sigue con la misma letra, menos despues de un titulo
        private void NuevoParrafo()
        {
            string t = TextoP;
            if (Maqueta.Tam(pluma) == 3 && !HaySel && (cursorT >= t.Length || t[cursorT] == '\n')) pluma = Maqueta.Normal;
            Insertar("\n");
        }
        // Cambia el estilo de lo seleccionado; si no hay nada seleccionado, el de lo que se escriba a partir de ahora
        private void CambiarEstilo(System.Func<char, char> cambio)
        {
            parpadeo = Time.unscaledTime;
            if (!HaySel) { pluma = cambio(pluma); return; }
            System.Text.StringBuilder sb = new System.Text.StringBuilder(EstiloP);
            for (int i = SelIni; i < SelFin; i++) sb[i] = cambio(sb[i]);
            bool cabe;
            diario.Hojas.Probar(pagA, TextoP, sb.ToString(), out cabe);
            if (!cabe) { Aviso("It doesn't fit on this page"); return; }
            int a = ancla, c = cursorT;
            CambiaTexto(TextoP, sb.ToString(), c);
            ancla = a;   // sigue seleccionado
        }
        private void CambiarTam(int s) { CambiarEstilo(e => Maqueta.Est(Mathf.Clamp(Maqueta.Tam(e) + s, 0, 3), Maqueta.Sub(e))); }
        private void Subrayar()
        {
            bool poner = !Maqueta.Sub(pluma);
            if (HaySel) { poner = false; for (int i = SelIni; i < SelFin; i++) if (!Maqueta.Sub(EstiloP[i])) poner = true; }   // si ya lo esta todo, se quita
            CambiarEstilo(e => Maqueta.Est(Maqueta.Tam(e), poner));
        }

        private void Teclear(Event ev)
        {
            KeyCode k = ev.keyCode;
            if (md == ModoDiario.Calcar)
            {
                if (k == KeyCode.Escape) DejarCalco(false);
                else if (k == KeyCode.Z && ev.control) Deshacer();
                return;
            }
            if (k == KeyCode.Escape) { SalirDiario(); return; }
            if (k == KeyCode.PageDown) { PasarHoja(1); return; }
            if (k == KeyCode.PageUp) { PasarHoja(-1); return; }
            if (md != ModoDiario.Escribir) { if (md == ModoDiario.Dibujar && k == KeyCode.Z && ev.control) Deshacer(); return; }
            string t = TextoP;
            cursorT = Mathf.Clamp(cursorT, 0, t.Length);
            bool may = ev.shift, ctrl = ev.control && !ev.alt;   // Ctrl + Alt = Alt Gr (@ # en teclado espanol)
            switch (k)
            {
                case KeyCode.Return: case KeyCode.KeypadEnter: NuevoParrafo(); return;
                case KeyCode.Tab: Insertar("    "); return;
                case KeyCode.Backspace:
                    if (HaySel) QuitarTrozo(SelIni, SelFin);
                    else if (cursorT > 0) QuitarTrozo(cursorT - 1, cursorT);
                    else if (pagA > 0) { if (pagA % 2 == 0) { PasarHoja(-1); pagA++; } else pagA--; Mover(TextoP.Length, false); }
                    return;
                case KeyCode.Delete:
                    if (HaySel) QuitarTrozo(SelIni, SelFin); else if (cursorT < t.Length) QuitarTrozo(cursorT, cursorT + 1);
                    return;
                case KeyCode.LeftArrow: Mover(HaySel && !may ? SelIni : cursorT - 1, may); return;
                case KeyCode.RightArrow: Mover(HaySel && !may ? SelFin : cursorT + 1, may); return;
                case KeyCode.UpArrow: case KeyCode.DownArrow: case KeyCode.Home: case KeyCode.End:
                {
                    List<Maqueta.Renglon> l = diario.Hojas.Renglones(pagA);
                    int r = Maqueta.RenglonDe(l, cursorT);
                    float x = k == KeyCode.Home ? -1f : k == KeyCode.End ? 99999f : l[r].X + Maqueta.AnchoHasta(t, EstiloP, l[r].Ini, cursorT);
                    if (k == KeyCode.UpArrow) r--; else if (k == KeyCode.DownArrow) r++;
                    if (r >= 0 && r < l.Count) Mover(Maqueta.LetraEn(t, EstiloP, l[r], x - l[r].X), may);
                    return;
                }
            }
            if (ctrl)
            {
                if (k == KeyCode.U) Subrayar();
                else if (k == KeyCode.A) { Mover(0, false); Mover(t.Length, true); }
                else if ((k == KeyCode.C || k == KeyCode.X) && HaySel)
                {
                    GUIUtility.systemCopyBuffer = t.Substring(SelIni, SelFin - SelIni);
                    if (k == KeyCode.X) QuitarTrozo(SelIni, SelFin);
                }
                else if (k == KeyCode.V)
                {
                    string s = (GUIUtility.systemCopyBuffer ?? "").Replace("\r", "").Replace('\t', ' ');
                    for (int i = 0; i < s.Length && i < 20000; i++) if ((s[i] == '\n' || s[i] >= ' ') && !Insertar(s[i].ToString())) break;
                }
                return;
            }
            char c = ev.character;
            if (c < ' ' || c == 127 || char.IsSurrogate(c)) return;
            Insertar(c.ToString());
        }

        private void DibujarCursor(float e)
        {
            if (glifos == null || Mathf.Repeat(Time.unscaledTime - parpadeo, 1f) > 0.55f) return;
            string t = TextoP;
            cursorT = Mathf.Clamp(cursorT, 0, t.Length);
            List<Maqueta.Renglon> l = diario.Hojas.Renglones(pagA);
            Maqueta.Renglon r = l[Maqueta.RenglonDe(l, cursorT)];
            if (r.Fuera) return;
            float x = r.X + Mathf.Min(Maqueta.AnchoHasta(t, EstiloP, r.Ini, cursorT), r.Ancho + 10f);
            int pt = Maqueta.Tam(pluma);   // el cursor, del tamano de lo que vas a escribir
            float by = r.Y + r.Base, ba = by - Maqueta.Base[pt] + Maqueta.Alto[pt] * 0.1f;
            Vector2 a = EnPantalla(pagA, new Vector2(x, ba)), b = EnPantalla(pagA, new Vector2(x, ba + Maqueta.Alto[pt] * 0.8f));
            Color antes = GUI.color;
            GUI.color = new Color(0.12f, 0.08f, 0.05f, 0.9f);
            GUI.DrawTexture(new Rect(a.x - e, a.y, 2f * e, b.y - a.y), Texture2D.whiteTexture);
            GUI.color = antes;
        }

        // ---------------- Dibujar ----------------
        private void SeguirTrazo()
        {
            int p; Vector2 q;
            if (trazoD == null || trazoD.Tex == null) { boton = -1; return; }
            if (md == ModoDiario.Calcar) EnMarco(out q);   // aunque te salgas del marco, el trazo sigue
            else if (!EnHoja(Raton(), trazoPag, out p, out q)) { boton = -1; return; }
            Cuaderno.Dibujo d = trazoD;
            float rad = tamUtil[boton == 1 ? (int)Util.Goma : (int)util], dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f);
            // La punta persigue al raton en pasitos: se come los temblores y los trazos rapidos salen curvos, no a esquinas
            const int pasitos = 10;
            float sigue = 1f - Mathf.Exp(-dt / pasitos / 0.035f);
            for (int s = 1; s <= pasitos; s++)
            {
                trazoSuave = Vector2.Lerp(trazoSuave, Vector2.Lerp(trazoRaton, q, (float)s / pasitos), sigue);
                float dist = Vector2.Distance(trazoSuave, trazoUltimo);
                if (dist < 0.5f) continue;
                trazoVel = Mathf.Lerp(trazoVel, dist / (dt / pasitos), 0.06f);
                int n = Mathf.Min(1000, Mathf.CeilToInt(dist / Mathf.Max(0.5f, rad * 0.2f)));
                for (int i = 1; i <= n; i++) { trazoLargo += dist / n; Sello(d, Vector2.Lerp(trazoUltimo, trazoSuave, (float)i / n)); }
                trazoUltimo = trazoSuave;
            }
            trazoRaton = q;
        }

        // Una huella de la punta. El dibujo es una hoja transparente: lo opaco es la tinta
        private void Sello(Cuaderno.Dibujo d, Vector2 q)
        {
            Util u = boton == 1 ? Util.Goma : util;
            float rad = tamUtil[(int)u];
            if (u == Util.Pluma)   // se afina un poco a lo largo del trazo y al ir deprisa
                rad = Mathf.Max(0.6f, rad * Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(trazoLargo / (rad * 50f))) * Mathf.Clamp(1.1f - trazoVel / 5000f, 0.6f, 1.1f));
            int an = d.W, al = d.H;
            float qx = q.x, qy = al - q.y;   // en la imagen, la fila 0 es la de abajo
            int x0 = Mathf.Max(0, (int)(qx - rad - 1)), x1 = Mathf.Min(an - 1, (int)(qx + rad + 1));
            int y0 = Mathf.Max(0, (int)(qy - rad - 1)), y1 = Mathf.Min(al - 1, (int)(qy + rad + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - qx, dy = y + 0.5f - qy, dd = Mathf.Sqrt(dx * dx + dy * dy);
                    float cubre = Mathf.Clamp01(rad + 0.5f - dd);
                    if (cubre <= 0f) continue;
                    int i = y * an + x;
                    Color32 c = d.Px[i];
                    if (u == Util.Goma)
                    {
                        if (c.a == 0) continue;
                        float a = c.a * (1f - 0.5f * cubre * (1f - 0.6f * dd / rad));
                        c.a = a < 6f ? (byte)0 : (byte)a;
                        d.Px[i] = c;
                        continue;
                    }
                    float viejo = c.a / 255f, nuevo; Color32 tinta;
                    if (u == Util.Pluma) { tinta = new Color32(34, 26, 24, 255); cubre *= 0.96f; nuevo = Mathf.Max(viejo, cubre); }
                    else
                    {
                        tinta = new Color32(70, 68, 70, 255);
                        float g = granoPapel[(y & 255) * 256 + (x & 255)];
                        cubre *= 0.2f * Mathf.Clamp01(g * 1.7f - 0.2f) * (1f - 0.4f * dd / rad);
                        nuevo = Mathf.Max(viejo, Mathf.Min(viejo + (1f - viejo) * cubre, 0.35f + 0.5f * g));
                    }
                    float k = viejo <= 0.01f ? 1f : cubre;
                    d.Px[i] = new Color32(Mezcla(c.r, tinta.r, k), Mezcla(c.g, tinta.g, k), Mezcla(c.b, tinta.b, k), (byte)(nuevo * 255f));
                }
            d.Subir = true; d.Guardar = true;
            if (md != ModoDiario.Calcar) PaginasSucias = true;
        }

        private void Deshacer()
        {
            boton = -1;
            if (deshacer.Count == 0) return;
            Paso s = deshacer[deshacer.Count - 1];
            deshacer.RemoveAt(deshacer.Count - 1);
            s.D.Px = s.Px; s.D.Subir = true; s.D.Guardar = true; PaginasSucias = true;
            if (s.Pag >= 0) diario.Hojas.DibujoCambiado(s.Pag);
        }

        private void DibujarPunta(Rect barra, float e)
        {
            Vector2 m = Raton();
            int p; Vector2 q;
            if (barra.Contains(m)) return;
            float rad = tamUtil[boton == 1 ? (int)Util.Goma : (int)util], r;
            if (md == ModoDiario.Calcar)
            {
                if (!EnMarco(out q)) return;
                r = rad * MarcoCalco(boc).width / diario.Hojas.Ver(boc).W;
            }
            else
            {
                if (!EnHoja(m, -1, out p, out q)) return;
                r = Vector2.Distance(EnPantalla(p, q), EnPantalla(p, q + new Vector2(rad, 0f)));
            }
            r = Mathf.Max(3f * e, r);
            Color antes = GUI.color;
            GUI.color = new Color(0.1f, 0.06f, 0.03f, 0.7f);
            GUI.DrawTexture(new Rect(m.x - r, m.y - r, r * 2f, r * 2f), Aro());
            GUI.color = antes;
        }

        // ---------------- Los recuadros de la hoja ----------------
        private void PulsarRecuadro(int p, Vector2 q)
        {
            seguroHasta = 0f;
            if (abocetando != null) return;   // primero que acabe el dibujo
            List<Cuaderno.Boceto> l = diario.Hojas.Bocetos;
            for (int i = l.Count - 1; i >= 0; i--)
                if (l[i].Pag == p && l[i].R.Contains(q)) { boc = l[i]; moviendo = true; agarre = q - boc.R.center; PaginasSucias = true; return; }
            boc = null; creando = true; esquina = q; nuevoR = new Rect(q.x, q.y, 0f, 0f);
            PaginasSucias = true;
        }
        private void SeguirRecuadro()
        {
            int p; Vector2 q;
            if ((!creando && !moviendo) || !EnHoja(Raton(), moviendo ? -1 : pagA, out p, out q)) return;
            if (creando)
            {
                q = new Vector2(Mathf.Clamp(q.x, 12f, PagAncho - 12f), Mathf.Clamp(q.y, 12f, PagAlto - 12f));
                nuevoR = Rect.MinMaxRect(Mathf.Min(q.x, esquina.x), Mathf.Min(q.y, esquina.y), Mathf.Max(q.x, esquina.x), Mathf.Max(q.y, esquina.y));
            }
            else
            {
                Rect a = boc.R;
                Rect n = new Rect(Mathf.Round(Mathf.Clamp(q.x - agarre.x - a.width / 2f, 0f, PagAncho - a.width)), Mathf.Round(Mathf.Clamp(q.y - agarre.y - a.height / 2f, 0f, PagAlto - a.height)), a.width, a.height);
                if (n == a && p == boc.Pag) return;
                boc.R = n; boc.Pag = p; pagA = p; diario.Hojas.Movido();
            }
            PaginasSucias = true;
        }
        private void SoltarRecuadro()
        {
            moviendo = false;
            if (!creando) return;
            creando = false; PaginasSucias = true;
            if (nuevoR.width < 70f || nuevoR.height < 70f) { if (nuevoR.width + nuevoR.height > 20f) Aviso("Make the box a bit bigger"); return; }
            boc = diario.Hojas.NuevoBoceto(pagA, new Rect(Mathf.Round(nuevoR.x), Mathf.Round(nuevoR.y), Mathf.Round(nuevoR.width), Mathf.Round(nuevoR.height)));
            bocNuevo = true;
            EmpezarEncuadre();
        }
        private bool bocNuevo;   // recien hecho y sin foto: si te echas atras, se quita

        // ---------------- Encuadrar la vista ----------------
        // El marco en la pantalla, con la forma del recuadro y lo mas grande que quepa
        private static Rect MarcoCalco(Cuaderno.Boceto b)
        {
            float w = Screen.width * 0.86f, h = Screen.height * 0.84f, k = Mathf.Min(w / b.R.width, h / b.R.height);
            w = Mathf.Round(b.R.width * k); h = Mathf.Round(b.R.height * k);
            return new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Round(Screen.height * 0.485f - h / 2f), w, h);
        }
        // El punto del dibujo (en sus puntos, desde arriba) donde esta el raton; false si esta fuera del marco
        private bool EnMarco(out Vector2 q)
        {
            Rect m = MarcoCalco(boc); Vector2 a = Raton(); Cuaderno.Dibujo d = diario.Hojas.Ver(boc);
            q = new Vector2((a.x - m.x) / m.width * d.W, (a.y - m.y) / m.height * d.H);
            return m.Contains(a);
        }

        private void EmpezarEncuadre()
        {
            md = ModoDiario.Encuadrar; boton = -1; creando = moviendo = false;
            VerLibro(false);   // que el cuaderno no tape la vista
            TecladoNuestro = false; SoloMirar = true;
            MouseLook.ToggleMouseLookAndCursor(true);
        }
        private void VolverDeEncuadrar(bool conFoto)
        {
            if (md != ModoDiario.Encuadrar) return;
            SoloMirar = false; TecladoNuestro = true;
            MouseLook.ToggleMouseLookAndCursor(false);
            if (solo && (conFoto || !bocNuevo))
            {
                bocNuevo = false;
                VerLibro(true);
                PonerModo(ModoDiario.Recuadro);
                if (conFoto) StartCoroutine(Abocetar(diario.Hojas, boc));
                return;
            }
            if (conFoto || !bocNuevo) { bocNuevo = false; Calcar(); return; }
            bocNuevo = false;
            diario.Hojas.Quitar(boc); boc = null;
            VerLibro(true);
            PonerModo(ModoDiario.Recuadro);
        }
        private void GuiEncuadrar(Event ev, float e)
        {
            Rect m = MarcoCalco(boc);
            if (ev.type == EventType.Repaint)
            {
                Color antes = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.8f);
                Borde(m, Mathf.Round(2f * e));
                GUI.color = antes;
                TextAnchor a = estilo.alignment; estilo.alignment = TextAnchor.MiddleCenter;
                GUI.Label(new Rect(0f, m.yMax + 6f * e, Screen.width, 30f * e), "Walk and look for the view you want to " + (solo ? "sketch" : "trace") + "     Left click or Enter: take it     Right click or Esc: go back", estilo);
                estilo.alignment = a;
                return;
            }
            bool intro = ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter);
            if (intro || (ev.type == EventType.MouseDown && ev.button == 0)) { ev.Use(); StartCoroutine(FotoDiario(m)); }
            else if ((ev.type == EventType.MouseDown && ev.button == 1) || (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)) { ev.Use(); VolverDeEncuadrar(false); }
        }
        private IEnumerator FotoDiario(Rect m)
        {
            capturando = true;   // este fotograma sale sin nuestro marco
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            capturando = false;
            if (diario == null || boc == null || md != ModoDiario.Encuadrar) yield break;
            bool bien = false;
            try
            {
                int w = (int)m.width, h = (int)m.height;
                Texture2D grande = new Texture2D(w, h, TextureFormat.RGB24, false);
                grande.ReadPixels(new Rect(m.x, Screen.height - m.yMax, w, h), 0, 0);
                grande.Apply(false);
                float k = Mathf.Min(1f, 1280f / Mathf.Max(w, h));
                int fw = Mathf.RoundToInt(w * k), fh = Mathf.RoundToInt(h * k);
                RenderTexture rt = RenderTexture.GetTemporary(fw, fh, 0), antes = RenderTexture.active;
                Graphics.Blit(grande, rt);
                RenderTexture.active = rt;
                Texture2D f = new Texture2D(fw, fh, TextureFormat.RGB24, false);
                f.ReadPixels(new Rect(0, 0, fw, fh), 0, 0);
                f.Apply(false);
                f.wrapMode = TextureWrapMode.Clamp;
                RenderTexture.active = antes;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(grande);
                QuitarPuntoDeMira(f, (Screen.width / 2f - m.x) * k, (m.yMax - Screen.height / 2f) * k, 9f * Mathf.Max(1f, Screen.height / 1080f) * k);
                diario.Hojas.PonerFoto(boc, f);
                bien = true;
                // La puerta para otros mods: la camara aun esta en la vista que se ha cogido
                BooksAndPaints.Logbooks.AvisarFoto(diario.Id, boc.N, boc.Pag + 1, new Rect(m.x, Screen.height - m.yMax, m.width, m.height), solo);
            }
            catch (System.Exception ex) { Logger.LogWarning("CUADERNO: no he podido hacer la foto: " + ex.Message); }
            VolverDeEncuadrar(bien);
        }

        // El puntito del centro de la pantalla no es parte de la vista: se tapa con lo que hay a su izquierda y a su derecha
        private static void QuitarPuntoDeMira(Texture2D f, float cx, float cy, float r)
        {
            int y0 = Mathf.CeilToInt(cy - r), y1 = Mathf.FloorToInt(cy + r);
            if (y0 < 0 || y1 >= f.height || cx - r - 2f < 0f || cx + r + 2f >= f.width) return;
            for (int y = y0; y <= y1; y++)
            {
                int a = Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0f, r * r - (y - cy) * (y - cy)))), i = Mathf.RoundToInt(cx) - a - 1, d = Mathf.RoundToInt(cx) + a + 1;
                Color p = f.GetPixel(i, y), q = f.GetPixel(d, y);
                for (int x = i + 1; x < d; x++) f.SetPixel(x, y, Color.Lerp(p, q, (x - i) / (float)(d - i)));
            }
            f.Apply(false);
        }

        // ---------------- El boceto automatico (Sketch) ----------------
        private bool solo;                           // el recuadro se dibuja solo, en vez de calcarlo tu
        private static Cuaderno.Boceto abocetando;   // el que se esta dibujando ahora mismo
        private IEnumerator Abocetar(Cuaderno c, Cuaderno.Boceto b)
        {
            Texture2D foto = c.FotoDe(b);
            if (foto == null || abocetando != null) yield break;
            abocetando = b;
            Color32[] px = foto.GetPixels32();
            int fw = foto.width, fh = foto.height, w, h, sem = UnityEngine.Random.Range(1, 100000);
            float ancho = b.R.width;
            Cuaderno.Medidas(b, out w, out h);
            // Las cuentas, en segundo plano: tardan alrededor de un segundo y el juego no se para
            float[] lapiz = null; string fallo = null; bool listo = false;
            System.Threading.ThreadPool.QueueUserWorkItem(o =>
            {
                try { lapiz = Lapiz.Dibujar(px, fw, fh, w, h, ancho, sem); }
                catch (System.Exception e) { fallo = e.ToString(); }
                System.Threading.Thread.MemoryBarrier();
                listo = true;
            });
            while (!listo) yield return null;
            if (lapiz == null)
            {
                Logger.LogError("CUADERNO: no he podido hacer el boceto: " + fallo);
                abocetando = null; Aviso("The sketch could not be made"); yield break;
            }
            if (!c.Bocetos.Contains(b)) { abocetando = null; yield break; }
            Cuaderno.Dibujo d = c.Para(b);
            Color32[] final = new Color32[w * h];
            for (int i = 0; i < final.Length; i++)
            {
                float g = granoPapel[((i / w) & 255) * 256 + ((i % w) & 255)], v = lapiz[i];
                v = Mathf.Min(0.9f, v * (0.62f + 0.62f * g) - (v < 0.6f ? 0.10f * (1f - g) : 0f));
                final[i] = new Color32(62, 58, 58, v <= 0.02f ? (byte)0 : (byte)(v * 255f));
            }
            // Se guarda ya entero; lo que sigue es solo verlo aparecer, como si lo fueran dibujando
            d.Px = final; d.Subir = d.Guardar = true; b.Izq = null;
            c.Terminar(b); c.Guardar();
            if (c.Texto[b.Pag].Trim().Length > 0 && c.Rodeo[b.Pag] < 2 && c.ModoReal(b.Pag) == 2) Aviso("The text doesn't fit around the drawing, so it goes over it");
            if (Leyendo == null || !Leyendo.EsDiario || Leyendo.Hojas != c) { c.SoltarMenos(-1); abocetando = null; yield break; }   // has cerrado el cuaderno mientras tanto
            float t0 = Time.unscaledTime; const float dura = 3.2f;
            Color32[] parte = new Color32[final.Length];
            while (b.D == d && d.Tex != null && Time.unscaledTime - t0 < dura)
            {
                float pr = (Time.unscaledTime - t0) / dura * 1.3f;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        Color32 f = final[i];
                        if (f.a > 0)
                        {
                            // de arriba a la izquierda hacia abajo a la derecha, a golpes de lapiz
                            int raya = (x - y + 4096) / 11; uint az = (uint)raya * 2654435761u; az ^= az >> 15;
                            float cuando = 0.5f * ((float)x / w + 1f - (float)y / h) + 0.28f * ((az & 1023) / 1023f);
                            float ver = (pr - cuando) * 12f;
                            if (ver < 1f) f.a = ver <= 0f ? (byte)0 : (byte)(f.a * ver);
                        }
                        parte[i] = f;
                    }
                d.Tex.SetPixels32(parte); d.Tex.Apply(true); d.Subir = false;
                PaginasSucias = true;
                yield return new WaitForSecondsRealtime(0.05f);
            }
            if (b.D == d && d.Tex != null) { d.Subir = true; PaginasSucias = true; }
            abocetando = null;
        }

        // ---------------- Calcar a pantalla completa ----------------
        private void Calcar()
        {
            VerLibro(false);
            // Tamano de las puntas: que en la hoja, en pequeno, la linea siga viendose
            float k = diario.Hojas.Ver(boc).W / boc.R.width;
            tamCalco[0] = Mathf.Clamp(0.9f * k, 1.6f, tamMaxCalco[0]); tamCalco[1] = Mathf.Clamp(1.1f * k, 2f, tamMaxCalco[1]);
            if (util == Util.Goma) util = Util.Pluma;
            deshacer.Clear();
            PonerModo(ModoDiario.Calcar);
        }
        private void DejarCalco(bool terminado)
        {
            boc.Izq = null;   // el texto se vuelve a repartir alrededor de lo dibujado
            if (terminado) diario.Hojas.Terminar(boc);
            diario.Hojas.Guardar();
            deshacer.Clear(); trazoD = null;
            VerLibro(true);
            PonerModo(ModoDiario.Recuadro);
        }
        // Lo de detras oscurecido, la foto, un velo de papel encima y el dibujo
        private void FondoCalco(float e)
        {
            Rect m = MarcoCalco(boc);
            Color antes = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            Texture2D foto = diario.Hojas.FotoDe(boc);
            if (foto != null) { GUI.color = Color.white; GUI.DrawTexture(m, foto); }
            GUI.color = new Color(0.93f, 0.89f, 0.80f, foto != null ? velo : 1f);
            GUI.DrawTexture(m, Texture2D.whiteTexture);
            Cuaderno.Dibujo d = diario.Hojas.Ver(boc);
            Cuaderno.Actualizar(d);
            GUI.color = Color.white;
            GUI.DrawTexture(m, d.Tex);
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            Borde(m, Mathf.Round(2f * e));
            GUI.color = antes;
        }

        // ---------------- Imprimir las dos hojas ----------------
        // Desde OnGUI (repintado), cuando algo cambia: papel, la foto de calcar, el dibujo y el texto
        private void ImprimirDiario(LibroItem l)
        {
            int pliego = Mathf.Clamp(Mathf.RoundToInt(l.amount), 0, Cuaderno.Paginas / 2 - 1);
            l.amount = pliego;
            PrepararLetraDiario();
            Cuaderno c = l.Hojas;
            c.SoltarMenos(pliego);
            if (PagIzq == null) PagIzq = NuevaPagina();
            if (PagDer == null) PagDer = NuevaPagina();
            RenderTexture antes = RenderTexture.active;
            Matrix4x4 mAntes = GUI.matrix;
            Color cAntes = GUI.color;
            // Importante: la escala se pone ANTES de dibujar en la hoja (y se quita despues). Si se cambia con la hoja ya puesta,
            // Unity la aplica dos veces y todo sale estirado y fuera de sitio
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / (float)PagAncho, Screen.height / (float)PagAlto, 1f));
            for (int lado = 0; lado < 2; lado++)
            {
                int p = pliego * 2 + lado;
                RenderTexture.active = lado == 0 ? PagIzq : PagDer;
                PintarHoja(l, c, p, md == ModoDiario.Recuadro && l == diario);
            }
            RenderTexture.active = antes;
            GUI.matrix = mAntes;
            GUI.color = cAntes;
            l.PonerPaginas();
            PaginasSucias = false;
        }

        // Una hoja entera en la hoja activa (RenderTexture.active), con la escala ya puesta: papel, manchas, dibujos y texto
        private void PintarHoja(LibroItem l, Cuaderno c, int p, bool recuadros)
        {
            Cuaderno.Dibujo d = c.Ver(p);
            Cuaderno.Actualizar(d);
            foreach (Cuaderno.Boceto b in c.Bocetos) if (b.Pag == p) Cuaderno.Actualizar(c.Ver(b));
            GL.Clear(true, true, new Color(0.93f, 0.89f, 0.80f));
            GUI.color = Color.white;
            Texture papel = l.Datos.Cuero != null ? l.Datos.Cuero.mainTexture : null;
            if (papel != null)
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, PagAncho, PagAlto), papel,
                    new Rect(TPapel.x / 1024f, 1f - (TPapel.y + TPapel.height) / 1024f, TPapel.width / 1024f, TPapel.height / 1024f));
            Gastada(c.Id, p);
            if (d != null) GUI.DrawTexture(new Rect(0, 0, PagAncho, PagAlto), d.Tex);
            foreach (Cuaderno.Boceto b in c.Bocetos)
            {
                if (b.Pag != p) continue;
                GUI.DrawTexture(b.R, c.Ver(b).Tex);
                if (!recuadros) continue;
                GUI.color = b == boc ? new Color(0.75f, 0.3f, 0.1f, 1f) : new Color(0.4f, 0.3f, 0.2f, 0.45f);
                Borde(b.R, b == boc ? 4f : 2f);
                GUI.color = Color.white;
            }
            if (recuadros && creando && pagA == p) { GUI.color = new Color(0.75f, 0.3f, 0.1f, 1f); Borde(nuevoR, 4f); GUI.color = Color.white; }
            List<Maqueta.Renglon> lineas = c.Renglones(p);
            Rayas(c.Texto[p], c.Estilo[p], lineas, md == ModoDiario.Escribir && l == diario && p == pagA && HaySel);
            TextoHoja(c.Texto[p], c.Estilo[p], lineas, (p + 1).ToString());
        }

        // ---------------- Exportar a .epub (para compartirlo) ----------------
        // Cada hoja, de la primera a la ultima con algo, se imprime como en el libro y se guarda como imagen (jpg).
        // Se hace una hoja en cada repintado, para no parar el juego; mientras tanto no se puede escribir en el cuaderno.
        private static BepInEx.Configuration.ConfigEntry<string> TituloExport, AutorExport;
        public static string CarpetaExportados { get { return Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "BooksAndPaints"), "Exported logbooks"); } }
        private class Exportacion { public Cuaderno C; public LibroItem L; public int Hasta, Sig, Volteo = -1; public List<byte[]> Hojas = new List<byte[]>(); public RenderTexture Rt; public Texture2D Lee; }
        private Exportacion exportando;

        // Al pulsar Export sale una ventanita para poner tu nombre (y un titulo, si quieres). Se recuerdan para la proxima vez
        private bool pidiendoNombre;
        private string nombreTmp = "", tituloTmp = "";
        // ---- Cover: titulo y color de la tapa de este logbook ----
        private bool pidiendoTapa;
        private string tituloTapaTmp = "";
        private int colorTapaTmp;
        private void EmpezarTapa()
        {
            if (diario == null) return;
            TapaPropia t = diario.TapaDiario ?? LeerTapa(diario.Id);
            tituloTapaTmp = t.Titulo; colorTapaTmp = t.Color;
            pidiendoTapa = true; primeraVez = true;
        }
        private void GuiTapa(Event ev, float e)
        {
            Rect r = new Rect(Screen.width / 2f - 280f * e, Screen.height / 2f - 140f * e, 560f * e, 280f * e);
            GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none);
            GUIStyle tf = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(17f * e) };
            GUIStyle tit = new GUIStyle(estilo) { fontSize = Mathf.RoundToInt(19f * e), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            float x = r.x + 24f * e, w = r.width - 48f * e, y = r.y + 14f * e;
            GUI.Label(new Rect(r.x, y, r.width, 28f * e), "Logbook cover", tit); y += 38f * e;
            GUI.Label(new Rect(x, y, w, 24f * e), "Title on the cover (leave it empty for \"Ship's Log\")", estilo); y += 24f * e;
            GUI.SetNextControlName("bnp_tapa");
            tituloTapaTmp = GUI.TextField(new Rect(x, y, w, 30f * e), tituloTapaTmp, 30, tf); y += 42f * e;
            GUI.Label(new Rect(x, y, w, 24f * e), "Colour: " + NombresColor[colorTapaTmp], estilo); y += 26f * e;
            float lado = 50f * e, hueco = (w - lado * ColoresTapa.Length) / (ColoresTapa.Length - 1);
            for (int i = 0; i < ColoresTapa.Length; i++)
            {
                Rect m = new Rect(x + i * (lado + hueco), y, lado, lado);
                if (i == colorTapaTmp && ev.type == EventType.Repaint) { Color a = GUI.color; GUI.color = new Color(1f, 0.8f, 0.35f); GUI.DrawTexture(new Rect(m.x - 3f * e, m.y - 3f * e, m.width + 6f * e, m.height + 6f * e), Texture2D.whiteTexture); GUI.color = a; }
                if (ev.type == EventType.Repaint) { Color a = GUI.color; GUI.color = ColoresTapa[i]; GUI.DrawTexture(m, Texture2D.whiteTexture); GUI.color = a; }
                if (ev.type == EventType.MouseDown && ev.button == 0 && m.Contains(ev.mousePosition)) { colorTapaTmp = i; ev.Use(); }
            }
            if (primeraVez && ev.type == EventType.Repaint) { GUI.FocusControl("bnp_tapa"); primeraVez = false; }
            float by = r.yMax - 42f * e;
            bool si = GUI.Button(new Rect(r.center.x - 130f * e, by, 120f * e, 30f * e), "OK");
            bool no = GUI.Button(new Rect(r.center.x + 10f * e, by, 120f * e, 30f * e), "Cancel");
            if (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)) { si = true; ev.Use(); }
            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape) { no = true; ev.Use(); }
            if (ev.type == EventType.MouseDown && !r.Contains(ev.mousePosition)) ev.Use();
            if (no) { pidiendoTapa = false; GUI.FocusControl(null); return; }
            if (!si) return;
            pidiendoTapa = false; GUI.FocusControl(null);
            TapaPropia t = new TapaPropia { Titulo = tituloTapaTmp.Trim(), Color = colorTapaTmp };
            GuardarTapa(diario.Id, t);
            diario.TapaDiario = t;
            if (!TapasPendientes.Contains(diario)) TapasPendientes.Add(diario);   // se vuelve a imprimir la tapa
            Logger.LogInfo("CUADERNO: tapa del logbook " + diario.Id + ": '" + t.Titulo + "', " + NombresColor[t.Color]);
        }

        private void EmpezarExportar()
        {
            if (exportando != null || abocetando != null || diario == null) return;
            nombreTmp = AutorExport.Value ?? "";
            tituloTmp = TituloExport.Value == "My logbook" ? "" : TituloExport.Value ?? "";
            if (diario.TapaDiario != null && diario.TapaDiario.Titulo.Length > 0) tituloTmp = diario.TapaDiario.Titulo;   // el titulo de su tapa
            pidiendoNombre = true; primeraVez = true;
        }
        private bool primeraVez;
        private void GuiExportar(Event ev, float e)
        {
            Rect r = new Rect(Screen.width / 2f - 280f * e, Screen.height / 2f - 130f * e, 560f * e, 260f * e);
            GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none); GUI.Box(r, GUIContent.none);
            GUIStyle tf = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(17f * e) };
            GUIStyle tit = new GUIStyle(estilo) { fontSize = Mathf.RoundToInt(19f * e), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            GUIStyle peq = new GUIStyle(estilo) { fontSize = Mathf.RoundToInt(13f * e), wordWrap = true };
            float x = r.x + 24f * e, w = r.width - 48f * e, y = r.y + 14f * e;
            GUI.Label(new Rect(r.x, y, r.width, 28f * e), "Export logbook", tit); y += 38f * e;
            GUI.Label(new Rect(x, y, w, 24f * e), "Captain's name", estilo); y += 24f * e;
            GUI.SetNextControlName("bnp_nombre");
            nombreTmp = GUI.TextField(new Rect(x, y, w, 30f * e), nombreTmp, 40, tf); y += 40f * e;
            string auto = nombreTmp.Trim().Length > 0 ? nombreTmp.Trim() + "'s logbook" : "My logbook";
            GUI.Label(new Rect(x, y, w, 24f * e), "Title (leave it empty for \"" + auto + "\")", estilo); y += 24f * e;
            GUI.SetNextControlName("bnp_titulo");
            tituloTmp = GUI.TextField(new Rect(x, y, w, 30f * e), tituloTmp, 60, tf); y += 38f * e;
            GUI.Label(new Rect(x, y, w, 20f * e), "It is saved as an .epub in BepInEx/config/BooksAndPaints/Exported logbooks", peq);
            if (primeraVez && ev.type == EventType.Repaint) { GUI.FocusControl("bnp_nombre"); primeraVez = false; }
            float by = r.yMax - 42f * e;
            bool si = GUI.Button(new Rect(r.center.x - 130f * e, by, 120f * e, 30f * e), "Export");
            bool no = GUI.Button(new Rect(r.center.x + 10f * e, by, 120f * e, 30f * e), "Cancel");
            if (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter)) { si = true; ev.Use(); }
            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape) { no = true; ev.Use(); }
            if (ev.type == EventType.MouseDown && !r.Contains(ev.mousePosition)) ev.Use();
            if (no) { pidiendoNombre = false; GUI.FocusControl(null); return; }
            if (!si) return;
            pidiendoNombre = false; GUI.FocusControl(null);
            AutorExport.Value = nombreTmp.Trim();
            TituloExport.Value = tituloTmp.Trim();
            ExportarYa();
        }

        private void ExportarYa()
        {
            if (exportando != null || abocetando != null || diario == null) return;
            Cuaderno c = diario.Hojas;
            c.Guardar();
            int ultima = -1;
            for (int p = 0; p < Cuaderno.Paginas; p++) if (c.TieneAlgo(p)) ultima = p;
            if (ultima < 0) { Aviso("The logbook is empty: there is nothing to export"); return; }
            exportando = new Exportacion { C = c, L = diario, Hasta = ultima };
            SalirDiario();
            Logger.LogInfo("CUADERNO: exportando " + (ultima + 1) + " hojas");
        }

        // Desde OnGUI, en el repintado
        private void PasoExportar()
        {
            Exportacion x = exportando;
            if (x.L == null) { Aviso("The logbook could not be exported"); Acabar(x); return; }
            if (x.Rt == null) { x.Rt = new RenderTexture(PagAncho, PagAlto, 0, RenderTextureFormat.ARGB32); x.Lee = new Texture2D(PagAncho, PagAlto, TextureFormat.RGB24, false); }
            RenderTexture antes = RenderTexture.active;
            Matrix4x4 mAntes = GUI.matrix;
            Color cAntes = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / (float)PagAncho, Screen.height / (float)PagAlto, 1f));
            RenderTexture.active = x.Rt;
            try
            {
                if (x.Volteo < 0)
                {
                    // Prueba: un cuadrado blanco arriba a la izquierda. Segun la tarjeta grafica, la hoja se lee al derecho o al reves
                    GL.Clear(true, true, Color.black);
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(0, 0, 60, 60), Texture2D.whiteTexture);
                    x.Lee.ReadPixels(new Rect(0, 0, PagAncho, PagAlto), 0, 0, false);
                    x.Volteo = x.Lee.GetPixel(20, PagAlto - 21).r > 0.5f ? 0 : 1;
                }
                else
                {
                    int p = x.Sig;
                    x.C.SoltarMenos(p / 2);
                    PintarHoja(x.L, x.C, p, false);
                    x.Lee.ReadPixels(new Rect(0, 0, PagAncho, PagAlto), 0, 0, false);
                    if (x.Volteo == 1) Voltear(x.Lee);
                    x.Hojas.Add(x.Lee.EncodeToJPG(88));
                    x.Sig++;
                    aviso = "Exporting the logbook: page " + x.Sig + " of " + (x.Hasta + 1); avisoHasta = Time.time + 3f;
                }
            }
            catch (System.Exception e) { Logger.LogError("CUADERNO: exportar: " + e); x.Hasta = -1; }
            finally { RenderTexture.active = antes; GUI.matrix = mAntes; GUI.color = cAntes; }
            if (x.Hasta < 0) { Aviso("The logbook could not be exported"); Acabar(x); return; }
            if (x.Sig > x.Hasta) { Acabar(x); StartCoroutine(GuardarExportado(x)); }
        }

        private void Acabar(Exportacion x)
        {
            if (x.Rt != null) { x.Rt.Release(); Destroy(x.Rt); }
            if (x.Lee != null) Destroy(x.Lee);
            x.C.SoltarMenos(x.L != null ? Mathf.RoundToInt(x.L.amount) : -1);
            exportando = null;
            PaginasSucias = Leyendo != null;
        }

        private static void Voltear(Texture2D t)
        {
            Color32[] a = t.GetPixels32(), b = new Color32[a.Length];
            int w = t.width, h = t.height;
            for (int y = 0; y < h; y++) System.Array.Copy(a, y * w, b, (h - 1 - y) * w, w);
            t.SetPixels32(b);
        }

        // Se junta y se escribe en segundo plano
        private IEnumerator GuardarExportado(Exportacion x)
        {
            string titulo = (TituloExport.Value ?? "").Trim(), autor = (AutorExport.Value ?? "").Trim();
            if (titulo.Length == 0 || titulo == "My logbook") titulo = autor.Length > 0 ? autor + "'s logbook" : "My logbook";   // sin titulo: con tu nombre
            string nombre = Regex.Replace(titulo, "[^\\p{L}\\p{N} _-]", "").Trim();
            if (nombre.Length == 0) nombre = "Logbook";
            if (nombre.Length > 40) nombre = nombre.Substring(0, 40).Trim();
            string ruta = Path.Combine(CarpetaExportados, nombre.Replace(' ', '_') + "_" + System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".epub");
            string id = x.C.Id.ToString(), jugador = EpubSalida.Jugador(), fallo = null; bool listo = false;
            List<byte[]> hojas = x.Hojas;
            System.Threading.ThreadPool.QueueUserWorkItem(o =>
            {
                try
                {
                    byte[] epub = EpubSalida.Hacer(titulo, autor, id, jugador, hojas, PagAncho, PagAlto);
                    Directory.CreateDirectory(CarpetaExportados);
                    File.WriteAllBytes(ruta, epub);
                }
                catch (System.Exception e) { fallo = e.ToString(); }
                System.Threading.Thread.MemoryBarrier();
                listo = true;
            });
            while (!listo) yield return null;
            if (fallo != null) { Logger.LogError("CUADERNO: no he podido guardar " + ruta + ": " + fallo); Aviso("The logbook could not be exported"); yield break; }
            Logger.LogInfo("CUADERNO: exportado a " + ruta + " (" + hojas.Count + " hojas, " + (new FileInfo(ruta).Length / 1024) + " KB)");
            aviso = "Exported (" + hojas.Count + " pages) to the folder Exported logbooks"; avisoHasta = Time.time + 8f;
        }

        // Cercos de taza, gotas, bordes rotos... (Desgaste.cs). Van debajo de la tinta y no mueven el texto
        private static BepInEx.Configuration.ConfigEntry<bool> HojasGastadas;
        private static Texture2D marcas; private static bool marcasMiradas;
        private static void Gastada(int libro, int pagina)
        {
            if (!HojasGastadas.Value) return;
            if (!marcasMiradas)
            {
                marcasMiradas = true;
                try
                {
                    Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (t.LoadImage(Recurso("marcas.png"), true)) { t.wrapMode = TextureWrapMode.Clamp; marcas = t; }
                }
                catch (System.Exception e) { Log.LogWarning("CUADERNO: no puedo cargar las marcas de las hojas: " + e.Message); }
            }
            if (marcas == null) return;
            foreach (Desgaste.Marca m in Desgaste.De(libro, pagina))
            {
                GUI.color = new Color(1f, 1f, 1f, m.Alfa);
                GUI.DrawTextureWithTexCoords(m.R, marcas, m.Uv);
            }
            GUI.color = Color.white;
        }

        // Debajo de las letras: el fondo de lo seleccionado y los subrayados
        private void Rayas(string t, string es, List<Maqueta.Renglon> l, bool conSel)
        {
            foreach (Maqueta.Renglon r in l)
            {
                if (r.Fuera) continue;
                float linea = r.Y + r.Base;
                if (conSel)
                {
                    int a = Mathf.Max(r.Ini, SelIni), b = Mathf.Min(r.Fin, SelFin);
                    bool salto = SelIni <= r.Fin && SelFin > r.Fin && r.Fin < t.Length && t[r.Fin] == '\n';   // el final del parrafo tambien esta cogido
                    if (b > a || salto)
                    {
                        float x0 = r.X + Maqueta.AnchoHasta(t, es, r.Ini, Mathf.Min(a, r.Fin)), x1 = b > a ? r.X + Maqueta.AnchoHasta(t, es, r.Ini, b) : x0;
                        GUI.color = new Color(0.85f, 0.62f, 0.2f, 0.45f);
                        GUI.DrawTexture(new Rect(x0, r.Y + r.Alto * 0.08f, x1 - x0 + (salto ? 10f : 0f), r.Alto * 0.94f), Texture2D.whiteTexture);
                    }
                }
                GUI.color = new Color(0.13f, 0.10f, 0.09f, 0.9f);
                for (int i = r.Ini; i < r.Fin; i++)
                {
                    if (!Maqueta.Sub(es[i])) continue;
                    int b = i, tam = Maqueta.Tam(es[i]);
                    while (b < r.Fin && Maqueta.Sub(es[b]) && Maqueta.Tam(es[b]) == tam) b++;
                    int fin = b;
                    if (b == r.Fin) while (fin > i && t[fin - 1] == ' ') fin--;   // sin raya en los espacios del final
                    float x0 = r.X + Maqueta.AnchoHasta(t, es, r.Ini, i), w = Maqueta.AnchoHasta(t, es, i, fin), g = Maqueta.Alto[tam] * 0.05f;
                    if (w > 0f) GUI.DrawTexture(new Rect(x0, Mathf.Round(linea + g * 2f), w, Mathf.Max(2f, Mathf.Round(g))), Texture2D.whiteTexture);
                    i = b - 1;
                }
            }
            GUI.color = Color.white;
        }

        // Las letras se ponen una a una (como en las tapas): asi el cursor cae exactamente donde toca
        private static void TextoHoja(string t, string es, List<Maqueta.Renglon> l, string numero)
        {
            for (int tam = 0; tam < 4; tam++)
            {
                otras.Length = 0;
                for (int i = 0; i < t.Length; i++) if (Maqueta.Tam(es[i]) == tam && !glifos[tam / 2].ContainsKey(t[i]) && t[i] != '\n') otras.Append(t[i]);
                if (otras.Length > 0) letra.RequestCharactersInTexture(otras.ToString(), Maqueta.Otra[tam], FontStyle.Normal);
            }
            string esNum = new string(Maqueta.Normal, numero.Length);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, PagAncho, PagAlto, 0);
            matOtraD.mainTexture = letra.material.mainTexture;
            for (int vez = 0; vez < 3; vez++)   // las de nuestras dos imagenes, y luego las que no tienen
            {
                Material m = vez < 2 ? matLetraD[vez] : matOtraD;
                if (m == null) continue;
                m.SetPass(0);
                GL.Begin(GL.QUADS);
                GL.Color(new Color(0.13f, 0.10f, 0.09f));
                foreach (Maqueta.Renglon r in l) if (!r.Fuera) LetrasHoja(t, es, r.Ini, r.Fin, r.X, r.Y + r.Base, vez);
                GL.Color(new Color(0.35f, 0.28f, 0.2f));
                LetrasHoja(numero, esNum, 0, numero.Length, (PagAncho - Maqueta.AnchoHasta(numero, esNum, 0, numero.Length)) / 2f, PagAlto - 48f, vez);
                GL.End();
            }
            GL.PopMatrix();
        }
        private static readonly System.Text.StringBuilder otras = new System.Text.StringBuilder();
        private static void LetrasHoja(string s, string es, int ini, int fin, float x, float linea, int vez)
        {
            CharacterInfo ci; Glifo g;
            for (int i = ini; i < fin; x += Avance(s[i], Maqueta.Tam(es[i])), i++)
            {
                int tam = Maqueta.Tam(es[i]), im = tam / 2; float k = escalaLetra[tam];
                if (vez < 2 && vez != im) continue;
                bool tiene = glifos[im].TryGetValue(s[i], out g);
                if (tiene != (vez < 2)) continue;
                if (tiene)
                {
                    if (g.W == 0) continue;
                    float tw = texLetra[im].width, th = texLetra[im].height, gx = k == 1f ? Mathf.Round(x) + g.Ox : x + g.Ox * k, gy = linea + g.Oy * k, gw = g.W * k, gh = g.H * k;
                    float u0 = g.X / tw, u1 = (g.X + g.W) / tw, v0 = 1f - g.Y / th, v1 = 1f - (g.Y + g.H) / th;
                    GL.TexCoord2(u0, v0); GL.Vertex3(gx, gy, 0f);
                    GL.TexCoord2(u1, v0); GL.Vertex3(gx + gw, gy, 0f);
                    GL.TexCoord2(u1, v1); GL.Vertex3(gx + gw, gy + gh, 0f);
                    GL.TexCoord2(u0, v1); GL.Vertex3(gx, gy + gh, 0f);
                    continue;
                }
                if (!letra.GetCharacterInfo(s[i], out ci, Maqueta.Otra[tam], FontStyle.Normal)) continue;
                float x0 = x + ci.minX, x1 = x + ci.maxX, y0 = linea - ci.maxY, y1 = linea - ci.minY;
                GL.TexCoord2(ci.uvTopLeft.x, ci.uvTopLeft.y); GL.Vertex3(x0, y0, 0f);
                GL.TexCoord2(ci.uvTopRight.x, ci.uvTopRight.y); GL.Vertex3(x1, y0, 0f);
                GL.TexCoord2(ci.uvBottomRight.x, ci.uvBottomRight.y); GL.Vertex3(x1, y1, 0f);
                GL.TexCoord2(ci.uvBottomLeft.x, ci.uvBottomLeft.y); GL.Vertex3(x0, y1, 0f);
            }
        }
    }
}

// ======================= La "puerta" del logbook para otros mods =======================
// Pedida por Dixie (Living Waters): sus naturalistas pagan por dibujos de criaturas marinas en el logbook.
// Avisa cuando se hace la foto de un Sketch o Trace (con la camara aun en la vista) y cuando se borra un dibujo,
// y deja leer lo que hay en una pagina. Solo lee: nunca cambia nada del logbook. Va en ingles porque la usaran otros modders.
namespace BooksAndPaints
{
    /// <summary>
    /// Lets other mods follow what players draw in their logbooks. Read only: nothing here changes a logbook.
    /// Use it as a soft dependency (see the README): your mod keeps working without Books &amp; Paints.
    /// </summary>
    public static class Logbooks
    {
        /// <summary>Goes up if this API ever changes.</summary>
        public const int ApiVersion = 1;

        /// <summary>Pages in every logbook (numbered 1 to PageCount).</summary>
        public const int PageCount = BibliotecaMod.Cuaderno.Paginas;

        /// <summary>What you get when the player takes the view for a Sketch or a Trace.</summary>
        public class PhotoInfo
        {
            /// <summary>The logbook (see <see cref="GetLogbookId"/>). It stays the same with the save.</summary>
            public int LogbookId;
            /// <summary>The sketch, unique inside its logbook. Taking a new view for the same sketch sends its number again.</summary>
            public int Sketch;
            /// <summary>The page the sketch is on, from 1 to <see cref="PageCount"/>.</summary>
            public int Page;
            /// <summary>The frame of the view, in screen pixels with (0,0) at the bottom left, as Camera.ScreenPointToRay uses them.</summary>
            public UnityEngine.Rect ScreenRect;
            /// <summary>true for a Sketch (drawn by itself), false for a Trace (drawn by the player).</summary>
            public bool AutoSketch;
            /// <summary>The camera that took the view. It is still on the view while your handler runs.</summary>
            public UnityEngine.Camera Camera;
        }

        /// <summary>One sketch on a page.</summary>
        public class SketchInfo
        {
            /// <summary>The sketch number (the same as <see cref="PhotoInfo.Sketch"/>).</summary>
            public int Number;
            /// <summary>Where it is on the page, in page points.</summary>
            public UnityEngine.Rect Box;
            /// <summary>true when the player pressed Finished (Trace) or the Sketch finished drawing itself.</summary>
            public bool Finished;
        }

        /// <summary>What is on a page.</summary>
        public class PageInfo
        {
            public int LogbookId;
            /// <summary>From 1 to <see cref="PageCount"/>.</summary>
            public int Page;
            /// <summary>The typed text of the page (plain text, without sizes or underlines).</summary>
            public string Text;
            public System.Collections.Generic.List<SketchInfo> Sketches = new System.Collections.Generic.List<SketchInfo>();
        }

        /// <summary>
        /// Sent right after the player takes the view for a Sketch or a Trace, while the camera is still on that view
        /// (the same frame), so you can check what is inside <see cref="PhotoInfo.ScreenRect"/>.
        /// </summary>
        public static event System.Action<PhotoInfo> PhotoTaken;

        /// <summary>Sent when a sketch is deleted from a logbook: (logbook id, sketch number).</summary>
        public static event System.Action<int, int> SketchRemoved;

        /// <summary>The logbook id of an item, or -1 if it is not a logbook (for example the one the player holds).</summary>
        public static int GetLogbookId(ShipItem item)
        {
            BibliotecaMod.LibroItem li = item as BibliotecaMod.LibroItem;
            return li != null && li.EsDiario && li.Id != 0 ? li.Id : -1;
        }

        /// <summary>
        /// What is on a page of a logbook, or null if the page number is out of range. Works with logbooks that are not
        /// loaded too (it reads them from the save folder). Read only.
        /// </summary>
        public static PageInfo GetPage(int logbookId, int page)
        {
            if (page < 1 || page > PageCount || logbookId <= 0) return null;
            BibliotecaMod.Cuaderno c = Buscar(logbookId);
            PageInfo info = new PageInfo { LogbookId = logbookId, Page = page, Text = c.Texto[page - 1] ?? "" };
            foreach (BibliotecaMod.Cuaderno.Boceto b in c.Bocetos)
                if (b.Pag == page - 1) info.Sketches.Add(new SketchInfo { Number = b.N, Box = b.R, Finished = c.Terminado(b) });
            return info;
        }

        // El cuaderno: el del logbook que hay en el mundo (con lo ultimo que se ha escrito) o, si no esta, lo guardado
        private static BibliotecaMod.Cuaderno Buscar(int id)
        {
            foreach (BibliotecaMod.LibroItem li in UnityEngine.Object.FindObjectsOfType<BibliotecaMod.LibroItem>())
                if (li.EsDiario && li.Id == id) return li.Hojas;
            return new BibliotecaMod.Cuaderno(id);   // solo lee los archivos; no guarda nada
        }

        internal static void AvisarFoto(int logbook, int boceto, int pagina, UnityEngine.Rect r, bool solo)
        {
            if (PhotoTaken == null) return;
            PhotoInfo info = new PhotoInfo { LogbookId = logbook, Sketch = boceto, Page = pagina, ScreenRect = r, AutoSketch = solo, Camera = UnityEngine.Camera.main };
            foreach (System.Delegate d in PhotoTaken.GetInvocationList())
            {
                try { ((System.Action<PhotoInfo>)d)(info); }
                catch (System.Exception e) { UnityEngine.Debug.LogWarning("Books & Paints: a mod failed in Logbooks.PhotoTaken: " + e); }
            }
        }

        internal static void AvisarQuitado(int logbook, int boceto)
        {
            if (SketchRemoved == null) return;
            foreach (System.Delegate d in SketchRemoved.GetInvocationList())
            {
                try { ((System.Action<int, int>)d)(logbook, boceto); }
                catch (System.Exception e) { UnityEngine.Debug.LogWarning("Books & Paints: a mod failed in Logbooks.SketchRemoved: " + e); }
            }
        }
    }
}
