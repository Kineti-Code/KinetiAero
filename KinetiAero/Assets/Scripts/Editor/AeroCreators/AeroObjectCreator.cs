using Assets.Scripts.Types;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.Editor.AeroCreators
{
    public abstract class AeroObjectCreator<T> : EditorWindow where T : ScriptableObject
    {
        #region Data Management

        protected T activeData;
        protected T ActiveData
        {
            get => activeData;
            set
            {
                if (activeData != value) OnActiveDataChanged();
                activeData = value;
            }
        }
        protected string meshName = "NewAeroMesh";
        protected MassFuelData massFuelData;

        public virtual bool ReadyToGenerate() => true;
        protected abstract string GetDefaultFileName();
        protected abstract T CreateInitialData();
        public virtual void OnActiveDataChanged() { }
        protected abstract float GetCurrentVolume();

        protected void CreateNewAsset()
        {
            ActiveData = CreateInitialData();
            string path = AssetDatabase.GenerateUniqueAssetPath($"Assets/{GetDefaultFileName()}Data.asset");
            AssetDatabase.CreateAsset(ActiveData, path);
            AssetDatabase.SaveAssets();
        }

        #endregion

        #region GUI

        private void OnGUI()
        {
            // 1. Data Source Header
            GUILayout.Label($"{typeof(T).Name} Source", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            ActiveData = (T)EditorGUILayout.ObjectField("Data Asset", ActiveData, typeof(T), false);
            if (EditorGUI.EndChangeCheck())
                OnActiveDataChanged();

            if (ActiveData == null)
            {
                EditorGUILayout.HelpBox($"Select a {typeof(T).Name} asset to begin.", MessageType.Info);
                if (GUILayout.Button("Create New Asset")) CreateNewAsset();
                return;
            }

            EditorGUILayout.Space(10);

            // 2. Geometry & Generation Settings (Abstracted to sub-classes)
            DrawGeometrySettings();
            EditorGUILayout.Space(20);
            DrawGenerationSettings();
            EditorGUILayout.Space(20);

            // 3. Centralized Mass & Fuel
            DrawMassFuelSection();
            EditorGUILayout.Space(30);

            // 4. Execution
            if (ReadyToGenerate())
            {
                GUI.backgroundColor = Color.green;
                if (GUILayout.Button("Generate and Save Mesh", GUILayout.Height(40)))
                    GenerateAndSave();
                GUI.backgroundColor = Color.white;
            }
        }

        protected abstract void DrawGeometrySettings();

        public virtual void DrawGenerationSettings()
        {
            GUILayout.Label("Generation Settings", EditorStyles.boldLabel);
            meshName = EditorGUILayout.TextField("Mesh Name", meshName);
        }

        private void DrawMassFuelSection()
        {
            float volume = GetCurrentVolume();

            GUILayout.Label("Mass & Fuel", EditorStyles.boldLabel);
            massFuelData.zeroFuelMass = Mathf.Max(EditorGUILayout.FloatField("Zero Fuel Mass", massFuelData.zeroFuelMass), 0);

            EditorGUILayout.BeginHorizontal();
            massFuelData.fuelTankVolume = Mathf.Clamp(EditorGUILayout.FloatField("Fuel Tank Volume", massFuelData.fuelTankVolume), 0, volume);

            float percentage = (volume > 0) ? (massFuelData.fuelTankVolume / volume * 100) : 0;
            EditorGUILayout.HelpBox($"{percentage:F2}%", MessageType.Info);
            EditorGUILayout.EndHorizontal();
        }

        #endregion

        #region Generation

        protected abstract GameObject GenerateAeroObject(T data);

        protected void GenerateAndSave()
        {
            if (ActiveData == null) return;

            GameObject go = GenerateAeroObject(ActiveData);

            if (go == null)
            {
                Debug.LogError("Sub-class returned null gameobject");
                return;
            }

            go.name = meshName;
            Selection.activeGameObject = go;
            Undo.RegisterCreatedObjectUndo(go, $"Generate {meshName}");

            Debug.Log($"{meshName} {typeof(T).Name} generated successfully");
        }

        protected string SaveMeshAsset(Mesh mesh, string nameSuffix = "")
        {
            string path = EditorUtility.SaveFilePanel("Save Aero Mesh", "Assets", meshName + nameSuffix, "asset");
            if (string.IsNullOrEmpty(path)) return null;

            string relPath = ConvertToRelativePath(path);
            if (relPath == null) return null;

            AssetDatabase.CreateAsset(mesh, relPath);
            AssetDatabase.SaveAssets();
            return relPath;
        }

        #endregion

        #region Mesh Utilities

        protected void StitchRings(List<int> triangles, int currentRingOffset, int nextRingOffset, int pointsPerRing, StitchDirection dir)
        {
            for (int p = 0; p < pointsPerRing; p++)
            {
                int pNext = (p + 1) % pointsPerRing;

                int v0 = currentRingOffset + p;
                int v1 = currentRingOffset + pNext;
                int v2 = nextRingOffset + p;
                int v3 = nextRingOffset + pNext;

                if (dir == StitchDirection.Clockwise)
                {
                    triangles.Add(v0); triangles.Add(v2); triangles.Add(v1);
                    triangles.Add(v1); triangles.Add(v2); triangles.Add(v3);
                }
                else
                {
                    triangles.Add(v0); triangles.Add(v1); triangles.Add(v2);
                    triangles.Add(v1); triangles.Add(v3); triangles.Add(v2);
                }
            }
        }

        protected void AddCapWithNormals(List<Vector3> vertices, List<Vector3> norms, List<int> triangles, Vector3[] ring, Vector3 facingDir, bool reverse)
        {
            int centerIndex = vertices.Count;
            vertices.Add(GetCenter(ring));
            norms.Add(facingDir);

            int ringStartIndex = vertices.Count;
            foreach (Vector3 p in ring)
            {
                vertices.Add(p);
                norms.Add(facingDir);
            }

            for (int i = 0; i < ring.Length; i++)
            {
                int current = ringStartIndex + i;
                int next = ringStartIndex + (i + 1) % ring.Length;

                if (reverse)
                {
                    triangles.Add(centerIndex);
                    triangles.Add(next);
                    triangles.Add(current);
                }
                else
                {
                    triangles.Add(centerIndex);
                    triangles.Add(current);
                    triangles.Add(next);
                }
            }
        }

        protected Vector3 GetCenter(Vector3[] ring)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 point in ring) sum += point;
            return sum / ring.Length;
        }

        private string ConvertToRelativePath(string absPath)
        {
            if (absPath.StartsWith(Application.dataPath))
                return "Assets" + absPath[Application.dataPath.Length..];

            EditorUtility.DisplayDialog("Invalid Path", "The mesh must be saved inside the Assets folder.", "OK");
            return null;
        }

        #endregion
    }
}