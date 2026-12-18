using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
[DisallowMultipleComponent]
[AddComponentMenu("Sawada/HologramController")]
public sealed class HOLOGRAM_CONTROLLER : MonoBehaviour
{
    [SerializeField] Shader m_shader;
    [SerializeField] Material m_shards;
    [SerializeField] Color m_surface = new Color(0.08f, 0.78f, 1f, 0.4f);
    [SerializeField] Color m_rim = new Color(0.88f, 1f, 1f);
    [SerializeField, Range(0.5f, 8f)] float m_rimPower = 2.6f;
    [Tooltip("0～1 は元テクスチャの混合率、1～2 は元テクスチャの明るさの倍率")]
    [SerializeField, Range(0, 2)] float m_textureMix = 0.23f;
    [SerializeField, Range(0, 1)] float m_scanStrength = 0.25f;
    [SerializeField, Range(0, 200)] int m_particleCount = 48;

    readonly Dictionary<Renderer, Material[]> m_originals = new();
    readonly List<Material> m_materials = new();
    ParticleSystem m_particles;
    Bounds m_bounds;
    bool m_refreshFlag;
    Camera m_slotCamera;
    Camera m_framedCamera;
    float m_span;

    // Frame the rotating mesh only for this render, without moving the prefab or its pivot.
    void BeginSlotRender(ScriptableRenderContext context, Camera camera)
    {
        if (camera != m_slotCamera || m_framedCamera || m_span <= 0) return;
        var center = camera.transform.InverseTransformPoint(transform.TransformPoint(m_bounds.center));
        if (center.z <= camera.nearClipPlane) return;
        float halfHeight = m_span / (2f * 0.82f * Mathf.Min(1f, camera.aspect));
        float halfWidth = halfHeight * camera.aspect;
        float scale = camera.orthographic ? 1f : camera.nearClipPlane / center.z;
        var rect = new Rect((center.x - halfWidth) * scale, (center.y - halfHeight) * scale,
            2 * halfWidth * scale, 2 * halfHeight * scale);
        m_framedCamera = camera;
        camera.projectionMatrix = camera.orthographic
            ? Matrix4x4.Ortho(rect.xMin, rect.xMax, rect.yMin, rect.yMax, camera.nearClipPlane, camera.farClipPlane)
            : Matrix4x4.Frustum(rect.xMin, rect.xMax, rect.yMin, rect.yMax, camera.nearClipPlane, camera.farClipPlane);
    }

    void EndSlotRender(ScriptableRenderContext context, Camera camera)
    {
        if (!m_framedCamera || camera != m_framedCamera) return;
        camera.ResetProjectionMatrix();
        m_framedCamera = null;
    }

    void SetSlotCamera(Camera camera)
    {
        if (ReferenceEquals(camera, m_slotCamera)) return;
        RenderPipelineManager.beginCameraRendering -= BeginSlotRender;
        RenderPipelineManager.endCameraRendering -= EndSlotRender;
        EndSlotRender(default, m_framedCamera);
        m_slotCamera = camera;
        if (camera)
        {
            RenderPipelineManager.beginCameraRendering += BeginSlotRender;
            RenderPipelineManager.endCameraRendering += EndSlotRender;
        }
        m_refreshFlag = true;
    }

#if UNITY_EDITOR
    readonly Dictionary<Renderer, Material[]> m_preview = new();
    double m_lastTime;
    Camera m_camera;

    // Only override materials for the duration of an editor camera render.
    void BeginPreview(ScriptableRenderContext context, Camera camera)
    {
        if (m_camera || (camera.cameraType != CameraType.SceneView && camera.cameraType != CameraType.Game)) return;
        m_camera = camera;
        foreach (var pair in m_preview)
        {
            if (!pair.Key) continue;
            m_originals[pair.Key] = pair.Key.sharedMaterials;
            pair.Key.sharedMaterials = pair.Value;
        }
    }

    void EndPreview(ScriptableRenderContext context, Camera camera)
    {
        if (camera != m_camera) return;
        RestoreMaterials();
        m_camera = null;
    }

    void UpdatePreview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        double now = EditorApplication.timeSinceStartup;
        if (now - m_lastTime < 1.0 / 24) return;
        float delta = Mathf.Min(0.1f, (float)(now - m_lastTime));
        UpdateAppearance(delta);
        if (m_particles && m_particles.gameObject.activeInHierarchy)
            m_particles.Simulate(delta, false, false, false);
        m_lastTime = now;
        SceneView.RepaintAll();
    }

    void Reset()
    {
        const string ROOT = "Assets/Member/Sawada/Cordex/Hologram/";
        m_shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(ROOT + "ModelHologram.shader");
        m_shards = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(ROOT + "Shards.mat");
    }
#endif

    void OnEnable()
    {
#if UNITY_EDITOR
        bool previewFlag = !Application.IsPlaying(gameObject);
        if (previewFlag && (EditorUtility.IsPersistent(this) || !gameObject.scene.IsValid())) return;
#endif
        if (!m_shader)
        {
            Debug.LogWarning("HologramController requires a model shader.", this);
            return;
        }
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is not MeshRenderer && renderer is not SkinnedMeshRenderer) continue;
            if (renderer.GetComponentInParent<HOLOGRAM_CONTROLLER>(true) != this) continue;
            var originals = renderer.sharedMaterials;
            if (originals.Length == 0) continue;
            var replacements = new Material[originals.Length];
            for (int i = 0; i < originals.Length; i++)
            {
                var source = originals[i];
                if (!source) continue;
                var material = new Material(m_shader) { hideFlags = HideFlags.HideAndDontSave };
                if (source.HasProperty("_BaseMap") || source.HasProperty("_MainTex"))
                {
                    material.mainTexture = source.mainTexture;
                    material.mainTextureScale = source.mainTextureScale;
                    material.mainTextureOffset = source.mainTextureOffset;
                }
                replacements[i] = material;
                m_materials.Add(material);
            }
            // Combine all mesh bounds in the controller's coordinate system.
            var matrix = transform.worldToLocalMatrix * renderer.localToWorldMatrix;
            var bounds = renderer.localBounds;
            if (m_originals.Count == 0) m_bounds = new Bounds(matrix.MultiplyPoint3x4(bounds.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var sign = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                m_bounds.Encapsulate(matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, sign)));
            }
            m_originals.Add(renderer, originals);
#if UNITY_EDITOR
            if (previewFlag)
            {
                m_preview.Add(renderer, replacements);
                continue;
            }
#endif
            renderer.sharedMaterials = replacements;
        }
        m_refreshFlag = true;
#if UNITY_EDITOR
        if (previewFlag)
        {
            if (m_preview.Count == 0) return;
            RenderPipelineManager.beginCameraRendering += BeginPreview;
            RenderPipelineManager.endCameraRendering += EndPreview;
            EditorApplication.update += UpdatePreview;
            return;
        }
#endif
        UpdateAppearance(0);
    }

    void OnValidate() => m_refreshFlag = true;

    void LateUpdate()
    {
        if (Application.IsPlaying(gameObject)) UpdateAppearance(Time.deltaTime);
    }

    void UpdateAppearance(float delta)
    {
        if (m_materials.Count == 0) return;
        var parent = transform.parent;
        bool previewFlag = parent && parent.name is "ItemPreviewCamera01" or "ItemPreviewCamera02";
        SetSlotCamera(previewFlag ? parent.GetComponent<Camera>() : null);
        bool slotFlag = m_slotCamera;
        if (slotFlag)
        {
            var size = Vector3.Scale(m_bounds.size, transform.lossyScale);
            m_span = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        float offset = 0f;
        float angle = 0f;
        if (TryGetComponent<MoveRotation>(out var movement) && movement.isActiveAndEnabled)
            movement.EvaluateMotion(slotFlag ? delta * 0.55f : delta, out offset, out angle);
        if (slotFlag) offset = Mathf.Clamp(offset * 0.22f, -m_span * 0.03f, m_span * 0.03f);
        var pivot = transform.TransformPoint(m_bounds.center);
        var motion = new Vector4(pivot.x, pivot.z, angle * Mathf.Deg2Rad, offset);
        var height = transform.worldToLocalMatrix.GetRow(1);
        height.w -= m_bounds.min.y;
        height /= Mathf.Max(m_bounds.size.y, 0.0001f);
        foreach (var material in m_materials)
        {
            material.SetVector("_Height", height);
            material.SetVector("_Motion", motion);
            if (!m_refreshFlag) continue;
            material.SetFloat("_Slot", slotFlag ? 1f : 0f);
            material.SetColor("_Tint", slotFlag ? new Color(0.88f, 0.98f, 1f, 0.89f) : m_surface);
            material.SetColor("_Rim", slotFlag ? new Color(0.38f, 0.93f, 1f) : m_rim);
            material.SetFloat("_Power", slotFlag ? 1.65f : m_rimPower);
            material.SetFloat("_Detail", slotFlag ? 1f : m_textureMix);
            material.SetFloat("_Scan", slotFlag ? 0.09f : m_scanStrength);
        }
        if (m_refreshFlag) ConfigureParticles();
        if (m_particles) m_particles.transform.position = pivot + Vector3.up * offset;
        m_refreshFlag = false;
    }

    void ConfigureParticles()
    {
        if (!m_shards || m_particleCount == 0)
        {
            if (m_particles) m_particles.gameObject.SetActive(false);
            return;
        }
        if (!m_particles)
        {
            var child = new GameObject("Hologram Triangles") { layer = gameObject.layer };
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject)) child.hideFlags = HideFlags.HideAndDontSave;
#endif
            child.transform.SetParent(transform, false);
            m_particles = child.AddComponent<ParticleSystem>();
        }
        m_particles.gameObject.SetActive(true);
        m_particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        m_particles.transform.localPosition = m_bounds.center;
        m_particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = m_shards;
        float size = Mathf.Max(m_bounds.size.x, m_bounds.size.y, m_bounds.size.z);
        float span = m_bounds.size.y + size * 0.48f;
        var main = m_particles.main;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSpeed = 0;
        main.startLifetime = 5;
        main.prewarm = true;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.015f, size * 0.055f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
        main.startColor = m_slotCamera
            ? new ParticleSystem.MinMaxGradient(new Color(0.64f, 0.96f, 1f, 0.8f), Color.white)
            : new ParticleSystem.MinMaxGradient(new Color(m_surface.r, m_surface.g, m_surface.b, 0.65f), m_rim);
        var emission = m_particles.emission;
        emission.rateOverTime = (m_slotCamera ? Mathf.Min(10, m_particleCount) : m_particleCount) / 5f;
        var shape = m_particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.rotation = new Vector3(90, 0, 0);
        shape.position = Vector3.down * (span * 0.5f);
        shape.radius = Mathf.Max(m_bounds.extents.x, m_bounds.extents.z) + size * 0.32f;
        shape.radiusThickness = 0.32f;
        var velocity = m_particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.y = span / 5f;
        velocity.orbitalY = 0.13f;
        var spin = m_particles.rotationOverLifetime;
        spin.enabled = true;
        spin.z = 1.2f;
        var fade = m_particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.alphaKeys = new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f),
            new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) };
        fade.color = gradient;
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
        {
            m_particles.Simulate(main.startLifetime.constant);
            return;
        }
#endif
        m_particles.Play();
    }

    void RestoreMaterials()
    {
        foreach (var pair in m_originals)
            if (pair.Key) pair.Key.sharedMaterials = pair.Value;
    }

    void Release(Object instance)
    {
        if (Application.IsPlaying(gameObject)) Destroy(instance);
        else DestroyImmediate(instance);
    }

    void OnDisable()
    {
        SetSlotCamera(null);
#if UNITY_EDITOR
        RenderPipelineManager.beginCameraRendering -= BeginPreview;
        RenderPipelineManager.endCameraRendering -= EndPreview;
        EditorApplication.update -= UpdatePreview;
        if (m_preview.Count == 0 || m_camera) RestoreMaterials();
        m_preview.Clear();
        m_camera = null;
#else
        RestoreMaterials();
#endif
        m_originals.Clear();
        foreach (var material in m_materials) Release(material);
        m_materials.Clear();
        if (m_particles)
        {
            m_particles.gameObject.SetActive(false);
            Release(m_particles.gameObject);
            m_particles = null;
        }
    }
}
