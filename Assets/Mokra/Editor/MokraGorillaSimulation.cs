using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using GorillaLocomotion;
using Object = UnityEngine.Object;

namespace Mokra {
    // Tests the existing Gorilla solver with synthetic physical controller trajectories.
    // It never activates another locomotion component or changes the real player.
    public static class MokraGorillaSimulation {
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        public static bool LastPassed { get; private set; }

        public static string RunStepChecks() {
            if (!Application.isPlaying || Time.deltaTime <= 0 || Time.deltaTime > .12f)
                throw new InvalidOperationException("Run Gorilla trajectory checks during an unpaused Play Mode frame with a valid deltaTime.");
            var report = new StringBuilder("Mokra synthetic VR hand-push integration checks\n");
            int passed = 0, failed = 0;
            Action<bool,string> check = (valid, label) => {
                if (valid) passed++; else failed++;
                report.AppendLine((valid ? "PASS " : "FAIL ") + label);
            };
            try {
                RunScenario(false, false, report, check);
                RunScenario(false, true, report, check);
                RunScenario(true, false, report, check);
                RunScenario(true, true, report, check);
            } catch (Exception error) {
                failed++;
                report.AppendLine("FAIL integration exception: " + (error is TargetInvocationException && error.InnerException != null ? error.InnerException.ToString() : error.ToString()));
            }
            LastPassed = failed == 0;
            report.AppendLine("Result: " + passed + " passed; " + failed + " failed.");
            report.AppendLine("Scope: synchronous calls to the actual LateUpdate method with synthetic controller transforms and real Unity Physics queries. This isolates hand-to-body correction, contact resolution and launch bounds; gravity/FixedUpdate scheduling and physical XR latency are not simulated.");
            report.AppendLine("NOT TESTED: headset tracking/runtime input, perceived locomotion feel, live climbing/jumping, haptic motors, sound loudness, Photon delivery or Quest device performance.");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/MokraGorillaSimulation.txt", report.ToString());
            Debug.Log("Mokra synthetic hand-push integration: " + passed + " passed, " + failed + " failed. Physical headset testing still required.");
            return report.ToString();
        }

        static void RunScenario(bool wallPush, bool twoHands, StringBuilder report, Action<bool,string> check) {
            var created = new List<GameObject>();
            SphereCollider queryProbe = null;
            string label = (wallPush ? "Wall" : "Floor") + (twoHands ? " two-hand" : " one-hand");
            var origin = new Vector3(15000, 15000, 15000);
            try {
                var root = new GameObject("Mokra synthetic push solver"); created.Add(root);
                root.hideFlags = HideFlags.HideAndDontSave; root.SetActive(false); root.transform.position = origin;
                var rigidbody = root.AddComponent<Rigidbody>(); rigidbody.useGravity = false; rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
                var solver = root.AddComponent<Player>();
                solver.locomotionEnabledLayers = 1 << 31; 
                solver.maxArmLength = 1.5f; solver.minimumRaycastDistance = .05f;
                solver.maxCorrectionSpeed = 8; solver.maxJumpSpeed = 6.5f;
                solver.jumpMultiplier = 1.1f; solver.velocityHistorySize=8;solver.velocityLimit=.4f;
                solver.externallyTracked=true;
                solver.SetControllerTracking(true,true,twoHands);
                var space = Child(root.transform, "Synthetic floor tracking space", Vector3.zero);
                var head = Child(space, "Synthetic head", new Vector3(0,.9f,0));
                solver.headCollider = head.gameObject.AddComponent<SphereCollider>(); solver.headCollider.radius = .15f;
                var body = Child(root.transform, "Synthetic body", new Vector3(0,.45f,0));
                solver.bodyCollider = body.gameObject.AddComponent<CapsuleCollider>(); solver.bodyCollider.radius = .2f; solver.bodyCollider.height = .85f;
                Vector3 leftStart = wallPush ? new Vector3(.65f,.65f,-.25f) : new Vector3(-.25f,.15f,0);
                Vector3 rightStart = twoHands ? (wallPush ? new Vector3(.65f,.65f,.25f) : new Vector3(.25f,.15f,0)) : new Vector3(-.3f,.7f,.2f);
                solver.leftHandTransform = Child(space,"Synthetic left controller",leftStart);
                solver.rightHandTransform = Child(space,"Synthetic right controller",rightStart);
                solver.leftHandFollower = Child(root.transform,"Synthetic left contact",leftStart);
                solver.rightHandFollower = Child(root.transform,"Synthetic right contact",rightStart);
                var obstacle = new GameObject("Mokra synthetic push surface"); created.Add(obstacle);
                obstacle.hideFlags = HideFlags.HideAndDontSave; obstacle.layer = 31;
                obstacle.transform.position = origin + (wallPush ? new Vector3(.85f,.8f,0) : new Vector3(0,-.1f,0));
                var box = obstacle.AddComponent<BoxCollider>(); box.size = wallPush ? new Vector3(.02f,3,3) : new Vector3(6,.2f,6);
                solver.InitializeValues();
                queryProbe = typeof(Player).GetField("overlapProbe",PrivateInstance)?.GetValue(solver) as SphereCollider;
                var step = typeof(Player).GetMethod("LateUpdate",PrivateInstance);
                if (step == null) throw new MissingMethodException("Gorilla LateUpdate not found");
                Physics.SyncTransforms();
                float deltaTime = Mathf.Min(Time.deltaTime,.05f), progress=0, peakVelocity=0, minimumClearance=float.MaxValue;
                int leftContacts=0,rightContacts=0;
                Vector3 push = wallPush ? Vector3.right : Vector3.down;
                for(int frame=0;frame<90;frame++) {
                    // A bounded 25cm stroke; remaining steps test stationary contact stability.
                    progress=Mathf.Min(.25f,progress+deltaTime);
                    solver.leftHandTransform.localPosition=leftStart+push*progress;
                    solver.rightHandTransform.localPosition=rightStart+(twoHands?push*progress:Vector3.zero);
                    Physics.SyncTransforms();
                    step.Invoke(solver,null);
                    if(solver.wasLeftHandTouching)leftContacts++;
                    if(solver.wasRightHandTouching)rightContacts++;
                    peakVelocity=Mathf.Max(peakVelocity,rigidbody.velocity.magnitude);
                    var contact=solver.leftHandFollower.position;
                    minimumClearance=Mathf.Min(minimumClearance,wallPush ? origin.x+.84f-contact.x : contact.y-origin.y);
                }
                Vector3 movement=root.transform.position-origin;
                report.AppendLine(label+": root delta="+movement.ToString("F4")+", left contact steps="+leftContacts+", right contact steps="+rightContacts+", nearest surface clearance="+minimumClearance.ToString("F4")+", peak launch velocity="+peakVelocity.ToString("F4"));
                check(wallPush ? movement.x<-.04f : movement.y>.07f,label+" push moves the player away from the contacted surface");
                check(leftContacts>0 && (!twoHands || rightContacts>0),label+" intended hand contacts reach the solver");
                check(minimumClearance>=.04f,label+" resolved hand stays outside the solid surface");
                check(peakVelocity<=solver.maxJumpSpeed+.01f,label+" launch velocity stays within configured maximum");
                check(movement.magnitude<.6f && Finite(movement),label+" bounded stroke produces finite, bounded root displacement");
            } finally {
                // The solver is never activated, so its OnDestroy may not be called by Unity.
                if(queryProbe)Object.DestroyImmediate(queryProbe.gameObject);
                for(int i=created.Count-1;i>=0;i--)if(created[i])Object.DestroyImmediate(created[i]);
                Physics.SyncTransforms();
            }
        }

        static Transform Child(Transform parent,string name,Vector3 local) {
            var child=new GameObject(name).transform; child.SetParent(parent,false); child.localPosition=local; return child;
        }
        static bool Finite(Vector3 value) => !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z) && !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
    }
}
