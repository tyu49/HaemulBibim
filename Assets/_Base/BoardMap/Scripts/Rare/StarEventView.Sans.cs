using UnityEngine;
using V = UnityEngine.Vector3;

namespace HaemulBibim.Board
{
    public sealed partial class StarEventView
    {
        Transform sansStage;
        V sansHome;
        float sansHeight;
        double sansAppeared;

        void SansIntro(float elapsed)
        {
            if (!sansStage)
            {
                sansAppeared = start;
                sansHeight = bearScale * 33;
                sansHome = giantHome + V.left * extent * .54f;
                sansStage = new GameObject("Dance visitor").transform;
                sansStage.SetParent(world.transform, false);
                var actor = Instantiate(assets.sansRig, sansStage);
                var rig = actor.transform;
                rig.localPosition = V.zero;
                rig.localRotation = Quaternion.Euler(0,180,0);
                var animator = actor.GetComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Update(0);
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.updateWhenOffscreen = true;
                rig.localScale *= sansHeight / Mathf.Max(.01f, skin.bounds.size.y);
                var bounds = skin.bounds;
                rig.position += sansStage.position - new V(bounds.center.x, bounds.min.y, bounds.center.z);
            }
            PositionSans(start + elapsed);
            overlay.Bars(Mathf.Min(Mathf.Clamp01(elapsed*3), Mathf.Clamp01((7.5f-elapsed)*3)));
            overlay.Say("당신은 끔찍한 시간을 보내게 될 것 같은 기분이 든다..", elapsed);
            Shot(sansHome + V.up*sansHeight*.49f, sansHeight*1.7f, -7+elapsed*.85f, 4);
        }

        void PositionSans(double now)
        {
            float rise = Mathf.SmoothStep(0,1,((float)(now-sansAppeared)-1.3f)/3.3f);
            sansStage.position = sansHome - V.up * (1-rise) * (sansHeight+4);
        }
    }
}
