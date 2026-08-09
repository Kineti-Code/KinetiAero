using Assets.Scripts.Types;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Assets.Scripts.Editor.AeroCreators
{
    /// <summary>
    /// Base class for creating aerodynamic parts.
    /// </summary>
    /// <typeparam name="T">Type of data used to create this part</typeparam>
    public abstract class AeroObjectCreator<T> : EditorWindow where T : ScriptableObject
    {
        #region Data Management

        protected T activeData;
        /// <summary>
        /// Current part data.
        /// </summary>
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

        public virtual bool ReadyToEdit() => ActiveData != null;

        /// <summary>
        /// Determines whether a part creator is ready to generate the part.
        /// </summary>
        /// <returns>Whether a part can be created</returns>
        public virtual bool ReadyToGenerate() => true;

        /// <summary>
        /// Determines default filename of generated meshes.
        /// </summary>
        /// <returns>Default filename of generated meshes</returns>
        protected abstract string GetDefaultFileName();

        /// <summary>
        /// Returns an empty data object.
        /// </summary>
        /// <returns>Empty part data object</returns>
        protected abstract T CreateInitialData();

        /// <summary>
        /// Runs code when the active data object is changed.
        /// </summary>
        public virtual void OnActiveDataChanged() { }

        /// <summary>
        /// Calculates current volume of the aero part.
        /// </summary>
        /// <returns>Current volume in m³</returns>
        protected abstract float GetCurrentVolume();

        /// <summary>
        /// Creates new data asset and saves it in the project folder.
        /// </summary>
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
            DrawDataAssets();
            EditorGUI.BeginChangeCheck();
            ActiveData = (T)EditorGUILayout.ObjectField("Data Asset", ActiveData, typeof(T), false);
            if (EditorGUI.EndChangeCheck())
                OnActiveDataChanged();

            if (!ReadyToEdit())
            {
                EditorGUILayout.HelpBox($"Select required assets to begin", MessageType.Info);
                if (GUILayout.Button("Create New Asset")) CreateNewAsset();
                return;
            }

            EditorGUILayout.Space(10);

            DrawSettings();

            if (ReadyToGenerate())
            {
                GUI.backgroundColor = Color.green;
                if (GUILayout.Button("Generate and Save Mesh", GUILayout.Height(40)))
                    GenerateAndSave();
                GUI.backgroundColor = Color.white;
            }
        }

        protected virtual void DrawDataAssets()
        {
            GUILayout.Label($"{typeof(T).Name} Source", EditorStyles.boldLabel);
        }

        protected virtual void DrawSettings()
        {
            DrawGeometrySettings();
            EditorGUILayout.Space(20);

            DrawGenerationSettings();
            EditorGUILayout.Space(20);

            DrawMassFuelSection();
            EditorGUILayout.Space(30);
        }

        /// <summary>
        /// Creates geometry generation fields in tool window
        /// </summary>
        protected abstract void DrawGeometrySettings();
        
        /// <summary>
        /// Draws mesh generation settings in tool window
        /// </summary>
        public virtual void DrawGenerationSettings()
        {
            GUILayout.Label("Generation Settings", EditorStyles.boldLabel);
            meshName = EditorGUILayout.TextField("Mesh Name", meshName);
        }

        /// <summary>
        /// Draws mass and fuel information in tool window
        /// </summary>
        protected virtual void DrawMassFuelSection()
        {
            float volume = GetCurrentVolume();

            GUILayout.Label("Mass & Fuel", EditorStyles.boldLabel);
            massFuelData.zeroFuelMass = Mathf.Max(EditorGUILayout.FloatField("Zero Fuel Mass", massFuelData.zeroFuelMass), 0);

            EditorGUILayout.BeginHorizontal();
            massFuelData.fuelTankVolume = Mathf.Clamp(EditorGUILayout.FloatField("Fuel Tank Volume", massFuelData.fuelTankVolume), 0, volume);

            float percentage = (volume > 0) ? (massFuelData.fuelTankVolume / volume * 100) : 0;
            EditorGUILayout.HelpBox($"{percentage:F2}%", MessageType.Info); // Make this formatted better
            EditorGUILayout.EndHorizontal();
        }

        #endregion

        #region Generation

        /// <summary>
        /// Creates fully generated gameobject (mesh and classes)
        /// </summary>
        /// <param name="data">Data being used to generate the object</param>
        /// <returns>Generated part as a gameobject</returns>
        protected abstract GameObject GenerateAeroObject(T data);

        /// <summary>
        /// Generates and saves created gameobject to user selected folder path
        /// </summary>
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

        /// <summary>
        /// Helper for saving meshes.
        /// </summary>
        /// <param name="mesh">Mesh to be saved</param>
        /// <param name="nameSuffix">Thing to be added to end of mesh name</param>
        /// <returns>Filepath for the mesh</returns>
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

        /// <summary>
        /// Forms quads between two parallel pairs of vertices in two adjacent rings. Constructs two triangles from the quad.
        /// </summary>
        /// <param name="triangles">List of triangles to be populated.</param>
        /// <param name="currentRingOffset">Index in triangles list to start current ring at.</param>
        /// <param name="nextRingOffset">Index in triangles list to start next ring at.</param>
        /// <param name="pointsPerRing">How many points each ring has (ensures uniform stitches between rings).</param>
        /// <param name="dir">Direction triangles are generated in around a ring.</param>
        protected void StitchRings(List<int> triangles, int currentRingOffset, int nextRingOffset, int pointsPerRing, StitchDirection dir)
        {
            for (int pCurrent = 0; pCurrent < pointsPerRing; pCurrent++)
            {
                int pNext = (pCurrent + 1) % pointsPerRing; // If pCurrent is last point in ring, connect it to the first point in ring to complete the loop

                int v0 = currentRingOffset + pCurrent; // Bottom-left (BL) point
                int v1 = currentRingOffset + pNext; // Top-left
                int v2 = nextRingOffset + pCurrent; // Bottom-right
                int v3 = nextRingOffset + pNext; // Top-right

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

        /// <summary>
        /// Creates seals on edges of a mesh using a fan shape
        /// </summary>
        /// <param name="vertices">List of all mesh vertices to be updated</param>
        /// <param name="norms">List of all mesh normals to be updated</param>
        /// <param name="triangles">List of all mesh triangles to be updated</param>
        /// <param name="ring">Ring to base cap on</param>
        /// <param name="facingDir">Direction for cap normals to face</param>
        /// <param name="reverse">Add cap triangles in order reverse of the ring order or not</param>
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

        /// <summary>
        /// Calculates center of a ring by averaging vector positions
        /// </summary>
        /// <param name="ring">Array of points making up a single mesh ring</param>
        /// <returns>Vector representing center of the ring</returns>
        protected Vector3 GetCenter(Vector3[] ring)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 point in ring) sum += point;
            return sum / ring.Length;
        }

        /// <summary>
        /// Converts a full filepath to one relative to Assets folder
        /// </summary>
        /// <param name="absPath">Absolute file path.</param>
        /// <returns>Filepath relative to Assets folder</returns>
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