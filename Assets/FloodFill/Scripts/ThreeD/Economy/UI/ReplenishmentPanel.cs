using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Changes only the panel artwork; child controls and authored layout stay intact.</summary>
    [RequireComponent(typeof(Image))]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodReplenishmentPanel3D")]
    public sealed class ReplenishmentPanel:BaseMeshEffect
    {
        public Sprite leftSprite,centerSprite,undoSprite;
        [Min(0)]public float undoPopupGap=12f;
        public bool IsMirrored {get;private set;}
        public void Select(int kind)
        {
            var image=GetComponent<Image>();
            image.sprite=kind==3&&undoSprite!=null?undoSprite:kind==1&&centerSprite!=null?centerSprite:leftSprite;
            IsMirrored=kind==2||(kind==3&&undoSprite==null);image.SetVerticesDirty();
        }
        public void UndoPose(RectTransform origin,Vector3 authoredPosition,Vector3 authoredScale,out Vector3 position,out Vector3 scale)
        {
            position=authoredPosition;scale=authoredScale;if(origin==null)return;
            var card=(RectTransform)transform;var corners=new Vector3[4];origin.GetWorldCorners(corners);
            float right=float.NegativeInfinity,top=float.NegativeInfinity;
            foreach(var corner in corners){var point=card.parent.InverseTransformPoint(corner);right=Mathf.Max(right,point.x);top=Mathf.Max(top,point.y);}
            position=new Vector3(right-card.rect.xMax*scale.x,top+undoPopupGap-card.rect.yMin*scale.y,authoredPosition.z);
        }
        public override void ModifyMesh(VertexHelper vertices)
        {
            if(!IsActive()||!IsMirrored)return;
            var sprite=GetComponent<Image>().sprite;if(sprite==null)return;
            float min=float.PositiveInfinity,max=float.NegativeInfinity;
            foreach(var uv in sprite.uv){min=Mathf.Min(min,uv.x);max=Mathf.Max(max,uv.x);}
            var vertex=new UIVertex();
            for(int i=0;i<vertices.currentVertCount;i++)
            {
                vertices.PopulateUIVertex(ref vertex,i);vertex.uv0.x=min+max-vertex.uv0.x;vertices.SetUIVertex(vertex,i);
            }
        }
    }
}
