using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class Logo
{
    static void Main(string[] args)
    {
        int[] sizes = {16, 24, 32, 48, 64, 128, 256};
        using (var output = new BinaryWriter(File.Create(args[0])))
        {
            output.Write((short)0);
            output.Write((short)1);
            output.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            var images = new MemoryStream();
            foreach (int size in sizes)
            {
                using (var bitmap = new Bitmap(size, size))
                using (var g = Graphics.FromImage(bitmap))
                using (var tile = new GraphicsPath())
                using (var fill = new LinearGradientBrush(new Rectangle(0,0,size,size), Color.FromArgb(91,72,224), Color.FromArgb(47,35,154), 65f))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(size/64f,size/64f);
                    foreach (int i in new[] {0,1,2,3})
                        tile.AddArc(i == 1 || i == 2 ? 32 : 0, i >= 2 ? 32 : 0, 32,32,180+i*90,90);
                    tile.CloseFigure();
                    g.FillPath(fill,tile);
                    using (var pen = new Pen(Color.White,7) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLines(pen,new Point[] {new Point(14,45),new Point(14,19),new Point(31,37),new Point(48,19),new Point(48,45)});
                    g.FillEllipse(Brushes.Aquamarine,26,44,10,10);
                    using (var png = new MemoryStream())
                    {
                        bitmap.Save(png,ImageFormat.Png);
                        output.Write((byte)size);
                        output.Write((byte)size);
                        output.Write((short)0);
                        output.Write((short)1);
                        output.Write((short)32);
                        output.Write((int)png.Length);
                        output.Write(offset);
                        offset += (int)png.Length;
                        png.WriteTo(images);
                    }
                }
            }
            images.WriteTo(output.BaseStream);
        }
    }
}
