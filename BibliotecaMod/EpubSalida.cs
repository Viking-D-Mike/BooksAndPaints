using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BibliotecaMod
{
    // ======================= Escribir un .epub (el cuaderno exportado) =======================
    // Un .epub es un .zip: un archivo "mimetype" el primero, una ficha (content.opf) con el titulo y el orden,
    // y una pagina web por hoja con su imagen. Las imagenes ya van comprimidas (jpg): el .zip las guarda tal cual.
    // La ficha lleva la marca de Books & Paints (bnp:logbook): asi se sabe que es un cuaderno y no un libro cualquiera.
    public static class EpubSalida
    {
        public const string Marca = "bnp:logbook";

        public static byte[] Hacer(string titulo, string autor, string idCuaderno, string jugador, List<byte[]> hojas, int ancho, int alto)
        {
            List<KeyValuePair<string, byte[]>> a = new List<KeyValuePair<string, byte[]>>();
            System.Action<string, string> texto = (n, s) => a.Add(new KeyValuePair<string, byte[]>(n, Encoding.UTF8.GetBytes(s)));
            texto("mimetype", "application/epub+zip");
            texto("META-INF/container.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<container version=\"1.0\" xmlns=\"urn:oasis:names:tc:opendocument:xmlns:container\">\n" +
                "  <rootfiles><rootfile full-path=\"OEBPS/content.opf\" media-type=\"application/oebps-package+xml\"/></rootfiles>\n</container>\n");
            string t = X(titulo), au = X(autor ?? "");
            StringBuilder man = new StringBuilder(), spine = new StringBuilder(), nav = new StringBuilder();
            for (int i = 0; i < hojas.Count; i++)
            {
                string n = (i + 1).ToString("000");
                man.Append("    <item id=\"p").Append(n).Append("\" href=\"p").Append(n).Append(".xhtml\" media-type=\"application/xhtml+xml\"").Append(i == 0 ? "" : "").Append("/>\n");
                man.Append("    <item id=\"img").Append(n).Append("\" href=\"images/p").Append(n).Append(".jpg\" media-type=\"image/jpeg\"").Append(i == 0 ? " properties=\"cover-image\"" : "").Append("/>\n");
                spine.Append("    <itemref idref=\"p").Append(n).Append("\"/>\n");
                if (i == 0 || (i + 1) % 10 == 0) nav.Append("      <li><a href=\"p").Append(n).Append(".xhtml\">Page ").Append(i + 1).Append("</a></li>\n");
                texto("OEBPS/p" + n + ".xhtml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE html>\n<html xmlns=\"http://www.w3.org/1999/xhtml\" xmlns:epub=\"http://www.idpf.org/2007/ops\">\n" +
                    "<head><title>" + t + " - " + (i + 1) + "</title><meta name=\"viewport\" content=\"width=" + ancho + ", height=" + alto + "\"/>" +
                    "<link rel=\"stylesheet\" type=\"text/css\" href=\"style.css\"/></head>\n" +
                    "<body><div class=\"hoja\"><img src=\"images/p" + n + ".jpg\" alt=\"Page " + (i + 1) + "\"/></div></body>\n</html>\n");
                a.Add(new KeyValuePair<string, byte[]>("OEBPS/images/p" + n + ".jpg", hojas[i]));
            }
            texto("OEBPS/style.css", "html, body { margin: 0; padding: 0; }\n.hoja { width: 100%; height: 100%; text-align: center; }\nimg { max-width: 100%; max-height: 100%; }\n");
            texto("OEBPS/nav.xhtml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE html>\n<html xmlns=\"http://www.w3.org/1999/xhtml\" xmlns:epub=\"http://www.idpf.org/2007/ops\">\n" +
                "<head><title>" + t + "</title></head>\n<body>\n  <nav epub:type=\"toc\"><h1>" + t + "</h1>\n    <ol>\n" + nav + "    </ol>\n  </nav>\n</body>\n</html>\n");
            string cuando = System.DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
            texto("OEBPS/content.opf",
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                "<package xmlns=\"http://www.idpf.org/2007/opf\" version=\"3.0\" unique-identifier=\"uid\"\n" +
                "  prefix=\"rendition: http://www.idpf.org/vocab/rendition/# bnp: https://github.com/Viking-D-Mike/BooksAndPaints#\">\n" +
                "  <metadata xmlns:dc=\"http://purl.org/dc/elements/1.1/\">\n" +
                "    <dc:identifier id=\"uid\">urn:uuid:" + System.Guid.NewGuid().ToString() + "</dc:identifier>\n" +
                "    <dc:title>" + t + "</dc:title>\n" +
                (au.Length > 0 ? "    <dc:creator>" + au + "</dc:creator>\n" : "") +
                "    <dc:language>en</dc:language>\n" +
                "    <meta property=\"dcterms:modified\">" + cuando + "</meta>\n" +
                "    <meta property=\"rendition:layout\">pre-paginated</meta>\n" +
                "    <meta property=\"rendition:spread\">auto</meta>\n" +
                "    <meta property=\"" + Marca + "\">1</meta>\n" +
                "    <meta property=\"bnp:logbook-id\">" + X(idCuaderno) + "</meta>\n" +
                "    <meta property=\"bnp:player\">" + X(jugador ?? "") + "</meta>\n" +
                "    <meta property=\"bnp:pages\">" + hojas.Count + "</meta>\n" +
                "    <meta name=\"cover\" content=\"img001\"/>\n" +
                "  </metadata>\n  <manifest>\n" +
                "    <item id=\"nav\" href=\"nav.xhtml\" media-type=\"application/xhtml+xml\" properties=\"nav\"/>\n" +
                "    <item id=\"css\" href=\"style.css\" media-type=\"text/css\"/>\n" + man +
                "  </manifest>\n  <spine>\n" + spine + "  </spine>\n</package>\n");
            return Zip(a);
        }

        // El numero de esta instalacion del mod: al azar, no dice nada de quien juega. Va en cada cuaderno exportado,
        // para que los cuadernos que aparezcan en el mar no sean nunca los tuyos
        public static string Jugador()
        {
            string ruta = Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "BooksAndPaints"), "player_id.txt");
            try
            {
                if (File.Exists(ruta)) { string s = File.ReadAllText(ruta).Trim(); if (s.Length >= 16) return s; }
                string n = System.Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(Path.GetDirectoryName(ruta));
                File.WriteAllText(ruta, n);
                return n;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("EXPORTAR: numero de jugador: " + e.Message); return ""; }
        }

        private static string X(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        // ---- un .zip sin comprimir ----
        private static uint[] tabla;
        private static uint Crc(byte[] d)
        {
            if (tabla == null)
            {
                tabla = new uint[256];
                for (uint n = 0; n < 256; n++) { uint c = n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; tabla[n] = c; }
            }
            uint r = 0xFFFFFFFFu;
            foreach (byte b in d) r = tabla[(r ^ b) & 0xFF] ^ (r >> 8);
            return r ^ 0xFFFFFFFFu;
        }

        private static byte[] Zip(List<KeyValuePair<string, byte[]>> archivos)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                System.DateTime f = System.DateTime.Now;
                ushort hora = (ushort)((f.Hour << 11) | (f.Minute << 5) | (f.Second / 2)), dia = (ushort)(((f.Year - 1980) << 9) | (f.Month << 5) | f.Day);
                List<uint> pos = new List<uint>(), crcs = new List<uint>();
                foreach (KeyValuePair<string, byte[]> a in archivos)
                {
                    byte[] n = Encoding.UTF8.GetBytes(a.Key); uint crc = Crc(a.Value);
                    pos.Add((uint)ms.Position); crcs.Add(crc);
                    w.Write(0x04034b50u); w.Write((ushort)20); w.Write((ushort)0x0800); w.Write((ushort)0); w.Write(hora); w.Write(dia);
                    w.Write(crc); w.Write((uint)a.Value.Length); w.Write((uint)a.Value.Length); w.Write((ushort)n.Length); w.Write((ushort)0);
                    w.Write(n); w.Write(a.Value);
                }
                uint inicio = (uint)ms.Position;
                for (int i = 0; i < archivos.Count; i++)
                {
                    byte[] n = Encoding.UTF8.GetBytes(archivos[i].Key); uint largo = (uint)archivos[i].Value.Length;
                    w.Write(0x02014b50u); w.Write((ushort)20); w.Write((ushort)20); w.Write((ushort)0x0800); w.Write((ushort)0); w.Write(hora); w.Write(dia);
                    w.Write(crcs[i]); w.Write(largo); w.Write(largo); w.Write((ushort)n.Length); w.Write((ushort)0); w.Write((ushort)0);
                    w.Write((ushort)0); w.Write((ushort)0); w.Write(0u); w.Write(pos[i]); w.Write(n);
                }
                uint tam = (uint)ms.Position - inicio;
                w.Write(0x06054b50u); w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)archivos.Count); w.Write((ushort)archivos.Count);
                w.Write(tam); w.Write(inicio); w.Write((ushort)0);
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
