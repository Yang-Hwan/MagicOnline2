using System;
using System.Collections.Generic;
using UnityEngine;

namespace Assets.Scripts.Often
{
    // Generated cutouts retain their original transparent canvas on disk.
    // Cache a tightly framed display texture, shared by shop, locker and match rendering.
    public static class DailyCueArt
    {
        public const string Prefix="Gameplay/DailyCues20261126/";
        public const string ClassicPrefix="Gameplay/ClassicCues20261206/";
        // All UI previews show the grip on the left and striking tip on the right.
        public static Rect PreviewUV(Texture texture)=>texture && texture.name.StartsWith("Gameplay/ShopCues/",StringComparison.Ordinal)
            ? new Rect(1,0,-1,1) : new Rect(0,0,1,1);
        static readonly Dictionary<string,Texture2D> images=new Dictionary<string,Texture2D>();
        // Wide ornaments must not shorten a cue in a fixed-size catalog slot.
        public static Vector2 DisplaySize(Texture texture,Vector2 box)
        {
            return new Vector2(box.x,Mathf.Min(box.y,box.x*texture.height/texture.width));
        }
        public static bool Contains(string key)=>key!=null&&(key.StartsWith(Prefix,StringComparison.Ordinal)||key.StartsWith(ClassicPrefix,StringComparison.Ordinal));
        public static bool NeedsFraming(string key)=>Contains(key)||(key!=null&&(key.StartsWith("Gameplay/ShopCues/",StringComparison.Ordinal)||key.StartsWith("Gameplay/CueShop/Display/",StringComparison.Ordinal)));
        public static bool TryGetCached(string key,out Texture2D image)
        {
            image=null;
            return key!=null && images.TryGetValue(key,out image) && image;
        }
        public static Texture2D Load(string key)
        {
            if(!NeedsFraming(key))return Resources.Load<Texture2D>(key);
            if(images.TryGetValue(key,out var cached)&&cached)return cached;
            var source=Resources.Load<Texture2D>(key);if(!source)return null;
            var pixels=source.GetPixels32();int left=source.width,bottom=source.height,right=-1,top=-1;
            for(int y=0;y<source.height;y++)for(int x=0;x<source.width;x++)
                if(pixels[y*source.width+x].a>12){left=Math.Min(left,x);right=Math.Max(right,x);bottom=Math.Min(bottom,y);top=Math.Max(top,y);}
            if(right<left)return source;
            // Keep the striking tip on the centerline, including asymmetric ornament silhouettes.
            bool tipOnLeft=key.StartsWith("Gameplay/ShopCues/",StringComparison.Ordinal);
            int tipLeft=tipOnLeft?left:Math.Max(left,right-18),tipRight=tipOnLeft?Math.Min(right,left+18):right;
            int tip=0,count=0;for(int y=bottom;y<=top;y++)for(int x=tipLeft;x<=tipRight;x++)
                if(pixels[y*source.width+x].a>120){tip+=y;count++;}
            int center=key.StartsWith("Gameplay/CueShop/Display/",StringComparison.Ordinal)?(top+bottom)/2:count>0?tip/count:(top+bottom)/2;
            int half=Math.Max(top-center,center-bottom)+5,w=right-left+9,h=half*2+1;
            var output=new Color32[w*h];
            for(int y=0;y<h;y++){int sy=center-half+y;if(sy<0||sy>=source.height)continue;
                for(int x=0;x<w;x++){int sx=left-4+x;if(sx>=0&&sx<source.width)output[y*w+x]=pixels[sy*source.width+sx];}}
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){name=key,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            texture.SetPixels32(output);texture.Apply(false,true);images[key]=texture;Resources.UnloadAsset(source);return texture;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){foreach(var image in images.Values)if(image){if(Application.isPlaying)UnityEngine.Object.Destroy(image);else UnityEngine.Object.DestroyImmediate(image);}images.Clear();}
    }
}
