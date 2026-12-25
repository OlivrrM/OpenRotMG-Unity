using UnityEngine;
using Tide.Net;

namespace Tide {
    public sealed partial class Painter {
        void TravelGuide(Island coast) {
            c.BoxAt(left+5,5,137,17,0x15161d,215);
            c.Label("HORDE  "+coast.Wave+"     CAMPS  "+coast.Camps+" / 8",(left+11-c.Origin)/.6f,15,14,0xffdb85);
            if(player.Stat[11]!=Island.Compass) {
                if(coast.Camps<3) c.Label("Compass   "+coast.Camps+" / 3 camps",(left+10-c.Origin)/.6f,40,14,0xffdc85);
                return;
            }
            int goal=coast.CompassGoal;
            Vector2 center=new Vector2(FocusX,focusY);
            Vector2 d=Project((goal&65535)+.5f,(goal>>16)+.5f)-center;
            if(d.magnitude<40) return;
            d.Normalize();
            c.Pointer(center+46*d,center+33*d,6,0x2c1506);
            c.Pointer(center+44*d,center+34*d,4,0xff982a);
            c.Pointer(center+43*d,center+37*d,1.6f,0xffef93);
        }
        // The six proximity triggers in tutorial_script.xml are independent. The old
        // equipment rectangle is shifted down to follow the four current gear slots.
        void LessonBox(float x,float y,float w,float h,int color=0x43fc5a) {
            x=right+x*.6f;y*=.6f;w*=.6f;h*=.6f;
            c.BoxAt(x,y,w,1.4f,color); c.BoxAt(x,y+h-1.4f,w,1.4f,color);
            c.BoxAt(x,y,1.4f,h,color); c.BoxAt(x+w-1.4f,y,1.4f,h,color);
            Vector2 tip=new Vector2(x-1,y+h/2);
            Vector2 dir=(tip-new Vector2(FocusX+35,focusY)).normalized;
            c.Pointer(tip,tip-dir*11,5,color);
            for(int n=13;n<64;n+=4) Marker(tip-dir*(n+Time.time*14%4),.8f,color);
        }
        // A Sign in the tutorial is the text itself. Keep its world anchor and
        // authored line breaks and let characters walk over the lettering.
        void FloorNotes(World w,Controls pad) {
            bool vintage=c.Legacy;c.Legacy=false;
            foreach(Actor sign in w.Actors.Values) {
                if(sign.Type!=0x1c9||string.IsNullOrEmpty(sign.Name)) continue;
                Vector2 p=Project(sign.X,sign.Y);
                if(p.x<left-128||p.x>right+128||p.y<0||p.y>452) continue;
                string note=sign.Name;
                if(note.Contains("W-A-S-D")&&(pad.Pad||TouchDeck.Mobile)) note="Use the left stick|to move.";
                string[] lines=note.Split('|');
                float scale=size/30f*Mathf.Clamp(sign.Stat[2]>0?sign.Stat[2]:20,8,32)/20f;
                float y=p.y/.6f-28*scale*lines.Length;
                foreach(string row in lines) {
                    float x=(p.x-c.Origin)/.6f;
                    c.Label(row,x,y+1,24,0,true,true,460,true,scale);
                    c.Label(row,x,y,24,0xffffff,true,true,460,true,scale);
                    y+=28*scale;
                }
            }
            c.Legacy=vintage;
        }
        void Lesson(World w,Controls pad) {
            string tip="";
            Actor near=w.Near(false);
            if(near!=null&&near.Type==0x806) {
                LessonBox(13,507,42,42,0x54beff); LessonBox(145,363,42,42);
                tip=pad.Pad?"Y opens inventory. Use X to take and equip the ring.":"Drag the ring from the bag to the fourth equipment slot.";
            } else if(w.Near(true)!=null) {
                LessonBox(3,501,194,97);
                tip=pad.Pad?"Press A to enter the Kitchen.":"Click Enter to travel to the Kitchen.";
            } else {
                foreach(Actor sign in w.Actors.Values) {
                    if(sign.Type!=0x1c9||sign.Distance2(player.X,player.Y)>9) continue;
                    string note=sign.Name.Replace('|',' ').Trim();
                    string lower=note.ToLowerInvariant();
                    if(lower.Contains("minimap")) LessonBox(2,2,196,196);
                    else if(lower.Contains("red bar")) LessonBox(10,254,180,20);
                    else if(lower.Contains("equipment")) LessonBox(11,361,178,46);
                    else if(lower.Contains("special power")) {
                        LessonBox(57,363,42,42);
                        tip=(pad.Pad?"LT":Harbour.KeyName(pad.Keys[7]))+" activates your special power.";
                    }
                }
            }
            if(tip=="") return;
            float width=Mathf.Min(right-left-10,c.Measure(tip,16)*.6f+18);
            c.BoxAt(FocusX-width/2,7,width,19,0x10151b,219);
            c.Label(tip,(FocusX-c.Origin)/.6f,19,16,0xffffff,true,true,(width-10)/.6f);
        }
    }
}
