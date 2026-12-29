using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;

namespace Redline
{
    [InitializeOnLoad]
    public static class Workshop
    {
        const string Pending="DeadSixStudio.FocusE30";
        public const string PathName="Assets/Redline/Drive/Resources/E30Setup.asset";

        static Workshop()
        {
            if(SessionState.GetBool(Pending,false))EditorApplication.update+=FindCar;
        }

        [MenuItem("Redline/Inspect E30 in Play mode")]
        public static void Inspect()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if(EditorSceneManager.GetActiveScene().path!="Assets/Scenes/Menu.unity")
                {
                    if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                    EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity");
                }
            }
            SessionState.SetBool(Pending,true);
            EditorApplication.update-=FindCar;
            EditorApplication.update+=FindCar;
            Debug.Log("Enter Free Roam and select the E30 to inspect its live setup.");
            if(!EditorApplication.isPlayingOrWillChangePlaymode)EditorApplication.EnterPlaymode();
        }

        static void FindCar()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.update-=FindCar;
                SessionState.SetBool(Pending,false);
                return;
            }
            if(!EditorApplication.isPlaying)return;
            var car=Object.FindAnyObjectByType<E30>();
            if(!car || !car.Body || !Camera.main)return;
            SessionState.SetBool(Pending,false);
            EditorApplication.update-=FindCar;
            Selection.activeGameObject=car.gameObject;
            var scene=SceneView.lastActiveSceneView;
            if(scene)
            {
                scene.Focus();
                scene.LookAt(car.transform.position+Vector3.up*.69f,Quaternion.Euler(14,-139,0),3.6f,false,true);
                scene.Repaint();
            }
            EditorGUIUtility.PingObject(car.gameObject);
            Debug.Log("REDLINE_INSPECTOR selected "+Selection.activeGameObject.name+"   wheels "+car.Tires.Length);
        }

        public static void Save(E30Tune current,string path=PathName)
        {
            if(!AssetDatabase.IsValidFolder("Assets/Redline/Drive/Resources"))
                AssetDatabase.CreateFolder("Assets/Redline/Drive","Resources");
            var profile=AssetDatabase.LoadAssetAtPath<E30Profile>(path);
            bool create=!profile;
            if(create && File.Exists(path))throw new IOException("An unrelated asset already exists at "+path);
            if(create)profile=ScriptableObject.CreateInstance<E30Profile>();
            else Undo.RecordObject(profile,"Save E30 setup");
            profile.setup=E30Profile.Copy(current);
            profile.setup.Sanitize();
            if(create)AssetDatabase.CreateAsset(profile,path);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }
    }

    [CustomEditor(typeof(E30))]
    public sealed class E30Inspector : Editor
    {
        E30 car;
        SerializedProperty tune;
        string status;
        bool engineOpen=true, tiresOpen=true, suspensionOpen=true, geometryOpen, driveOpen;
        readonly string[] labels={"Front left","Front right","Rear left","Rear right"};
        readonly string[] hubs={"frontLeft","frontRight","rearLeft","rearRight"};
        readonly string[] turns={"steerFL","steerFR","steerRL","steerRR"};
        double next;

        void OnEnable()
        {
            car=(E30)target;
            tune=serializedObject.FindProperty("Tuning");
            Undo.undoRedoPerformed+=Refresh;
            EditorApplication.update+=Live;
        }
        void OnDisable()
        {
            Undo.undoRedoPerformed-=Refresh;
            EditorApplication.update-=Live;
        }
        void Live()
        {
            if(!Application.isPlaying || EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+.085;
            Repaint();
        }
        void Refresh()
        {
            if(!car || !car.Body)return;
            car.ApplyTuning(car.Tuning);
            serializedObject.Update();
            Repaint();
        }
        void Replace(E30Tune setting,string notice)
        {
            Undo.RecordObject(car,"Change E30 setup");
            car.ApplyTuning(setting);
            serializedObject.Update();
            status=notice;
        }
        void Field(string id,string caption)
        {
            var f=tune.FindPropertyRelative(id);
            if(f==null){EditorGUILayout.HelpBox("Unknown setting "+id,MessageType.Warning);return;}
            EditorGUILayout.PropertyField(f,new GUIContent(caption,f.tooltip));
        }
        void Row(string name,string rpm,string steer,string force,string travel,string slip,bool header=false)
        {
            var style=header?EditorStyles.miniBoldLabel:EditorStyles.miniLabel;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(name,style,GUILayout.MinWidth(53));
            foreach(string s in new[]{rpm,steer,force,travel,slip})GUILayout.Label(s,style,GUILayout.MinWidth(32));
            EditorGUILayout.EndHorizontal();
        }
        public override void OnInspectorGUI()
        {
            if(!car || !Application.isPlaying || !car.Body)
            {
                EditorGUILayout.HelpBox("Inspect the running car with Redline > Inspect E30 in Play mode.",MessageType.Info);
                return;
            }
            serializedObject.Update();
            EditorGUILayout.LabelField("E30     /     Live setup",EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button(new GUIContent("Save setup","Save these settings for Play mode and future player builds.")))
            {
                Workshop.Save(car.Tuning);
                status="Saved to Resources/E30Setup.";
            }
            if(GUILayout.Button(new GUIContent("Reload","Revert live changes to the last saved setup.")))
                Replace(E30Profile.ReadSetup(),"Loaded project setup.");
            if(GUILayout.Button(new GUIContent("Reset","Restore factory values for this run. Save setup to keep them.")))
                Replace(new E30Tune(),"Factory values loaded. Save to keep.");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField(status??"Changes last until Stop unless you save.",EditorStyles.miniLabel);
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            string gear=car.Gear==0?"N":car.Gear<0?"R":car.Gear.ToString();
            EditorGUILayout.LabelField($"{car.Speed*3.6f:F0} km/h    {car.Rpm:F0} rpm    Gear {gear}    Slip {car.Slip:F1}°",EditorStyles.boldLabel);
            Row("Wheel","rpm","° steer","N load","mm","Skid",true);
            for(int i=0;i<4;i++)
            {
                var t=car.Tires[i];
                Row(labels[i],(t.omega*60/(2*Mathf.PI)).ToString("F0"),t.toe.ToString("F1"),
                    t.down?t.load.ToString("F0"):"Air",(1000*t.travel).ToString("F0"),t.scrub.ToString("P0"));
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginHorizontal();
            bool manual=GUILayout.Toggle(car.Manual,"Manual");
            if(manual!=car.Manual)car.SelectMode(manual);
            car.Assist=GUILayout.Toggle(car.Assist,"Assists");
            EditorGUILayout.EndHorizontal();
            tiresOpen=EditorGUILayout.Foldout(tiresOpen,"Tires and steering",true,EditorStyles.foldoutHeader);
            if(tiresOpen)
            {
                Field("radius","Wheel radius (m)"); Field("frontFriction","Front grip");Field("rearFriction","Rear grip");
                Field("lateralGrip","Lateral grip");Field("assistStrength","Assist strength");
            }
            geometryOpen=EditorGUILayout.Foldout(geometryOpen,"Wheel setup",true,EditorStyles.foldoutHeader);
            if(geometryOpen)
            {
                for(int i=0;i<4;i++)
                {
                    EditorGUILayout.LabelField(labels[i],EditorStyles.boldLabel);
                    Field(hubs[i],"Hub position (m)");Field(turns[i],"Steering limit (°)");
                }
            }
            engineOpen=EditorGUILayout.Foldout(engineOpen,"Engine and chassis",true,EditorStyles.foldoutHeader);
            if(engineOpen)
            {
                EditorGUILayout.LabelField(car.Club?"Club   /   turbo + nitrous":car.Stage2?"Stage 2   /   Falke 2.5 L":"Classic   /   naturally aspirated",EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"{car.EffectiveMass:F0} kg    Final drive {car.FinalDrive:F2}    Grip x{car.TireScale:F2}");
                if(car.Club)EditorGUILayout.LabelField($"Boost {car.Boost:P0}    Nitrous remaining {car.Bottle:P0}");
                EditorGUILayout.HelpBox("Edit shared base values. Club adds its package after loading the setup.", MessageType.Info);
                if (!car.Stage2) { Field("peakTorque","Base torque (Nm)");Field("boostGain","Club turbo gain"); }
                else EditorGUILayout.LabelField("Falke curve   /   237 Nm at wheels");
                Field("mass","Base mass (kg)");
            }
            suspensionOpen=EditorGUILayout.Foldout(suspensionOpen,"Suspension",true,EditorStyles.foldoutHeader);
            if(suspensionOpen)
            {
                Field("frontSpring","Front spring (N/m)");Field("rearSpring","Rear spring (N/m)");
                Field("frontDamper","Front damper (Ns/m)");Field("rearDamper","Rear damper (Ns/m)");
                Field("frontAntiRoll","Front roll bar (N/m)");Field("rearAntiRoll","Rear roll bar (N/m)");
            }
            driveOpen=EditorGUILayout.Foldout(driveOpen,"Differential and brakes",true,EditorStyles.foldoutHeader);
            if(driveOpen)
            {
                Field("diffPreload","Preload (Nm)");Field("diffPower","Power lock"); Field("diffCoast","Coast lock");
                Field("frontBrake","Front brake (Nm)");Field("rearBrake","Rear brake (Nm)");
            }
            if(serializedObject.ApplyModifiedProperties())
            {
                Refresh();
                status="Live changes. Save setup to keep.";
            }
        }
    }
}
