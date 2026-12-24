using UnityEngine;

namespace Tide {
    // Installed on the game camera only. Disabling the component also removes the
    // extra framebuffer cost for classic rendering and the lightweight renderer.
    public sealed class FinishPass : MonoBehaviour {
        Material filter;
        bool bloom;
        public bool Available { get { return filter!=null; } }
        public void Setup(bool compact) {
            enabled=false;
            if(compact||!SystemInfo.supportsImageEffects) return;
            Shader shader=Resources.Load<Shader>("Finish");
            if(shader!=null&&shader.isSupported) filter=new Material(shader);
        }
        public void Select(Camera cam,bool active,bool wide,bool halo,bool grade) {
            enabled=active&&Available&&(halo||grade);
            if(!enabled) return;
            bloom=halo;
            float h=2*cam.orthographicSize,w=h*cam.aspect;
            float half=wide?260:180;
            filter.SetVector("_Bounds",new Vector4(.5f-(60+half)/w,.5f-180/h,.5f+(half-60)/w,.5f+180/h));
            filter.SetVector("_Style",new Vector4(halo?1:0,grade?1:0,5/w,5/h));
        }
        void OnRenderImage(RenderTexture source,RenderTexture target) {
            if(!Available) { Graphics.Blit(source,target); return; }
            RenderTexture lights=null;
            try {
                if(bloom) {
                    lights=RenderTexture.GetTemporary(Mathf.Max(1,source.width/4),Mathf.Max(1,source.height/4),0);
                    lights.filterMode=FilterMode.Bilinear;
                    Graphics.Blit(source,lights,filter,0);
                    filter.SetTexture("_Lights",lights);
                } else filter.SetTexture("_Lights",Texture2D.blackTexture);
                Graphics.Blit(source,target,filter,1);
            } finally {
                if(lights!=null) RenderTexture.ReleaseTemporary(lights);
            }
        }
        void OnDestroy() { if(filter!=null) Destroy(filter); }
    }
}
