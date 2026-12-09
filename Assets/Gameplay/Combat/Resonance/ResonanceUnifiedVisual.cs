namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>unified shaped aura, matching token and discharge</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ResonanceUnifiedVisual : MonoBehaviour
    {
        ResonanceUnifiedTuning tuning;
        ResonanceVisualTuning visuals;
        ResonanceUnifiedTuning.Shape shape;
        MeshRenderer[] parts;
        float fieldStartedAt;
        MeshRenderer[] sourceLayers;
        MeshRenderer[] fieldLayers;
        MaterialPropertyBlock[] layerProperties;
        bool[] layerVisible;
        Vector3[] layerOpacities;
        bool layersCaptured;
        bool preserveFieldHue;
        MaterialPropertyBlock properties;
        Color _hue;
        float _opacity = 1;
        float _clock;
        ResonanceActivationVisual trail;
        float _elapsed;
        bool _filled;
        bool _activation;
        float? _previewTime;
        float _previewAge = -1f;
        bool _previewVisible = true;
        Vector3 _contact;
        ResonanceUnifiedTuning.ActivationSettings _revision;

        internal RevFootprintMotion? FootprintMotionOverride { get; set; }
        internal static ResonanceUnifiedVisual Create(Transform parent, ResonanceVisualTuning visuals, ReverberationGlyph glyph, bool filled = false)
        {
            if (!visuals.UnifiedEnabled) return null;

            var data = visuals.unified.Get(glyph);
            if (data == null) return null;

            var go = new GameObject("Unified " + glyph + (filled ? " / filled RES" : " / hollow REV")) { layer = visuals.Layer };
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.identity;

            var v = go.AddComponent<ResonanceUnifiedVisual>();
            v.visuals = visuals;
            v.tuning = visuals.unified;
            v.shape = data;
            v._filled = filled;
            v.properties = new MaterialPropertyBlock();
            v.parts = new MeshRenderer[data.meshes.Length + 1];

            for (int i = 0; i < data.meshes.Length; i++)
            {
                var part = new GameObject("Aura mesh part " + i) { layer = go.layer };
                part.transform.SetParent(go.transform, false);
                part.transform.SetLocalPositionAndRotation(data.positions[i], data.rotations[i]);
                part.transform.localScale = data.scales[i];
                part.AddComponent<MeshFilter>().sharedMesh = data.meshes[i];

                var r = part.AddComponent<MeshRenderer>();
                var materials = new Material[data.meshes[i].subMeshCount];
                for (int j = 0; j < materials.Length; j++) materials[j] = v.tuning.auraMaterial;
                r.sharedMaterials = materials;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                v.parts[i] = r;
            }

            var fill = new GameObject("Same silhouette / interior fill") { layer = go.layer };
            fill.transform.SetParent(go.transform, false);
            fill.transform.localPosition = new Vector3(data.bounds.center.x, data.surfaceHeight, data.bounds.center.z);
            fill.transform.localRotation = Quaternion.Euler(90, 0, 0);
            fill.transform.localScale = new Vector3(data.bounds.size.x, data.bounds.size.z, 1);
            fill.AddComponent<MeshFilter>().sharedMesh = v.tuning.fillMesh;

            var surface = fill.AddComponent<MeshRenderer>();
            surface.sharedMaterial = v.tuning.auraMaterial;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            v.parts[^1] = surface;
            return v;
        }

        internal void Present(Color hue, float opacity, float diameter)
        {
            if (_activation) return;

            _hue = hue;
            _opacity = Mathf.Clamp01(opacity);
            transform.rotation = Quaternion.identity;

            var inherited = transform.parent ? transform.parent.lossyScale : Vector3.one;
            float scale = diameter / Mathf.Max(.001f, shape.Diameter);
            transform.localScale = new Vector3(
                scale / Mathf.Max(.0001f, Mathf.Abs(inherited.x)),
                scale / Mathf.Max(.0001f, Mathf.Abs(inherited.y)),
                scale / Mathf.Max(.0001f, Mathf.Abs(inherited.z)));
            ApplyShape();
        }

        internal void FadeConsumed(Vector3 contact)
        {
            if (fieldLayers != null) CaptureOriginalLayers();
            _activation = true;
            _elapsed = 0f;
            _contact = contact;
            _revision = tuning.useRevisedActivation ? tuning.revisedActivation : null;
            ApplyShape();
        }

        internal void SamplePreview(float fieldTime, float activationAge, bool visible, Vector3 contact,
            ResonanceUnifiedTuning.ActivationSettings revision, bool keepSourceHue)
        {
            _previewTime = fieldTime;
            _previewAge = activationAge;
            _previewVisible = visible;
            _contact = contact;
            _revision = revision;
            preserveFieldHue = keepSourceHue;
        }

        private float FieldOpacity(float age) => age < 0f ? 1f : _revision == null
            ? 1f - Mathf.Clamp01(age / (shape.glyph == ReverberationGlyph.Sustain ? .07f : .15f))
            : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_revision.ReleaseStart, _revision.FieldEnd, age));

        internal void PresentField(Reverberation field)
        {
            if (field == null || fieldLayers != null) return;
            PresentField(field.GetComponentInChildren<Examples.ReverberationEnergyField>(true));
        }

        internal void PresentField(Examples.ReverberationEnergyField original)
        {
            if (_activation || _filled || original == null || fieldLayers != null || tuning.layeredAuraMaterial == null) return;

            fieldStartedAt = Time.time;
            preserveFieldHue = original.PreserveFieldHue;
            sourceLayers = original.GetComponentsInChildren<MeshRenderer>(true);
            fieldLayers = new MeshRenderer[sourceLayers.Length];
            layerProperties = new MaterialPropertyBlock[sourceLayers.Length];
            layerVisible = new bool[sourceLayers.Length];
            layerOpacities = new Vector3[sourceLayers.Length];

            for (int i = 0; i < sourceLayers.Length; i++)
            {
                var source = sourceLayers[i];
                var go = new GameObject("REV energy sheet " + i) { layer = source.gameObject.layer };
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;

                var layer = go.AddComponent<MeshRenderer>();
                layer.sharedMaterial = tuning.layeredAuraMaterial;
                layer.shadowCastingMode = source.shadowCastingMode;
                layer.receiveShadows = source.receiveShadows;
                layer.sortingLayerID = source.sortingLayerID;
                layer.sortingOrder = source.sortingOrder;
                layer.renderingLayerMask = source.renderingLayerMask;
                layer.enabled = false;

                fieldLayers[i] = layer;
                layerProperties[i] = new MaterialPropertyBlock();
            }

            ApplyShape();
        }

        void LateUpdate()
        {
            if (fieldLayers == null) return;

            // after the field component's LateUpdate, including first frame contacts
            if (!_activation || !layersCaptured) CaptureOriginalLayers();
            ApplyLayeredField();
        }

        void CaptureOriginalLayers()
        {
            bool ready = false;
            for (int i = 0; i < fieldLayers.Length; i++)
            {
                var source = sourceLayers[i];
                if (!source)
                {
                    layerVisible[i] = false;
                    continue;
                }

                layerVisible[i] = source.enabled && source.gameObject.activeInHierarchy;

                var target = fieldLayers[i];
                target.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                WorldScale(target.transform, source.transform.lossyScale);

                layerProperties[i].Clear();
                var block = layerProperties[i];
                source.GetPropertyBlock(block);
                layerOpacities[i] = new Vector3(block.GetFloat("_LayerOpacity"),
                    block.GetFloat("_BackgroundLayerOpacity"), block.GetFloat("_MidgroundLayerOpacity"));

                if (layerProperties[i].isEmpty) layerVisible[i] = false;
                else if (layerVisible[i]) ready = true;
            }

            layersCaptured = ready;
        }

        void ApplyLayeredField()
        {
            if (fieldLayers == null) return;

            float age = _activation ? _elapsed : _previewAge;
            bool consuming = age >= 0f;
            float opacity = _previewTime.HasValue ? FieldOpacity(age) : _opacity;
            bool visible = layersCaptured && opacity > 0f && _previewVisible;
            var fieldAge = _previewTime ?? Time.time - fieldStartedAt;
            float compression = consuming && _revision != null
                ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_revision.fieldRetention, _revision.CompressionEnd, age))
                : 0f;
            float disturbance = consuming && _revision != null ? Mathf.Clamp01(age / _revision.CompressionEnd) : -1f;
            float flowAdvance = _revision != null && consuming
                ? Mathf.Max(0f, age - _revision.fieldRetention) * (_revision.compressionFlowSpeed - 1f) * compression : 0f;
            var footprintSeed = Mathf.Repeat(GetInstanceID() * 0.0618f, 1f);
            var footprintMotion = FootprintMotionOverride ?? tuning.footprintMotion;
            var orbit = new Vector4(tuning.footprintOrbitCount, tuning.footprintOrbitSpeed, (int)footprintMotion, 0f);
            var orbitFlicker = new Vector4(tuning.footprintOrbitFlickerMinimum, tuning.footprintOrbitFlickerPeak, 0f, 0f);
            var flow = new Vector4((int)shape.glyph, (fieldAge + flowAdvance) * tuning.FieldSpeed(shape.glyph),
                tuning.fieldFlowStrength, tuning.fieldFlowDistortion);
            var discharge = new Vector4(compression * .45f, tuning.hueRetention, tuning.coreWhiteness, 0f);
            var glyph = tuning.GlyphMask(shape.glyph, out var glyphUv);
            var glyphAvailable = tuning.fieldGlyphOpacity > 0f && glyph != null;
            var suppression = new Vector4(glyphAvailable ? tuning.glyphSuppressionStrength * opacity * (1f - compression) : 0f,
                tuning.glyphSuppressionRadius, tuning.glyphSuppressionSoftness, 0f);
            var glyphFlow = new Vector4(tuning.glyphDistortionStrength, tuning.glyphBrightnessVariation,
                tuning.minimumGlyphBrightness, tuning.glyphEdgeDistortionMultiplier);

            // composite the glyph, silhouette and footprint once across the stacked sheets.
            var overlayLayer = -1;
            for (int i = 0; i < fieldLayers.Length; i++)
            {
                if (layerVisible[i]) overlayLayer = i;
            }

            for (int i = 0; i < fieldLayers.Length; i++)
            {
                var layer = fieldLayers[i];
                layer.enabled = visible && layerVisible[i];
                if (!layer.enabled) continue;

                var block = layerProperties[i];

                if (consuming)
                {
                    block.SetFloat("_LayerOpacity", layerOpacities[i].x * opacity * (1f + compression * .85f));
                    block.SetFloat("_BackgroundLayerOpacity", layerOpacities[i].y * opacity);
                    block.SetFloat("_MidgroundLayerOpacity", layerOpacities[i].z * opacity * (1f + compression * .65f));
                }
                float overlayOpacity = i == overlayLayer && !(consuming && shape.glyph == ReverberationGlyph.Sustain)
                    ? opacity * (1f - compression) : 0f;
                if (sourceLayers[i] != null)
                    layer.sortingOrder = sourceLayers[i].sortingOrder + (i == overlayLayer ? 1 : 0);
                block.SetVector("_RevGlyph", new Vector4(tuning.fieldGlyphSize, glyphAvailable ? overlayOpacity * tuning.fieldGlyphOpacity : 0f,
                    tuning.fieldGlyphIntensity, shape.glyph == ReverberationGlyph.Burst ? 1f : 0f));
                block.SetVector("_RevGlyphSuppression", suppression);
                block.SetVector("_RevGlyphFlow", glyphFlow);
                if (glyphAvailable && overlayOpacity > 0f)
                {
                    block.SetTexture("_RevGlyphMask", glyph);
                    block.SetVector("_RevGlyphUV", new Vector4(glyphUv.x, glyphUv.y, glyphUv.width, glyphUv.height));
                }
                block.SetVector("_RevOutline", new Vector4(overlayOpacity * tuning.fieldOutlineOpacity,
                    tuning.fieldOutlineWidth, tuning.fieldOutlineThreshold, 0f));
                block.SetVector("_RevFootprint", new Vector4(consuming ? 0f : overlayOpacity * tuning.footprintAlpha,
                    tuning.footprintWidth, tuning.footprintSpacing, tuning.footprintDensity));
                block.SetVector("_RevFootprintOrbit", orbit);
                block.SetVector("_RevOrbitFlicker", orbitFlicker);
                block.SetVector("_RevFootprintMotion", new Vector4(fieldAge, tuning.footprintLifetime.x,
                    tuning.footprintLifetime.y, footprintSeed));
                block.SetVector("_RevGlyphCenter", transform.position);
                block.SetVector("_RevFlow", flow);
                block.SetVector("_RevFieldColour", new Vector4(tuning.fieldSaturation, preserveFieldHue ? 0f : tuning.fieldFlowWhiteMix,
                    tuning.FlowStrengthMultiplier(shape.glyph), 0f));
                block.SetVector("_RevDischarge", discharge);
                block.SetColor("_RevDischargeGold", tuning.whiteGold);
                block.SetVector("_RevPlayback", new Vector4(_previewTime ?? 0f, _previewTime.HasValue ? 1f : 0f,
                    compression * (_revision?.compressionStrength ?? 0f), flowAdvance));
                block.SetVector("_RevContact", new Vector4(_contact.x, _contact.z, disturbance,
                    disturbance >= 0f ? Mathf.Max(.35f, layer.bounds.extents.magnitude) : 0f));
                layer.SetPropertyBlock(block);
            }
        }

        internal void DrawIncoming(Vector3 direction)
        {
            if (!trail) trail = ResonanceActivationVisual.CreateTrail(transform, visuals);
            if (!trail) return;

            var e = shape.bounds.extents;
            var heading = new Vector3(direction.x, 0, direction.z).normalized;
            float boundary = shape.glyph == ReverberationGlyph.Burst
                ? 1 / Mathf.Max(.001f, Mathf.Abs(heading.x) / e.x + Mathf.Abs(heading.z) / e.z)
                : Mathf.Max(e.x, e.z);
            var rear = transform.TransformPoint(new Vector3(shape.bounds.center.x, shape.surfaceHeight, shape.bounds.center.z) - heading * boundary);

            trail.DrawTrail(rear, direction, _hue, _clock);
        }

        private void Update()
        {
            _clock += Time.unscaledDeltaTime;
            if (_activation)
            {
                _elapsed += Time.unscaledDeltaTime;
                _opacity = FieldOpacity(_elapsed);
            }
            ApplyShape();
        }

        void ApplyShape()
        {
            if (tuning == null) return;

            float fill = _filled ? 1f : 0f;
            bool visible = _opacity > 0f;
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].enabled = visible && fieldLayers == null && (i < parts.Length - 1 || fill > 0);
            }

            properties.Clear();
            properties.SetMatrix("_AuraWorldToLocal", transform.worldToLocalMatrix);
            properties.SetTexture("_ShapeMask", shape.mask);
            properties.SetVector("_ShapeBounds", new Vector4(shape.bounds.center.x, shape.bounds.center.z, shape.bounds.extents.x, shape.bounds.extents.z));
            properties.SetFloat("_DiamondMode", shape.glyph == ReverberationGlyph.Burst ? 1 : 0);
            properties.SetFloat("_EdgeWidth", tuning.hollowEdgePixels);
            properties.SetVector("_DiamondExtents", new Vector4(shape.bounds.extents.x, shape.bounds.extents.z, 0, 0));
            properties.SetVector("_FillDirection", new Vector4(-.597f, -.802f, 0, 0));
            properties.SetColor("_EnergyColor", _hue);
            properties.SetColor("_GoldColor", tuning.whiteGold);
            properties.SetFloat("_HueRetention", tuning.hueRetention);
            properties.SetFloat("_CoreWhiteness", tuning.coreWhiteness);
            properties.SetFloat("_InnerRadius", tuning.diamondInnerFraction);
            properties.SetFloat("_Fill", fill);
            properties.SetFloat("_Gold", 0f);
            properties.SetFloat("_Clock", _clock);
            properties.SetFloat("_Opacity", _opacity);
            properties.SetFloat("_Emission", tuning.intensity);
            properties.SetFloat("_BackgroundLayerOpacity", tuning.bodyOpacity);
            properties.SetFloat("_LayerOpacity", tuning.currentOpacity);
            properties.SetFloat("_FlowSpeed", tuning.flowSpeed);
            properties.SetFloat("_NoiseScale", tuning.noiseScale);
            properties.SetFloat("_Density", tuning.density);
            properties.SetFloat("_Turbulence", tuning.turbulence);

            foreach (var part in parts) part.SetPropertyBlock(properties);
            ApplyLayeredField();
        }

        private static void WorldScale(Transform t, Vector3 scale)
        {
            var inherited = t.parent ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(scale.x / inherited.x, scale.y / inherited.y, scale.z / inherited.z);
        }

    }
}
