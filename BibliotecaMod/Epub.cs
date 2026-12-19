using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace BibliotecaMod
{
    // ======================= Leer libros .epub (sin proteccion) =======================
    // Un .epub es un .zip con paginas web (XHTML), una lista de orden (el "spine") y las imagenes.
    // Lo convertimos a nuestro texto: parrafos separados por linea en blanco, "## " para titulos
    // y "[img: ruta]" para cada imagen (la imagen se saca del .zip solo cuando su pagina se ve).
    public static class Epub
    {
        private class Entrada { public int Metodo, Tam, Pos; }

        // El ultimo .epub abierto, en memoria (para sacar sus imagenes sin volver a leer el disco)
        private static string rutaCache;
        private static byte[] datosCache;
        private static Dictionary<string, Entrada> indiceCache;

        private static bool Abrir(string ruta)
        {
            if (ruta == rutaCache && datosCache != null) return true;
            try
            {
                byte[] z = File.ReadAllBytes(ruta);
                Dictionary<string, Entrada> ind = Indice(z);
                if (ind == null) return false;
                rutaCache = ruta; datosCache = z; indiceCache = ind;
                return true;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("EPUB: no puedo abrir " + ruta + ": " + e.Message); return false; }
        }

        private static int U16(byte[] b, int i) { return b[i] | (b[i + 1] << 8); }
        private static int U32(byte[] b, int i) { return b[i] | (b[i + 1] << 8) | (b[i + 2] << 16) | (b[i + 3] << 24); }

        // El indice del .zip (al final del archivo): nombre de cada archivo, como va comprimido y donde esta
        private static Dictionary<string, Entrada> Indice(byte[] z)
        {
            int fin = -1;
            for (int i = z.Length - 22; i >= 0 && i >= z.Length - 70000; i--)
                if (U32(z, i) == 0x06054b50) { fin = i; break; }
            if (fin < 0) return null;
            int n = U16(z, fin + 10), p = U32(z, fin + 16);
            Dictionary<string, Entrada> ind = new Dictionary<string, Entrada>();
            for (int k = 0; k < n && p + 46 <= z.Length; k++)
            {
                if (U32(z, p) != 0x02014b50) break;
                int metodo = U16(z, p + 10), tam = U32(z, p + 20), ln = U16(z, p + 28), lx = U16(z, p + 30), lc = U16(z, p + 32), local = U32(z, p + 42);
                string nombre = Encoding.UTF8.GetString(z, p + 46, ln);
                ind[nombre] = new Entrada { Metodo = metodo, Tam = tam, Pos = local };
                p += 46 + ln + lx + lc;
            }
            return ind;
        }

        public static byte[] Leer(string ruta, string nombre)
        {
            if (!Abrir(ruta)) return null;
            Entrada e;
            if (!indiceCache.TryGetValue(nombre, out e)) return null;
            byte[] z = datosCache;
            int datos = e.Pos + 30 + U16(z, e.Pos + 26) + U16(z, e.Pos + 28);
            if (e.Metodo == 0) { byte[] r = new byte[e.Tam]; System.Array.Copy(z, datos, r, 0, e.Tam); return r; }
            if (e.Metodo != 8) return null;
            using (DeflateStream d = new DeflateStream(new MemoryStream(z, datos, e.Tam), CompressionMode.Decompress))
            using (MemoryStream ms = new MemoryStream()) { d.CopyTo(ms); return ms.ToArray(); }
        }

        private static string Texto(string ruta, string nombre)
        {
            byte[] b = Leer(ruta, nombre);
            return b != null ? Encoding.UTF8.GetString(b) : null;
        }

        private static string Carpeta(string nombre) { int i = nombre.LastIndexOf('/'); return i >= 0 ? nombre.Substring(0, i + 1) : ""; }

        // "OEBPS/text/" + "../images/a.png" -> "OEBPS/images/a.png"
        private static string Juntar(string carpeta, string rel)
        {
            rel = System.Uri.UnescapeDataString(rel.Split('#')[0]);
            List<string> partes = new List<string>((carpeta + rel).Split('/'));
            for (int i = 0; i < partes.Count; i++)
            {
                if (partes[i] == "." || partes[i] == "") { partes.RemoveAt(i); i--; }
                else if (partes[i] == ".." && i > 0) { partes.RemoveRange(i - 1, 2); i -= 2; }
            }
            return string.Join("/", partes.ToArray());
        }

        private static readonly Regex atributo = new Regex("([\\w:-]+)\\s*=\\s*[\"']([^\"']*)[\"']");
        private static Dictionary<string, string> Atributos(string etiqueta)
        {
            Dictionary<string, string> a = new Dictionary<string, string>();
            foreach (Match m in atributo.Matches(etiqueta)) a[m.Groups[1].Value.ToLowerInvariant()] = m.Groups[2].Value;
            return a;
        }

        // La ficha (.opf) del libro, para mirar sus marcas
        public static string Opf(string ruta)
        {
            string contenedor = Texto(ruta, "META-INF/container.xml");
            if (contenedor == null) return null;
            Match mr = Regex.Match(contenedor, "full-path\\s*=\\s*\"([^\"]+)\"");
            return mr.Success ? Texto(ruta, mr.Groups[1].Value) : null;
        }

        // Todo el libro como nuestro texto. Devuelve null si no se puede leer.
        public static string Convertir(string ruta, out string titulo, out string autor)
        {
            titulo = null; autor = null;
            string contenedor = Texto(ruta, "META-INF/container.xml");
            if (contenedor == null) return null;
            Match mr = Regex.Match(contenedor, "full-path\\s*=\\s*\"([^\"]+)\"");
            if (!mr.Success) return null;
            string opfRuta = mr.Groups[1].Value, opf = Texto(ruta, opfRuta);
            if (opf == null) return null;
            string base_ = Carpeta(opfRuta);
            Match mt = Regex.Match(opf, "<dc:title[^>]*>(.*?)</dc:title>", RegexOptions.Singleline);
            if (mt.Success) titulo = Limpio(mt.Groups[1].Value);
            Match ma = Regex.Match(opf, "<dc:creator[^>]*>(.*?)</dc:creator>", RegexOptions.Singleline);
            if (ma.Success) autor = Limpio(ma.Groups[1].Value);

            Dictionary<string, string> hrefs = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(opf, "<item\\b[^>]*>"))
            {
                Dictionary<string, string> a = Atributos(m.Value);
                string id, href;
                if (a.TryGetValue("id", out id) && a.TryGetValue("href", out href)) hrefs[id] = Juntar(base_, href);
            }
            StringBuilder sb = new StringBuilder();
            foreach (Match m in Regex.Matches(opf, "<itemref\\b[^>]*>"))
            {
                string idref, archivo;
                if (!Atributos(m.Value).TryGetValue("idref", out idref) || !hrefs.TryGetValue(idref, out archivo)) continue;
                string html = Texto(ruta, archivo);
                if (html != null) sb.Append(Html(html, Carpeta(archivo))).Append("\n\n");
            }
            string t = sb.ToString();
            if (opf.Contains("\"" + EpubSalida.Marca + "\"")) t = "[logbook]\n\n" + t;   // un cuaderno exportado: sus hojas van enteras
            int fin = t.IndexOf("*** END OF");   // el pie legal de Project Gutenberg
            if (fin >= 0) t = t.Substring(0, fin);
            int ini = t.IndexOf("*** START OF");
            if (ini >= 0) { int l = t.IndexOf('\n', ini); t = l >= 0 ? t.Substring(l + 1) : t; }
            return t;
        }

        private static string Limpio(string x)
        {
            x = Regex.Replace(x, "<[^>]+>", "");
            return Regex.Replace(System.Net.WebUtility.HtmlDecode(x), "\\s+", " ").Trim();
        }

        // Una pagina XHTML del libro -> nuestro texto
        private static string Html(string h, string carpeta)
        {
            h = Regex.Replace(h, "<head\\b.*?</head>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            h = Regex.Replace(h, "<(script|style)\\b.*?</\\1>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            h = Regex.Replace(h, "\\s+", " ");   // los saltos de linea del HTML no cuentan
            // imagenes: <img src=...> y <image xlink:href=...> (dentro de un svg)
            h = Regex.Replace(h, "<(img|image)\\b[^>]*>", m =>
            {
                Dictionary<string, string> a = Atributos(m.Value);
                string src;
                if (!a.TryGetValue("src", out src) && !a.TryGetValue("xlink:href", out src) && !a.TryGetValue("href", out src)) return " ";
                return "\n\n[img: " + Juntar(carpeta, src) + "]\n\n";
            }, RegexOptions.IgnoreCase);
            h = Regex.Replace(h, "<h[1-6]\\b[^>]*>(.*?)</h[1-6]>", m =>
            {
                string dentro = m.Groups[1].Value;
                string imgs = "";
                foreach (Match mi in Regex.Matches(dentro, "\\[img: [^\\]]+\\]")) imgs += "\n\n" + mi.Value + "\n\n";
                string t = Limpio(Regex.Replace(dentro, "\\[img: [^\\]]+\\]", " "));
                return imgs + (t.Length > 0 ? "\n\n## " + t + "\n\n" : "");
            }, RegexOptions.Singleline | RegexOptions.IgnoreCase);
            h = Regex.Replace(h, "<br\\s*/?>", " ", RegexOptions.IgnoreCase);
            h = Regex.Replace(h, "</(p|div|li|blockquote|tr|section|header|footer|figure|figcaption)>|<hr\\b[^>]*>", "\n\n", RegexOptions.IgnoreCase);
            h = Regex.Replace(h, "<[^>]+>", "");
            h = System.Net.WebUtility.HtmlDecode(h);
            StringBuilder sb = new StringBuilder();
            foreach (string bloque in h.Split(new[] { "\n\n" }, System.StringSplitOptions.None))
            {
                string b = bloque.Replace('\u00A0', ' ').Trim();
                if (b.Length > 0) sb.Append(b).Append("\n\n");
            }
            return sb.ToString();
        }
    }
}
