using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Leitschm {
static class T {
    public static bool En;
    static Dictionary<uint,string> map;
    public static bool SystemIsEnglish(){
        return !String.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,"zh",StringComparison.OrdinalIgnoreCase);
    }
    static uint Hash(string s){
        uint h=2166136261;
        for(int i=0;i<s.Length;i++)h=unchecked((h^s[i])*16777619);
        return h;
    }
    static string Raw(string zh){
        if(map==null){
            var m=new Dictionary<uint,string>(144);
            using(var r=new BinaryReader(typeof(T).Assembly.GetManifestResourceStream("en"),Encoding.UTF8)){
                int n=r.ReadUInt16();
                for(int i=0;i<n;i++)m[r.ReadUInt32()]=r.ReadString();
            }
            map=m;
        }
        string en;
        return map.TryGetValue(Hash(zh),out en)?en:zh;
    }
    public static string S(string zh){return En?Raw(zh):zh;}
    public static string F(string zh,object a){return String.Format(CultureInfo.InvariantCulture,S(zh),a);}
    public static string F(string zh,object a,object b){return String.Format(CultureInfo.InvariantCulture,S(zh),a,b);}
    public static string N(int n,string zh,object b=null){
        string fmt=S(zh);
        if(En){
            int cut=fmt.IndexOf("||",StringComparison.Ordinal);
            if(cut>=0)fmt=n==1?fmt.Substring(0,cut):fmt.Substring(cut+2);
        }
        return b==null?String.Format(CultureInfo.InvariantCulture,fmt,n):String.Format(CultureInfo.InvariantCulture,fmt,n,b);
    }
    public static string DisplayTag(string tag){return tag==Library.ComboTag?S(Library.ComboTag):tag;}
}
}
