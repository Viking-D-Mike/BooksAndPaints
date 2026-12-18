using System.Collections.Generic;
using UnityEngine;

namespace BibliotecaMod
{
    // El desgaste de las hojas del cuaderno: cercos de taza, gotas, humedad, bordes rotos y esquinas dobladas.
    // Sale al azar, pero siempre igual para la misma hoja del mismo cuaderno (no hay que guardar nada).
    // Una hoja tiene dos caras: lo roto se ve por las dos, y las manchas calan un poco a la otra.
    public static class Desgaste
    {
        public const int AnchoImg = 1024, AltoImg = 704;   // la imagen marcas.png
        public struct Marca { public Rect R, Uv; public float Alfa; }

        private static readonly RectInt[] manchas = { new RectInt(0, 0, 300, 300), new RectInt(304, 0, 300, 300), new RectInt(608, 0, 380, 300), new RectInt(0, 304, 240, 240) };
        private static readonly RectInt tinta = new RectInt(244, 304, 110, 110), mugre = new RectInt(360, 304, 190, 280),
            falta = new RectInt(770, 304, 110, 110), hueco = new RectInt(770, 420, 110, 110), doblada = new RectInt(884, 420, 110, 110);
        private static readonly RectInt[] roturas = { new RectInt(560, 304, 64, 260), new RectInt(630, 304, 64, 150), new RectInt(700, 304, 64, 380) };

        public static List<Marca> De(int libro, int pagina)
        {
            int hoja = (pagina + 1) / 2;
            bool delante = pagina % 2 == 1;   // las hojas de la derecha son la cara de delante: su borde libre es el derecho
            System.Random z = new System.Random(Semilla(libro, hoja));
            List<Marca> l = new List<Marca>();
            // Los bordes gastados, en todas
            Poner(l, mugre, new Rect(0, 0, Maqueta.W, Maqueta.H), 0.3f + 0.6f * N(z), z.Next(2) == 0, z.Next(2) == 0, delante, 1f);
            // Manchas
            double q = z.NextDouble();
            int cuantas = q < 0.05 ? 2 : q < 0.30 ? 1 : 0;
            for (int i = 0; i < cuantas; i++)
            {
                RectInt m = manchas[z.Next(manchas.Length)];
                float e = 0.85f + 0.3f * N(z), w = m.width * e, h = m.height * e;
                Rect r = new Rect(Maqueta.W * N(z) - w / 2f, Maqueta.H * N(z) - h / 2f, w, h);
                bool cara = z.Next(2) == 0;
                Poner(l, m, r, (0.6f + 0.3f * N(z)) * (cara == delante ? 1f : 0.35f), z.Next(2) == 0, z.Next(2) == 0, delante, 1f);
            }
            if (z.NextDouble() < 0.08)
            {
                Rect r = new Rect((Maqueta.W - 110f) * N(z), (Maqueta.H - 110f) * N(z), 110f, 110f);
                bool cara = z.Next(2) == 0;
                if (cara == delante) Poner(l, tinta, r, 0.75f, z.Next(2) == 0, z.Next(2) == 0, delante, 1f);
            }
            // Lo roto: solo en el borde libre y dentro del margen, donde nunca llega el texto
            q = z.NextDouble();
            if (q < 0.15)
            {
                RectInt m = roturas[z.Next(roturas.Length)];
                Poner(l, m, new Rect(Maqueta.W - m.width + 1f, 90f + (Maqueta.H - 180f - m.height) * N(z), m.width, m.height), 1f, false, z.Next(2) == 0, delante, 1f);
            }
            else if (q < 0.32)
            {
                bool arriba = z.Next(2) == 0;
                RectInt m = q < 0.22 ? falta : delante ? doblada : hueco;
                Poner(l, m, new Rect(Maqueta.W - m.width + 1f, arriba ? -1f : Maqueta.H - m.height + 1f, m.width, m.height), 1f, false, arriba, delante, 1f);
            }
            return l;
        }

        private static float N(System.Random z) { return (float)z.NextDouble(); }
        private static int Semilla(int libro, int hoja)
        {
            unchecked
            {
                uint h = (uint)libro * 2654435761u + (uint)hoja * 40503u + 977u;
                h ^= h >> 16; h *= 2246822507u; h ^= h >> 13; h *= 3266489909u; h ^= h >> 16;
                return (int)(h & 0x7fffffff);
            }
        }

        // Todo se piensa para la cara de delante; en la de detras va en espejo
        private static void Poner(List<Marca> l, RectInt t, Rect r, float alfa, bool espejo, bool bocaAbajo, bool delante, float borde)
        {
            if (!delante) { r.x = Maqueta.W - r.x - r.width; espejo = !espejo; }
            float x0 = (t.x + borde) / AnchoImg, x1 = (t.x + t.width - borde) / AnchoImg, y0 = 1f - (t.y + t.height - borde) / AltoImg, y1 = 1f - (t.y + borde) / AltoImg;
            if (espejo) { float a = x0; x0 = x1; x1 = a; }
            if (bocaAbajo) { float a = y0; y0 = y1; y1 = a; }
            l.Add(new Marca { R = r, Uv = new Rect(x0, y0, x1 - x0, y1 - y0), Alfa = alfa });
        }
    }
}
