using UnityEngine;

namespace Tide {
    // Installed on the game camera only. Disabling the component also removes the
    // extra framebuffer cost for classic rendering and the lightweight renderer.
    public sealed class FinishPass : MonoBehaviour {
        Material filter;
        public bool Available { get { return filter!=null; } }
        public void Setup(bool compact) {
            enabled=false;
            if(compact||!SystemInfo.supportsImageEffects) return;
            Shader shader=Resources.Load<Shader>("Finish");
            if(shader!=null&&shader.isSupported) filter=new Material(shader);
        }
        public void Select(Camera cam,bool active,bool wide) {
            enabled=active&&Available;
            if(!enabled) return;
            float h=2*cam.orthographicSize,w=h*cam.aspect;
            float half=wide?260:180;
            float mid=.5f+(180-cam.transform.position.y)/h;
            filter.SetVector("_Bounds",new Vector4(.5f-(60+half)/w,mid-180/h,.5f+(half-60)/w,mid+180/h));
        }
        void OnRenderImage(RenderTexture source,RenderTexture target) {
            if(Available) Graphics.Blit(source,target,filter,0);
            else Graphics.Blit(source,target);
        }
        void OnDestroy() { if(filter!=null) Destroy(filter); }
    }
}
