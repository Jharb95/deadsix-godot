using UnityEngine;

namespace Redline
{
    public static partial class Coupe
    {
        const int Plate=Piping+1;

        // Period plate in the existing pressed recess. Characters are
        // individual raised strokes so they remain sharp when viewed close up.
        static void Registration()
        {
            Pad(Seal,new(0,.670f,-2.073f),new(.465f,.126f,.016f),.007f);
            Pad(Plate,new(0,.672f,-2.083f),new(.452f,.111f,.006f),.0028f);
            foreach(int side in new[]{-1,1})
            {
                var pin=new Vector3(.211f*side,.671f,-2.0859f);
                Rod(Steel,pin,pin-Z*.0021f,.0037f,12);
                Block(Seal,pin-Z*.0024f,.0026f*X,.0005f*Y,.0003f*Z);
                Pad(Trim,new(.147f*side,.777f,-2.100f),new(.083f,.020f,.023f),.006f);
                Box(Ivory,new(.147f*side,.768f,-2.104f),new(.064f,.005f,.009f));
            }
            // Two round validation decals between district and registration.
            for(int i=0;i<2;i++)
            {
                var c=new Vector3(-.105f,.653f+.039f*i,-2.0863f);
                Rod(Seal,c,c-Z*.0005f,.016f,24);
                Rod(i==0?Satin:Blue,c,c-Z*.0009f,.014f,24);
                Rod(Plate,c,c-Z*.0013f,.010f,24);
                Rod(i==0?Caliper:Steel,c,c-Z*.0018f,.006f,12);
            }
            void Stroke(float x,params int[] path)
            {
                Vector3 P(int i)=>new(x+(path[i]-5)*.004f,.636f+.0072f*path[i+1],-2.087f);
                for(int i=0;i+3<path.Length;i+=2)
                {
                    Vector3 a=P(i),b=P(i+2),line=b-a;
                    Block(Seal,(a+b)*.5f,line*.5f+.0013f*line.normalized,
                        Vector3.Cross(Z,line).normalized*.005f,Z*.0014f);
                }
            }
            Stroke(-.162f,0,0,0,10,5,4,10,10,10,0);
            if(club)
            {
                Stroke(-.049f,10,9,8,10,2,10,0,9,0,6,2,5,8,5,10,4,10,1,8,0,2,0,0,1);
                Stroke(.072f,2,8,7,10,7,0);
                Stroke(.148f,8,0,8,5);
                Stroke(.148f,7,10,0,3,11,3);
            }
            else
            {
                Stroke(-.049f,10,10,0,10,0,0,10,0);
                Stroke(-.049f,0,5,8,5);
                Stroke(.072f,0,9,2,10,8,10,10,9,10,6,8,5,4,5);
                Stroke(.072f,8,5,10,4,10,1,8,0,2,0,0,1);
                Stroke(.148f,0,1,0,9,2,10,8,10,10,9,10,1,8,0,2,0,0,1);
            }
        }
    }
}
