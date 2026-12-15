using UBM.Core.Vision;

namespace UBM.Vision;

/// <summary>Image en niveaux de gris, avec masque optionnel (false = pixel transparent, ignoré lors de la comparaison).</summary>
public sealed record Gray(int W, int H, float[] Data, bool[]? Mask = null)
{
    public float this[int x, int y] => Data[y * W + x];

    /// <summary>BGRA -> niveaux de gris, réduit d'un facteur entier par moyenne de blocs (accélère la recherche).</summary>
    public static Gray FromFrame(Frame f, int downscale = 1)
    {
        int w = f.Width / downscale, h = f.Height / downscale; var d = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double acc = 0;
                for (int dy = 0; dy < downscale; dy++)
                    for (int dx = 0; dx < downscale; dx++)
                    {
                        int i = ((y * downscale + dy) * f.Width + (x * downscale + dx)) * 4;
                        acc += 0.114 * f.Bgra[i] + 0.587 * f.Bgra[i + 1] + 0.299 * f.Bgra[i + 2];
                    }
                d[y * w + x] = (float)(acc / (downscale * downscale));
            }
        return new Gray(w, h, d);
    }

    /// <summary>Image avec transparence (ex. icône PNG) : les pixels dont l'alpha est inférieur au seuil sont masqués.</summary>
    public static Gray FromBgraWithAlpha(byte[] bgra, int w, int h, byte alphaThreshold = 128)
    {
        var d = new float[w * h]; var m = new bool[w * h]; bool anyMasked = false;
        for (int i = 0; i < w * h; i++)
        {
            d[i] = (float)(0.114 * bgra[i * 4] + 0.587 * bgra[i * 4 + 1] + 0.299 * bgra[i * 4 + 2]);
            m[i] = bgra[i * 4 + 3] >= alphaThreshold; if (!m[i]) anyMasked = true;
        }
        return new Gray(w, h, d, anyMasked ? m : null);
    }

    public Gray Crop(int x, int y, int w, int h)
    {
        var d = new float[w * h]; bool[]? m = Mask == null ? null : new bool[w * h];
        for (int j = 0; j < h; j++) { Array.Copy(Data, (y + j) * W + x, d, j * w, w); if (m != null) Array.Copy(Mask!, (y + j) * W + x, m, j * w, w); }
        return new Gray(w, h, d, m);
    }

    /// <summary>Redimensionnement bilinéaire (le masque est rééchantillonné au plus proche).</summary>
    public Gray Resize(double scale)
    {
        int nw = Math.Max(3, (int)Math.Round(W * scale)), nh = Math.Max(3, (int)Math.Round(H * scale));
        if (nw == W && nh == H) return this;
        var d = new float[nw * nh]; bool[]? m = Mask == null ? null : new bool[nw * nh];
        for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
            {
                double sx = Math.Clamp((x + 0.5) * W / nw - 0.5, 0, W - 1), sy = Math.Clamp((y + 0.5) * H / nh - 0.5, 0, H - 1);
                int x0 = (int)sx, y0 = (int)sy, x1 = Math.Min(W - 1, x0 + 1), y1 = Math.Min(H - 1, y0 + 1); double fx = sx - x0, fy = sy - y0;
                d[y * nw + x] = (float)((Data[y0 * W + x0] * (1 - fx) + Data[y0 * W + x1] * fx) * (1 - fy) + (Data[y1 * W + x0] * (1 - fx) + Data[y1 * W + x1] * fx) * fy);
                if (m != null) m[y * nw + x] = Mask![(int)Math.Round(sy) * W + (int)Math.Round(sx)];
            }
        return new Gray(nw, nh, d, m);
    }
}
