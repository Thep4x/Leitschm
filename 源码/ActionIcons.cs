using System.Drawing;
using System.IO;

namespace Leitschm {
static class ActionIcons {
    public static readonly Bitmap Copy,Edit,Save,Clear,Send,New;
    static ActionIcons(){
        using(var data=new BinaryReader(typeof(ActionIcons).Assembly.GetManifestResourceStream("icons"))){
            int paletteCount=data.ReadByte();
            var brushes=new SolidBrush[paletteCount];
            try{
                for(int i=0;i<paletteCount;i++)brushes[i]=new SolidBrush(Color.FromArgb(data.ReadInt32()));
                Copy=Load(data,brushes);Edit=Load(data,brushes);Save=Load(data,brushes);
                Clear=Load(data,brushes);Send=Load(data,brushes);New=Load(data,brushes);
            }finally{
                for(int i=0;i<brushes.Length;i++)if(brushes[i]!=null)brushes[i].Dispose();
            }
        }
    }

    // build.ps1 packs the SVG palette + polygons. Snap vertices to the current DPI.
    static Bitmap Load(BinaryReader data,SolidBrush[] brushes){
        var image=new Bitmap(Classic.U(16),Classic.U(16));
        using(var g=Graphics.FromImage(image)){
            for(int n=data.ReadByte();n>0;n--){
                var brush=brushes[data.ReadByte()];
                var points=new Point[data.ReadByte()];
                for(int i=0;i<points.Length;i++)points[i]=new Point(Classic.U(data.ReadByte()),Classic.U(data.ReadByte()));
                g.FillPolygon(brush,points);
            }
        }
        return image;
    }
}
}
