using UnityEngine;

namespace WireDuel
{
    public sealed partial class DuelTable
    {
        public AudioSource speaker;
        public AudioClip buttonClick, scanner, snip, relay;
        public bool Zoomed { get; private set; }
        public bool Moving => zoom != (Zoomed ? 1f : 0f);
        float zoom;
        bool overDevice;
        float impactEnd;
        Color impactColor;

        // Both framing and hit tests always use the same physical camera.
        public static void Frame(Camera cam, Vector3 center, float blend, float aspect)
        {
            var wide = new Vector3(0,2.29f,-3.85f);
            var aim = new Vector3(0,.59f,-.08f);
            var tilt = Quaternion.Euler(68,0,0);
            var detail = center + tilt*new Vector3(0,-.20f,-.17f);
            var close = detail - tilt*Vector3.forward*2.11f;
            float f = Mathf.SmoothStep(0,1,blend);
            var t = cam.transform;
            t.position = Vector3.Lerp(wide,close,f) + Vector3.up*(.29f*4*f*(1-f));
            t.LookAt(Vector3.Lerp(aim,detail,f));
            float fov=Mathf.Lerp(46,38,f);
            cam.fieldOfView = aspect<1.55f ? 2*Mathf.Atan(Mathf.Tan(fov*.5f*Mathf.Deg2Rad)*1.55f/aspect)*Mathf.Rad2Deg : fov;
        }

        void Sound(AudioClip clip,float gain)
        {
            if(speaker && clip) speaker.PlayOneShot(clip,gain);
        }
        void Inspect(bool close)
        {
            Zoomed=close;
            overDevice=false;
            HoverWire=-1;
        }

        void CameraControls()
        {
            if(Game.State==Phase.Discard) return;
            if(Zoomed)
                Button(781,24,148,42,"전체 보기",()=>Inspect(false),false,!Moving,15);
            else if(!Moving && Game.State!=Phase.Result)
            {
                var p=Project(device.transform.position);
                float x=p.x-99, y=Mathf.Clamp(p.y+124,383,528);
                var r=new Rect(x,y,198,40);
                var hot=overDevice || r.Contains(mouse);
                controls.Add((r,()=>Inspect(true)));
                var fg=hot ? Ink : Amber;
                Box(x,y,198,40,hot ? Amber : Panel);
                Border(x,y,198,40,hot ? Amber : Edge);
                Image(icons[1],x+16,y+9,22,22,fg);
                Text(x+48,y,148,40,"폭탄 클릭 · 확대",16,fg,0,true);
            }
        }

        void Impact()
        {
            if(Game.State!=Phase.Result) return;
            impactColor=Game.PlayerDelta<0 ? Red : Game.EnemyDelta<0 ? Amber : Teal;
            impactEnd=Time.unscaledTime+.32f;
            if(Game.PlayerDelta<0 || Game.EnemyDelta<0) Sound(relay,.45f);
        }

        void DrawImpact()
        {
            float time=impactEnd-Time.unscaledTime;
            if(time<=0) return;
            var c=impactColor;
            c.a=.27f*time/.32f;
            GUI.color=c;
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),edge);
        }
    }
}
