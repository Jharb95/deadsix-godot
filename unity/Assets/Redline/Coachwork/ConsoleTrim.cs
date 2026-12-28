using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        // All cabin fittings share the static body mesh. Coordinates are
        // local to the chassis, with the driver on the left.
        static void ConsoleTrim()
        {
            Pad(Vinyl,new(0,.441f,-.018f),new(.221f,.163f,.863f),.021f);
            Box(Seal,new(0,.523f,.018f),new(.203f,.006f,.738f));
            Pad(Vinyl,new(0,.526f,.018f),new(.198f,.012f,.733f),.005f);
            // Sloping lower console, recessed tray and ribbed ashtray shutter.
            Block(Vinyl,new(0,.600f,.385f),X*.113f,Y*.101f+Z*.026f,Z*.059f);
            Box(Seal,new(0,.534f,.291f),new(.180f,.005f,.075f));
            Box(Satin,new(0,.537f,.289f),new(.172f,.004f,.064f));
            for(int i=0;i<9;i++)
                Box(Vinyl,new(0,.540f,.267f+.0055f*i),new(.163f,.0024f,.003f));
            Box(Piping,new(0,.542f,.264f),new(.067f,.0018f,.003f));
            var socket=new Vector3(.076f,.612f,.323f);
            Rod(Steel,socket+Z*.019f,socket,.016f,16);
            Rod(Seal,socket,socket-Z*.009f,.014f,16);
            Rod(Vinyl,socket-Z*.009f,socket-Z*.010f,.011f,16);

            // Rockers flank the lever, each with a lit window outline.
            foreach(int side in new[]{-1,1})
            {
                var o=new Vector3(side*.084f,.535f,.165f);
                Box(Seal,o,new(.026f,.008f,.059f));
                foreach(int end in new[]{-1,1})
                {
                    var p=o+Z*(end*.013f)+Y*.005f;
                    Block(Satin,p,X*.0105f,Y*.003f,Z*.012f+Y*(.0016f*end));
                    Box(Legend,p+Z*(end*.006f)+Y*.0042f,new(.009f,.0006f,.0012f));
                    Block(Legend,p+Y*.0038f,X*.0045f,Y*.0003f,Z*.0005f);
                    for(int j=-1;j<=1;j+=2)
                        Block(Legend,p+X*(j*.004f)+Y*.004f+Z*(end*.003f),
                              X*.00048f,Y*.0003f,Z*.003f+Y*(end*.0002f));
                }
            }
            GearLeverTrim();
            ParkLeverTrim();
            RadioTrim();

            // Split between the fixed knee bolster and the drop-down lid.
            Pad(Vinyl,new(.401f,.721f,.479f),new(.528f,.260f,.132f),.021f);
            Pad(Seal,new(.396f,.738f,.409f),new(.491f,.182f,.022f),.009f);
            Pad(Hide,new(.396f,.738f,.405f),new(.482f,.173f,.025f),.011f);
            Box(Seal,new(.395f,.799f,.391f),new(.104f,.032f,.006f));
            Box(Satin,new(.395f,.805f,.386f),new(.097f,.014f,.011f));
            Box(Piping,new(.395f,.799f,.380f),new(.092f,.0011f,.001f));
            Rod(Steel,new(.395f,.806f,.382f),new(.395f,.806f,.379f),.0057f,16);
            Box(Seal,new(.395f,.806f,.378f),new(.0016f,.006f,.001f));
            Box(Seal,new(.396f,.853f,.409f),new(.517f,.008f,.012f));
            Box(Piping,new(.396f,.855f,.402f),new(.513f,.0016f,.001f));
        }

        static void GearLeverTrim()
        {
            Vector3 basePoint=new(0,.536f,.163f);
            Box(Seal,basePoint,new(.141f,.010f,.163f));
            Box(Satin,basePoint+Y*.004f,new(.135f,.007f,.157f));
            // Soft square at the base, gathered to a round collar. Vary
            // the fold spacing around the perimeter to avoid rigid bellows.
            Vector3 Leather(float u,float v)
            {
                float a=-Tau*u, ca=Cos(a),sa=Sin(a);
                float shape=Lerp(1/Pow(Pow(ca,6)+Pow(sa,6),1f/6f),1,v);
                float ripple=.006f*Sin(PI*v)*Sin(4.5f*PI*v+1.3f*Sin(3*a)+.6f*Cos(5*a+v));
                float taper=Sq(1-v);
                return basePoint+Y*(.011f+.103f*v)-Z*(.012f*v)
                    +X*(ca*shape*(.012f+taper*.052f+ripple))
                    +Z*(sa*shape*(.012f+taper*.062f+ripple));
            }
            Grid(Hide,48,22,Vector3.zero,Leather);
            for(int side=0;side<4;side++)
            {
                float u=(1+2*side)/8f;
                Vector3 lift=.00072f*(Y+X*Cos(Tau*u)-Z*Sin(Tau*u));
                for(int j=0;j<21;j++)
                {
                    Vector3 a=Leather(u,j/21f)+lift,b=Leather(u,(j+.58f)/21f)+lift;
                    Rod(Piping,a,b,.00043f,4);
                }
            }
            Vector3 collar=basePoint+Y*.113f-Z*.012f;
            Vector3 axis=(Y-.20f*Z).normalized,forward=Vector3.Cross(X,axis);
            Rod(Seal,collar-Y*.003f,collar+axis*.011f,.0137f,28);
            Rod(Steel,collar+axis*.010f,collar+axis*.013f,.0138f,28);
            Grid(Hide,36,18,Vector3.zero,(u,v)=>{
                float radius=.0132f+.017f*Sin(PI*v)*v+.0058f*v;
                return collar+axis*(.013f+.059f*v)+radius*(X*Cos(Tau*u)-forward*Sin(Tau*u));
            });
            Vector3 cap=collar+axis*.072f;
            Rod(Steel,cap-axis*.001f,cap+axis*.0006f,.019f,36);
            Rod(Trim,cap+axis*.0006f,cap+axis*.0012f,.0179f,36);
            // European dogleg gate. Draw the engraved shift path and numerals
            // in the plane of the bevelled cap without a separate texture.
            Vector3 Point(float x,float y)=>cap+.00155f*axis+.001f*(x*X+y*forward);
            void Line(float x,float y,float a,float b)
            {
                var p=Point(x,y);var q=Point(a,b);
                var w=.00037f*Vector3.Cross(axis,q-p).normalized;
                Face(Emboss,p-w,p+w,q+w,q-w,axis);
            }
            Line(-9,0,9,0);
            for(int i=-1;i<=1;i++)Line(9*i,-4,9*i,4);
            void Glyph(float x,float y,params int[] coords)
            {
                for(int j=0;j+3<coords.Length;j+=2)
                    Line(x+coords[j],y+coords[j+1],x+coords[j+2],y+coords[j+3]);
            }
            Glyph(-9,9,-2,-3,-2,3,1,3,2,2,2,1,1,0,-2,0);
            Glyph(-9,9,0,0,2,-3);
            Glyph(0,9,-2,2,-1,3,1,3,2,2,2,1,-2,-3,2,-3);
            Glyph(9,9,1,-3,1,3,-2,-1,2,-1);
            Glyph(-9,-9,-1,2,0,3,0,-3);
            Glyph(0,-9,-2,3,2,3,0,0,2,-1,2,-2,1,-3,-2,-3);
            Glyph(9,-9,2,3,-2,3,-2,0,1,0,2,-1,2,-2,1,-3,-2,-3);
        }

        static void ParkLeverTrim()
        {
            Vector3 foot=new(-.027f,.532f,-.269f);
            Box(Seal,foot+Z*.102f,new(.084f,.008f,.246f));
            Grid(Hide,28,22,Vector3.zero,(u,v)=>{
                float radius=.035f-.021f*v+.0029f*Sin(PI*v)*Cos(18*v+Sin(3*Tau*u));
                return foot+.165f*v*Z+Y*(.060f*SmoothStep(0,1,v))
                     +radius*(X*Cos(Tau*u)+Y*Sin(Tau*u));
            });
            var grip=foot+Y*.060f+Z*.162f;
            var end=grip+Z*.129f+Y*.015f;
            Rod(Seal,grip-Z*.003f,grip+Z*.012f,.017f,20);
            Rod(Hide,grip+Z*.008f,end,.0165f,24);
            Rod(Satin,end,end+Z*.004f,.015f,20);
            Rod(Steel,end+Z*.004f,end+Z*.015f,.0072f,16);
            for(int i=0;i<20;i++)
                Rod(Piping,Vector3.Lerp(grip,end,(i+1)/21f)+Y*.0167f,
                           Vector3.Lerp(grip,end,(i+1.55f)/21f)+Y*.0167f,.00045f,4);
        }

        static void RadioTrim()
        {
            // DIN cassette head unit, analogue scale, six preset keys.
            Vector3 o=new(0,.734f,.338f);
            Pad(Seal,o+Z*.012f,new(.208f,.066f,.029f),.005f);
            Box(Vinyl,o-Z*.003f,new(.195f,.056f,.005f));
            Box(Seal,o+Y*.015f-Z*.006f,new(.115f,.014f,.002f));
            Box(Satin,o+Y*.016f-Z*.007f,new(.106f,.008f,.001f));
            Box(Trim,o-Z*.006f,new(.126f,.012f,.002f));
            for(int i=-14;i<=14;i++)
                Box(Legend,o+X*(i*.004f)-Z*.0072f,new(.0008f,i%5==0?.006f:.0029f,.0003f));
            Box(Fluorescent,o+X*.014f-Z*.0078f,new(.0012f,.009f,.0005f));
            for(int j=0;j<6;j++)
            {
                var p=o+X*((j-2.5f)*.019f)-Y*.016f;
                Box(Seal,p-Z*.008f,new(.018f,.011f,.009f));
                Box(Piping,p-Z*.0129f,new(.014f,.0012f,.001f));
            }
            foreach(int s in new[]{-1,1})
            {
                Vector3 pivot=o+X*(.077f*s)-Y*.003f;
                Rod(Seal,pivot,pivot-Z*.009f,.016f,20);
                Rod(Steel,pivot-Z*.009f,pivot-Z*.010f,.0136f,20);
                Rod(Hide,pivot-Z*.010f,pivot-Z*.022f,.013f,24);
                Box(Legend,pivot+Y*.008f-Z*.0224f,new(.001f,.006f,.0007f));
            }
        }
    }
}
