using System.Collections.Generic;
using UnityEngine;
namespace Mokra {
    // Physical avatar only: this never disables tracking or moves the user's camera.
    [DisallowMultipleComponent]
    public sealed class MokraAvatarRagdoll:MonoBehaviour {
        [Range(.5f,4)]public float recoverySeconds=2;
        [Range(0,4)]public float maximumImpulse=2.5f;
        public bool stylizedHitParticles=true;
        public bool IsDown {get;private set;}
        readonly List<Rigidbody> bodies=new List<Rigidbody>();
        readonly List<Collider> colliders=new List<Collider>();
        readonly List<Transform> bones=new List<Transform>();
        readonly List<Vector3> positions=new List<Vector3>();
        readonly List<Quaternion> rotations=new List<Quaternion>();
        MokraAvatar driver;MokraFacialAnimation face;ParticleSystem particles;
        Animator[] animators;bool[] animatorEnabled;
        float recoverAt;bool built,driverWasEnabled;
        void Start(){Build();}
        void Build(){
            if(built)return;driver=GetComponent<MokraAvatar>();face=GetComponent<MokraFacialAnimation>();
            if(!driver)return;driver.Bind();built=true;animators=GetComponentsInChildren<Animator>(true);animatorEnabled=new bool[animators.Length];
            var torso=Bone(transform,null,null,.19f);
            Bone(driver.headBone,torso,null,.12f);
            Arm(driver.leftArm,torso);Arm(driver.rightArm,torso);
            var owner=GetComponentInParent<MokraPlayer>();var remote=GetComponentInParent<MokraRemoteRig>();
            var root=owner?owner.transform:remote?remote.transform:transform;
            foreach(var own in root.GetComponentsInChildren<Collider>(true))foreach(var rag in colliders)if(own!=rag)Physics.IgnoreCollision(own,rag);
            for(int a=0;a<colliders.Count;a++)for(int b=a+1;b<colliders.Count;b++)Physics.IgnoreCollision(colliders[a],colliders[b]);
        }
        void Arm(MokraAvatar.Chain chain,Rigidbody torso){
            if(!chain.Ready)return;var upper=Bone(chain.upper,torso,chain.lower,.07f);var lower=Bone(chain.lower,upper,chain.tip,.055f);Bone(chain.tip,lower,null,.07f);
        }
        Rigidbody Bone(Transform bone,Rigidbody connected,Transform end,float radius){
            if(!bone)return connected;
            // Authored physical bones take precedence; do not overwrite third party physics.
            if(bone.GetComponent<Rigidbody>())return connected;
            var rb=bone.gameObject.AddComponent<Rigidbody>();rb.mass=connected ? .6f : 3f;rb.isKinematic=true;rb.detectCollisions=false;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.maxAngularVelocity=8;
            float scale=Mathf.Max(.001f,Mathf.Max(Mathf.Abs(bone.lossyScale.x),Mathf.Max(Mathf.Abs(bone.lossyScale.y),Mathf.Abs(bone.lossyScale.z))));
            Collider collider;
            if(end){var c=bone.gameObject.AddComponent<CapsuleCollider>();Vector3 delta=bone.InverseTransformPoint(end.position);c.center=delta*.5f;c.direction=Mathf.Abs(delta.x)>Mathf.Abs(delta.y)?(Mathf.Abs(delta.x)>Mathf.Abs(delta.z)?0:2):(Mathf.Abs(delta.y)>Mathf.Abs(delta.z)?1:2);c.radius=radius/scale;c.height=Mathf.Max(c.radius*2,delta.magnitude);collider=c;}
            else{var c=bone.gameObject.AddComponent<SphereCollider>();c.radius=radius/scale;collider=c;}
            int layer=LayerMask.NameToLayer("Mokra Player");if(layer>=0)bone.gameObject.layer=layer;
            collider.enabled=false;
            if(connected){var joint=bone.gameObject.AddComponent<CharacterJoint>();joint.connectedBody=connected;joint.enableCollision=false;joint.enablePreprocessing=false;joint.lowTwistLimit=new SoftJointLimit{limit=-25};joint.highTwistLimit=new SoftJointLimit{limit=25};joint.swing1Limit=new SoftJointLimit{limit=45};joint.swing2Limit=new SoftJointLimit{limit=35};}
            bodies.Add(rb);colliders.Add(collider);bones.Add(bone);positions.Add(bone.localPosition);rotations.Add(bone.localRotation);return rb;
        }
        public bool KnockDown(Vector3 impulse){
            if(IsDown||!isActiveAndEnabled)return false;Build();if(bodies.Count==0)return false;
            driverWasEnabled=driver.enabled;driver.enabled=false;for(int i=0;i<animators.Length;i++){animatorEnabled[i]=animators[i].enabled;animators[i].enabled=false;}
            for(int i=0;i<bones.Count;i++){positions[i]=bones[i].localPosition;rotations[i]=bones[i].localRotation;}
            IsDown=true;recoverAt=Time.unscaledTime+recoverySeconds;
            impulse=Vector3.ClampMagnitude(impulse,maximumImpulse);
            for(int i=0;i<bodies.Count;i++){colliders[i].enabled=true;bodies[i].detectCollisions=true;bodies[i].isKinematic=false;bodies[i].velocity=impulse;}
            if(face)face.Impact(.8f,0,.25f);
            if(stylizedHitParticles)HitParticles();return true;
        }
        void HitParticles(){
            if(!particles){
                var go=new GameObject("Brief stylized hit effect");go.transform.SetParent(transform,false);particles=go.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=particles.main;main.playOnAwake=false;main.loop=false;main.duration=.3f;main.startLifetime=.22f;main.startSpeed=.7f;main.startSize=.025f;main.maxParticles=12;main.startColor=new Color(.7f,.08f,.12f,1);main.gravityModifier=.8f;main.simulationSpace=ParticleSystemSimulationSpace.World;
                var emission=particles.emission;emission.enabled=false;
            }
            particles.transform.position=driver.headBone?driver.headBone.position:transform.position;particles.Emit(8);
        }
        void Update(){if(IsDown&&Time.unscaledTime>=recoverAt)Recover();}
        public void Recover(){
            if(!IsDown)return;
            for(int i=0;i<bodies.Count;i++){bodies[i].velocity=Vector3.zero;bodies[i].angularVelocity=Vector3.zero;bodies[i].isKinematic=true;bodies[i].detectCollisions=false;colliders[i].enabled=false;}
            for(int i=0;i<bones.Count;i++){bones[i].localPosition=positions[i];bones[i].localRotation=rotations[i];}
            for(int i=0;i<animators.Length;i++)if(animators[i])animators[i].enabled=animatorEnabled[i];
            IsDown=false;if(driver)driver.enabled=driverWasEnabled;Physics.SyncTransforms();
        }
        void OnDisable(){Recover();if(particles)particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);}
    }
}
