using System;
using System.Collections.Generic;
using UnityEngine;

namespace WireDuel
{
    public sealed partial class DuelTable
    {
        static Color Hex(int n,float alpha=1) => new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,(byte)(alpha*255));
        static readonly Color Ink=Hex(0x0a1012), Paper=Hex(0xf2efdf), Muted=Hex(0xcdd5d3),
            Amber=Hex(0xffb34a), Teal=Hex(0x75dfcd), Red=Hex(0xff7868),
            Edge=Hex(0xa6b6b6,.35f), Panel=Hex(0x0a1215,.93f), Dim=Hex(0x9caeae),
            ButtonFace=Hex(0x172326,.95f);
        Texture2D soft, edge, heart, noise;
        readonly Texture2D[] icons=new Texture2D[11];
        readonly Dictionary<(int,int,Font),GUIStyle> styles=new();
        readonly List<Texture2D> art = new();

        Texture2D Texture(int w,int h,Func<float,float,float> sample, bool tile=false)
        {
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
            var data=new Color32[w*h];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                data[y*w+x]=new Color(1,1,1,Mathf.Clamp01(sample((x+.5f)/w,1-(y+.5f)/h)));
            t.SetPixels32(data); t.wrapMode=tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.Apply(false,true); art.Add(t);
            return t;
        }
        void OnDestroy() { foreach(var t in art) if(t) Destroy(t); }

        void BuildArt()
        {
            soft=Texture(256,1,(x,y)=>1-Mathf.SmoothStep(0,1,x));
            edge=Texture(192,108,(x,y)=>Mathf.Pow(2.1f*((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f)),1.6f));
            heart=Texture(72,72,(x,y)=>{
                float u=Mathf.Abs((x-.5f)*2.35f),v=(.56f-y)*2.35f;
                float a=u*u+v*v-1;
                return .5f-(a*a*a-u*u*v*v*v)*22;
            });
            var random=new System.Random(141);
            noise=Texture(256,256,(x,y)=>(float)random.NextDouble(),true);
            for(int i=1;i<=10;i++) icons[i]=Glyph(i);
        }

        // Small line illustrations use a common 24-unit grid, independent of any symbol font.
        Texture2D Glyph(int id)
        {
            var lines=new List<(Vector2 a,Vector2 b)>();
            var rings=new List<(Vector2 c,float r)>();
            void Path(params float[] p)
            {
                for(int k=2;k<p.Length;k+=2) lines.Add((new Vector2(p[k-2],p[k-1]),new Vector2(p[k],p[k+1])));
            }
            void Ring(float x,float y,float r)=>rings.Add((new Vector2(x,y),r));
            switch(id)
            {
                case 1: Ring(10,10,6.5f); Path(15,15,21,21); Path(7,10,13,10); Path(10,7,10,13); break;
                case 2: Path(3,19,3,11,8,6,8,3); Path(3,11,8,16,8,21); Path(13,19,13,11,18,6,18,3); Path(13,11,18,16,18,21); break;
                case 3: Path(2,12,6,12,9,4,13,20,16,9,18,12,22,12);break;
                case 4: Path(3,5,12,12,3,19,3,5);Path(12,5,21,12,12,19,12,5); break;
                case 5: Path(9,3,15,3,15,9,21,9,21,15,15,15,15,21,9,21,9,15,3,15,3,9,9,9,9,3);break;
                case 6: Path(12,2,20,5,20,12,18,17,12,22,6,17,4,12,4,5,12,2);Path(8,11,16,11);Path(12,7,12,15);break;
                case 7: Ring(12,12,2);Ring(12,12,10); for(int k=0;k<3;k++){float a=k*Mathf.PI*2/3+.52f;
                    for(int j=-3;j<=3;j++) {float b=a+j*.14f; Path(12+4*Mathf.Cos(b),12+4*Mathf.Sin(b),12+7*Mathf.Cos(b),12+7*Mathf.Sin(b));}}break;
                case 8: Path(4,8,8,4,16,4,20,8,20,11);Path(16,9,20,12,23,8); Path(20,16,16,20,8,20,4,16,4,13);Path(8,15,4,12,1,16);break;
                case 9: Path(3,7,20,7); Path(16,3,20,7,16,11); Path(20,17,4,17);Path(8,13,4,17,8,21);break;
                case 10: Path(4,21,12,15,20,21); Path(4,15,12,9,20,15);Path(4,9,12,3,20,9);break;
            }
            return Texture(80,80,(x,y)=>{
                var p=new Vector2(x*24,y*24);
                float d=100;
                foreach(var l in lines)
                {
                    Vector2 v=l.b-l.a;
                    d=Mathf.Min(d,(p-l.a-v*Mathf.Clamp01(Vector2.Dot(p-l.a,v)/v.sqrMagnitude)).magnitude);
                }
                foreach(var r in rings) d=Mathf.Min(d,Mathf.Abs((p-r.c).magnitude-r.r));
                return (1.14f-d)*3;
            });
        }

        Rect Px(float x,float y,float w,float h)
        {
            int left=Mathf.RoundToInt(origin.x+x*scale),top=Mathf.RoundToInt(origin.y+y*scale);
            return new Rect(left,top,Mathf.Max(1,Mathf.RoundToInt(origin.x+(x+w)*scale)-left),
                Mathf.Max(1,Mathf.RoundToInt(origin.y+(y+h)*scale)-top));
        }

        void Image(Texture2D t,float x,float y,float w,float h,Color c)
        {
            GUI.color=c;
            GUI.DrawTexture(Px(x,y,w,h),t);
        }
        void Box(float x,float y,float w,float h,Color c)=>Image(Texture2D.whiteTexture,x,y,w,h,c);
        void Border(float x,float y,float w,float h,Color c)
        {
            Box(x,y,w,1,c); Box(x,y+h-1,w,1,c); Box(x,y,1,h,c); Box(x+w-1,y,1,h,c);
        }
        void Line(float x,float y,float toX,float toY,float thickness,Color c)
        {
            var v=new Vector2(toX-x,toY-y);
            var m=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg,origin+scale*new Vector2(x,y));
            Box(x,y-thickness/2,v.magnitude,thickness,c);
            GUI.matrix=m;
        }
        void Backdrop(bool menu)
        {
            var all=new Rect(0,0,Screen.width,Screen.height);
            GUI.color=Hex(0x020707,menu ? .94f : .80f);
            GUI.DrawTexture(all,edge);
            GUI.color=Hex(0xffffff,.029f);
            GUI.DrawTextureWithTexCoords(all,noise,new Rect(0,0,Screen.width/256f,Screen.height/256f));
            if(menu)
            {
                float end=origin.x+scale*610;
                GUI.color=Hex(0x030909,.97f);
                GUI.DrawTexture(new Rect(0,0,end,Screen.height),soft);
                GUI.color=Hex(0x030909,.74f);
                GUI.DrawTexture(new Rect(0,0,end*.94f,Screen.height),soft);
            }
        }
        void Cover(float alpha)
        {
            GUI.color=Hex(0x020607,alpha);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        }
        void Text(float x,float y,float w,float h,string text,int size,Color c,int align=0,bool heavy=false,Font font=null)
        {
            if(string.IsNullOrEmpty(text)) return;
            font=font ? font : heavy ? bold : regular;
            int px=Mathf.Max(8,Mathf.RoundToInt(size*scale));
            if(!styles.TryGetValue((px,align,font),out var style))
            {
                style=new GUIStyle
                {
                    font=font,fontSize=px,alignment=(TextAnchor)(3+align),
                    wordWrap=false,clipping=TextClipping.Overflow,richText=false
                };
                style.normal.textColor=Color.white;
                styles[(px,align,font)]=style;
            }
            GUI.color=Color.white;
            style.normal.textColor=c;
            GUI.Label(Px(x,y,w,h),text,style);
        }

        void Block(float x,float y,float w,float h)=>controls.Add((new Rect(x,y,w,h),null));

        void Button(float x,float y,float w,float h,string label,Action action,bool primary=false,bool enabled=true,int size=18)
        {
            var rect=new Rect(x,y,w,h);
            controls.Add((rect,enabled ? action : null));
            bool hot=enabled && rect.Contains(mouse);
            Color bg=primary&&enabled ? hot ? Hex(0xffcf82) : Amber : hot ? Hex(0x314144) : ButtonFace;
            Color fg=!enabled ? Dim : primary ? Ink : hot ? Amber : Paper;
            Box(x,y,w,h,bg);
            if(!primary || !enabled) Border(x,y,w,h,hot ? Amber : Edge);
            if(primary && enabled)
            {
                Text(x+20,y,w-48,h,label,size,fg,0,true);
                float a=x+w-24,b=y+h*.5f;
                Line(a-5,b-6,a+1,b,2.5f,Ink);
                Line(a-5,b+6,a+1,b,2.5f,Ink);
                Box(a-15,b-1,16,2,Ink);
            }
            else Text(x,y,w,h,label,size,fg,1,true);
        }

        void Stripes(float x,float y,int count,Color color)
        {
            for(int i=0;i<count;i++)
                Line(x+8*i,y+10,x+8*i+5,y,4,color);
        }

        void Label(float x,float y,string name,Color color)
        {
            Box(x,y+4,4,13,color);
            Text(x+12,y-2,220,23,name,14,color,0,true);
        }
    }
}
