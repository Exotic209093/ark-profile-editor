using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace ArkProfileEditor
{
    // Display face: Barlow Condensed SemiBold (SIL OFL 1.1, assets/fonts), embedded as a resource.
    // Registered with GDI too so TextRenderer and native controls can draw it. Falls back to Segoe UI Semibold.
    static class Fonts
    {
        const string Resource = "ArkProfileEditor.BarlowCondensed-SemiBold.ttf";
        static readonly PrivateFontCollection collection = new PrivateFontCollection();
        static FontFamily display;
        static bool loaded;
        static readonly Dictionary<float, Font> cache = new Dictionary<float, Font>();

        [DllImport("gdi32.dll")]
        static extern IntPtr AddFontMemResourceEx(IntPtr data, uint length, IntPtr reserved, ref uint fonts);

        static FontFamily Family
        {
            get
            {
                if (loaded) return display;
                loaded = true;
                try
                {
                    using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
                    {
                        if (s == null) return null;
                        var bytes = new byte[s.Length];
                        s.Read(bytes, 0, bytes.Length);
                        IntPtr mem = Marshal.AllocCoTaskMem(bytes.Length); // kept for the process lifetime
                        Marshal.Copy(bytes, 0, mem, bytes.Length);
                        uint count = 0;
                        AddFontMemResourceEx(mem, (uint)bytes.Length, IntPtr.Zero, ref count);
                        collection.AddMemoryFont(mem, bytes.Length);
                        display = collection.Families.Length > 0 ? collection.Families[0] : null;
                    }
                }
                catch { display = null; }
                return display;
            }
        }

        public static bool HasDisplay { get { return Family != null; } }

        // Sizes are in points.
        public static Font Display(float size)
        {
            Font f;
            if (cache.TryGetValue(size, out f)) return f;
            FontFamily family = Family;
            f = family != null ? new Font(family, size, FontStyle.Regular) : new Font("Segoe UI Semibold", size * 0.86f);
            cache[size] = f;
            return f;
        }
    }
}
