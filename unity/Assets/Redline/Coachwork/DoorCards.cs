using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        static void DoorCards()
        {
            foreach(int side in new[]{-1,1})
            {
                Vector3 V(float x,float y,float z)=>new Vector3(side*x,y,z);
                Vector3 inward=-side*X;

                // Sweep the trim across the quarter, B pillar and door. Turn
                // the lower quarter inboard over the rear wheel housing.
                Vector3 Skin(float x,float y,float z)
                {
                    float tub=SmoothStep(0,1,InverseLerp(-.68f,-.80f,z))*
                              SmoothStep(0,1,InverseLerp(.778f,.658f,y));
                    return V(Lerp(x,.568f,tub),y,z);
                }
                float Belt(float z)=>SideGlass(side,z,.117f).y;
                void Rail(int m,float x0,float y0,float x1,float y1,bool relative=false)
                {
                    Grid(m,48,1,inward*(y1-y0)+Y*(x1-x0),(u,v)=>{
                        float z=Lerp(-1.32f,.815f,u);
                        return Skin(Lerp(x0,x1,v),Lerp(y0,y1,v)+(relative?Belt(z):0),z);
                    });
                }
                Rail(Seal,.622f,.352f,.690f,.388f);
                Rail(Vinyl,.690f,.388f,.705f,.527f);
                Rail(Satin,.705f,.527f,.705f,.776f);
                Rail(Hide,.705f,.776f,.688f,.792f);
                Grid(Vinyl,32,3,inward,(u,v)=>{
                    float z=Lerp(-1.32f,.815f,u);
                    return V(.688f-.009f*Sin(PI*v),Lerp(.792f,Belt(z)-.041f,v),z);
                });
                // Rolled crash pad, contrasting welt and flocked glass channel.
                Rail(Hide,.688f,-.041f,.689f,-.031f,true);
                Rail(Hide,.689f,-.031f,.694f,-.023f,true);
                Rail(Hide,.694f,-.023f,.704f,-.017f,true);
                Rail(Hide,.704f,-.017f,.724f,-.014f,true);
                Rail(Seal,.724f,-.014f,.728f,-.011f,true);
                Rail(Satin,.728f,-.011f,.734f,-.004f,true);
                Rail(Seal,.734f,-.004f,.740f,.004f,true);
                for(int j=0;j<2;j++)
                {
                    float a=j==0?-.326f:-1.208f,b=j==0?.663f:-.379f;
                    Rod(Piping,V(.692f,Belt(a)-.025f,a),V(.692f,Belt(b)-.025f,b),.00125f);
                    Rod(Seal,V(.693f,.785f,a),V(.693f,.785f,b),.0026f);
                }
                // Cabin-side pillar trim and the vertical shut line.
                Grid(Hide,4,12,inward,(u,v)=>SideGlass(side,-.373f-.072f*v+.083f*u,
                    .094f+.82f*v,-.013f-.004f*Sin(PI*u)));
                for(int j=0;j<2;j++)
                {
                    float edge=j==0?-.373f:-.290f;
                    Grid(Seal,1,12,j==0?-Z:Z,(u,v)=>SideGlass(side,edge-.072f*v,
                        .094f+.82f*v,-.013f+.014f*u));
                }
                Box(Seal,V(.688f,.639f,-.337f),new(.029f,.518f,.009f));

                // Rounded rectangular mouldings with a recessed edge. The
                // front fan and rolled lip share the same corner radii.
                void Panel(int mat,float back,float front,float z0,float z1,
                           float y0,float y1,float radius,float bevel)
                {
                    Vector3 mid=V(front,(y0+y1)*.5f,(z0+z1)*.5f);
                    Vector3 Corner(int index,float x,float inset)
                    {
                        int k=index/5%4;
                        float a=(k+index%5*.25f)*PI*.5f;
                        return V(x,(k<2?y1-radius:y0+radius)+(radius-inset)*Sin(a),
                                   (k==0||k==3?z1-radius:z0+radius)+(radius-inset)*Cos(a));
                    }
                    for(int n=0;n<20;n++)
                    {
                        var a=Corner(n,back,0);
                        var b=Corner(n+1,back,0);
                        var c=Corner(n,front+bevel,0);
                        var d=Corner(n+1,front+bevel,0);
                        var e=Corner(n,front,bevel);
                        var f=Corner(n+1,front,bevel);
                        var edge=Vector3.Cross(X,b-a);
                        if(Vector3.Dot(edge,a-mid)<0)edge=-edge;
                        Face(mat,a,b,d,c,edge);
                        Face(mat,c,d,f,e,inward+edge.normalized);
                        Face(mat,mid,e,f,mid,inward);
                    }
                }
                Panel(Seal,.714f,.696f,-.312f,.577f,.548f,.770f,.042f,.003f);
                Panel(Textile,.699f,.691f,-.307f,.572f,.553f,.765f,.039f,.004f);
                Panel(Textile,.708f,.696f,-1.071f,-.370f,.723f,.768f,.017f,.003f);
                foreach(float h in new[]{.569f,.749f})
                    Rod(Piping,V(.6906f,h,-.274f),V(.6906f,h,.535f),.0011f,6);
                for(int rib=0;rib<8;rib++)
                {
                    float z=-.23f+.089f*rib;
                    Rod(Hide,V(.691f,.573f,z),V(.691f,.746f,z),.0016f,6);
                }

                // The horizontal elbow rest projects into the cabin. A hollow
                // space behind the rising grip lets the hand wrap around it.
                Pad(Vinyl,V(.664f,.648f,-.047f),new(.079f,.064f,.414f),.021f);
                Pad(Hide,V(.661f,.671f,-.055f),new(.081f,.035f,.385f),.016f);
                Rod(Piping,V(.621f,.668f,-.225f),V(.621f,.668f,.103f),.0012f);
                Panel(Vinyl,.706f,.638f,.166f,.240f,.740f,.800f,.016f,.006f);
                Vector3 Grip(float u,float angle)
                {
                    float x=.643f-.008f*Sin(PI*u)+.012f*u*u;
                    float r=.018f+.008f*Sq(2*u-1);
                    return V(x+r*Cos(angle),.648f+.122f*u+.014f*Sin(angle),
                        .109f+.091f*u-.019f*Sin(angle));
                }
                Grid(Hide,12,16,Vector3.zero,(u,v)=>Grip(u,-Tau*v*side));
                for(int j=0;j<8;j++)
                    Rod(Piping,Grip(j/8f,PI),Grip((j+1)/8f,PI),.001f,5);

                // Recessed black latch, folded return and pivot cover.
                Panel(Hide,.693f,.668f,.160f,.323f,.800f,.863f,.012f,.005f);
                Panel(Seal,.670f,.665f,.169f,.314f,.808f,.855f,.008f,.002f);
                Block(Vinyl,V(.656f,.833f,.238f),side*X*.006f,Y*.011f,Z*.052f+side*X*.008f);
                Rod(Steel,V(.648f,.844f,.185f),V(.662f,.844f,.284f),.0011f,6);
                Panel(Satin,.673f,.650f,.280f,.305f,.814f,.850f,.006f,.003f);
                // Lock plunger on the top ledge.
                Vector3 lockBase=V(.713f,Belt(-.239f)-.019f,-.239f);
                Rod(Seal,lockBase,lockBase+.007f*Y,.012f,18);
                Rod(Satin,lockBase+.007f*Y,lockBase+.035f*Y,.0054f,14);
                Rod(Vinyl,lockBase+.030f*Y,lockBase+.038f*Y,.0077f,16);

                if(side<0)
                {
                    // Four-way mirror rocker in front of the driver's elbow.
                    var p=V(.656f,.687f,.050f);
                    Box(Seal,p,new(.039f,.006f,.050f));
                    Rod(Satin,p,p+Y*.008f,.016f,18);
                    Rod(Vinyl,p+.008f*Y,p+.014f*Y,.011f,16);
                    for(int k=0;k<4;k++)
                    {
                        float t=k*PI*.5f;
                        Vector3 d=Z*Cos(t)+X*Sin(t),w=Vector3.Cross(Y,d);
                        var q=p+.0144f*Y+.006f*d;
                        Face(Emboss,q-w*.0016f,q+d*.0023f,q+w*.0016f,q,Y);
                    }
                }

                // Open map pocket with raised end walls and a thick rolled lip.
                Panel(Vinyl,.658f,.641f,-.245f,.326f,.396f,.523f,.022f,.005f);
                Box(Seal,V(.680f,.408f,.040f),new(.048f,.010f,.531f));
                Box(Seal,V(.693f,.461f,.040f),new(.006f,.106f,.531f));
                Box(Seal,V(.656f,.461f,.040f),new(.004f,.107f,.531f));
                foreach(float z in new[]{-.225f,.306f})
                    Box(Hide,V(.678f,.459f,z),new(.056f,.112f,.010f));
                Rod(Hide,V(.649f,.522f,-.221f),V(.649f,.522f,.302f),.005f,10);
                // Kick-panel speaker with recessed grille and fixing heads.
                Vector3 center=V(.688f,.486f,.430f);
                Rod(Vinyl,center-inward*.021f,center+inward*.013f,.077f,36);
                Rod(Satin,center+inward*.013f,center+inward*.016f,.071f,36);
                Rod(Seal,center+inward*.016f,center+inward*.018f,.065f,36);
                for(int n=-10;n<=10;n++)
                {
                    float dy=n*.0058f;
                    float half=Sqrt(Sq(.063f)-dy*dy);
                    Box(Satin,center+inward*.019f+dy*Y,new(.0025f,.0022f,2*half));
                }
                for(int k=0;k<4;k++)
                {
                    float t=PI*(.25f+k*.5f);
                    var p=center+.068f*(Cos(t)*Y+Sin(t)*Z);
                    Rod(Steel,p+inward*.016f,p+inward*.017f,.0021f,8);
                }
            }
        }
    }
}
