using System.Drawing;
using System.IO;

namespace Leitschm {
static class ActionIcons {
    public static readonly Bitmap Copy,Edit,Save,Clear,Send,New;
    static ActionIcons(){
        using(var data=new BinaryReader(typeof(ActionIcons).Assembly.GetManifestResourceStream("icons"))){
            Copy=Load(data);Edit=Load(data);Save=Load(data);Clear=Load(data);Send=Load(data);New=Load(data);
        }
    }

    // build.ps1 packs the SVG polygons. Snap their vertices to the current DPI.
    static Bitmap Load(BinaryReader data){
        var image=new Bitmap(Classic.U(16),Classic.U(16));
        using(var g=Graphics.FromImage(image)){
            for(int n=data.ReadByte();n>0;n--){
                var color=Color.FromArgb(data.ReadInt32());
                var points=new Point[data.ReadByte()];
                for(int i=0;i<points.Length;i++)points[i]=new Point(Classic.U(data.ReadByte()),Classic.U(data.ReadByte()));
                using(var brush=new SolidBrush(color))
                    g.FillPolygon(brush,points);
            }
        }
        return image;
    }
}
}
