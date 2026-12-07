namespace Game50033
{
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>unified shaped aura, matching token and discharge</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ResonanceUnifiedVisual : MonoBehaviour
    {
        ResonanceUnifiedTuning tuning;
        ResonanceVisualTuning owner;
        ResonanceUnifiedVisual transfer;
        Vector3 contactPoint;
        ResonanceUnifiedTuning.Shape shape;
        MeshRenderer[] parts;
        float fieldStartedAt;
        MeshRenderer[] sourceLayers;
        MeshRenderer[] fieldLayers;
        MaterialPropertyBlock[] layerProperties;
        bool[] layerVisible;
        bool layersCaptured;
        bool preserveFieldHue;
        MaterialPropertyBlock properties;
        SpriteRenderer trail;
        SpriteRenderer hit;
        SpriteRenderer flash;
        DischargeKit kit;
        ParticleSystem sparks;
        Color _hue;
        float _opacity = 1;
        float _clock;
        float _elapsed;
        bool _filled;
        bool _activation;
        bool erupted;

        internal RevFootprintMotion? FootprintMotionOverride { get; set; }
        internal float FillProgress { get; private set; }
        internal float FirstFullFrame { get; private set; } = -1;
        internal int LiveParticles => sparks ? sparks.particleCount : 0;
        internal ResonanceUnifiedTuning.Shape Shape => shape;

        // pooled pixel discharge: one contact sprite, one flash sprite, one spark system per activation
        sealed class DischargeKit
        {
            public GameObject root;
            public SpriteRenderer hit;
            public SpriteRenderer flash;
            public ParticleSystem sparks;
        }

        static readonly Stack<DischargeKit> kitPool = new();
        static readonly Dictionary<(Texture2D, int), Sprite> sheetSprites = new();
        static MaterialPropertyBlock trailBlock;
        static MaterialPropertyBlock sparkBlock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            kitPool.Clear();
            sheetSprites.Clear();
            trailBlock = null;
            sparkBlock = null;
        }

        // frames are sliced from CC0 grid sheets
        static Sprite SheetFrame(Texture2D sheet, Vector2Int cell, int columns, int first, int count, float progress)
        {
            if (!sheet || count <= 0) return null;

            int index = first + Mathf.Min(count - 1, Mathf.FloorToInt(Mathf.Clamp01(progress) * count));
            if (sheetSprites.TryGetValue((sheet, index), out var sprite) && sprite) return sprite;

            var rect = new Rect(index % columns * cell.x, sheet.height - (index / columns + 1) * cell.y, cell.x, cell.y);
            sprite = Sprite.Create(sheet, rect, new Vector2(.5f, .5f), cell.x, 0, SpriteMeshType.FullRect);
            sprite.name = sheet.name + " " + index;
            sheetSprites[(sheet, index)] = sprite;
            return sprite;
        }

        internal static ResonanceUnifiedVisual Create(Transform parent, ResonanceVisualTuning visuals, ReverberationGlyph glyph, bool filled = false)
        {
            if (!visuals.UnifiedEnabled) return null;

            var data = visuals.unified.Get(glyph);
            if (data == null) return null;

            var go = new GameObject("Unified " + glyph + (filled ? " / filled RES" : " / hollow REV")) { layer = visuals.Layer };
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.identity;

            var v = go.AddComponent<ResonanceUnifiedVisual>();
            v.owner = visuals;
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

        internal void ActivateOnce(Vector3? contact = null, Color? incomingHue = null)
        {
            var scene = gameObject.scene;
            transform.SetParent(null, true);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(gameObject, scene);

            // freeze the original sheets on contact, their owner starts its normal fade
            // the detached copy finishes the discharge on its own
            if (fieldLayers != null) CaptureOriginalLayers();

            _activation = true;
            _opacity = 1;
            _elapsed = 0;
            FillProgress = 0;
            contactPoint = contact ?? transform.position;

            if (contact.HasValue && Vector3.Distance(contactPoint, transform.position) > .1f)
            {
                transfer = Create(transform, owner, shape.glyph, true);
                transfer.transform.position = contactPoint;
                transfer.Present(incomingHue ?? _hue, 1, tuning.incomingDiameter);
            }

            EnsureDischarge();
            DrawHit(0);
            ApplyShape();
        }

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
                source.GetPropertyBlock(layerProperties[i]);

                if (layerProperties[i].isEmpty) layerVisible[i] = false;
                else if (layerVisible[i]) ready = true;
            }

            layersCaptured = ready;
        }

        void ApplyLayeredField()
        {
            if (fieldLayers == null) return;

            bool visible = layersCaptured && (!_activation || _elapsed < tuning.structureGoneSeconds);
            var fieldAge = Time.time - fieldStartedAt;
            var footprintSeed = Mathf.Repeat(GetInstanceID() * 0.0618f, 1f);
            var footprintMotion = FootprintMotionOverride ?? tuning.footprintMotion;
            var orbit = new Vector4(tuning.footprintOrbitCount, tuning.footprintOrbitSpeed, (int)footprintMotion, 0f);
            var orbitFlicker = new Vector4(tuning.footprintOrbitFlickerMinimum, tuning.footprintOrbitFlickerPeak, 0f, 0f);
            var flow = new Vector4((int)shape.glyph, fieldAge * tuning.FieldSpeed(shape.glyph),
                tuning.fieldFlowStrength, tuning.fieldFlowDistortion);
            var discharge = new Vector4(_activation ? FillProgress : 0f, tuning.hueRetention, tuning.coreWhiteness, 0f);
            var glyph = tuning.GlyphMask(shape.glyph, out var glyphUv);
            var glyphAvailable = tuning.fieldGlyphOpacity > 0f && glyph != null;
            var suppression = new Vector4(glyphAvailable ? tuning.glyphSuppressionStrength * _opacity : 0f,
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

                float overlayOpacity = i == overlayLayer ? _opacity : 0f;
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
                block.SetVector("_RevFootprint", new Vector4(_activation ? 0f : overlayOpacity * tuning.footprintAlpha,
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
                layer.SetPropertyBlock(block);
            }
        }

        internal void DrawIncoming(Vector3 direction)
        {
            trail ??= CreateSprite("Downloaded RES energy tail", transform, tuning.spriteMaterial);

            var e = shape.bounds.extents;
            var heading = new Vector3(direction.x, 0, direction.z).normalized;
            float boundary = shape.glyph == ReverberationGlyph.Burst
                ? 1 / Mathf.Max(.001f, Mathf.Abs(heading.x) / e.x + Mathf.Abs(heading.z) / e.z)
                : Mathf.Max(e.x, e.z);
            var rear = transform.TransformPoint(new Vector3(shape.bounds.center.x, shape.surfaceHeight, shape.bounds.center.z) - heading * boundary);

            // sprite positions are world space, DrawBeam divides local scale by the shape scale
            DrawBeam(trail, rear, direction, tuning.trailLength, tuning.trailWidth, _clock, _hue, .85f);
        }

        internal static SpriteRenderer CreateSprite(string name, Transform parent, Material material)
        {
            var go = new GameObject(name) { layer = LayerMask.NameToLayer("PixelWorldVFX") };
            go.transform.SetParent(parent, false);

            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = 60;
            r.enabled = false;
            return r;
        }

        internal static void NeutralTrail(SpriteRenderer renderer, ResonanceUnifiedTuning t, Vector3 head, Vector3 direction, Color hue, float clock)
        {
            var camera = Camera.main;
            if (!camera || t.beam.Length == 0)
            {
                renderer.enabled = false;
                return;
            }

            renderer.enabled = true;
            renderer.sprite = t.beam[Mathf.FloorToInt(clock * 90) % t.beam.Length];

            var d = Vector3.ProjectOnPlane(direction, camera.transform.forward).normalized;
            float angle = Mathf.Atan2(Vector3.Dot(d, camera.transform.up), Vector3.Dot(d, camera.transform.right)) * Mathf.Rad2Deg;
            renderer.transform.rotation = camera.transform.rotation * Quaternion.Euler(0, 0, angle - 90);
            renderer.transform.position = head - d * t.trailLength * .5f;
            WorldScale(renderer.transform, new Vector3(t.trailWidth / renderer.sprite.bounds.size.x, t.trailLength / renderer.sprite.bounds.size.y, 1));

            trailBlock ??= new MaterialPropertyBlock();
            var block = trailBlock;
            block.Clear();

            var rect = renderer.sprite.rect;
            var tex = renderer.sprite.texture;
            block.SetVector("_FrameRect", new Vector4(rect.x / tex.width, rect.y / tex.height, rect.width / tex.width, rect.height / tex.height));

            hue.a = .85f;
            block.SetColor("_TintColor", hue);
            block.SetColor("_CoreColor", Color.Lerp(hue, Color.white, .8f));
            block.SetFloat("_Intensity", t.intensity * 1.7f);
            block.SetFloat("_Taper", 1);
            block.SetFloat("_AlphaPower", .4f);
            renderer.SetPropertyBlock(block);
        }

        internal static void PlayDelivery(ResonanceVisualTuning visuals, Vector3 ground)
        {
            var v = Create(null, visuals, ReverberationGlyph.Sustain, true);
            if (v == null) return;

            v.transform.position = ground + Vector3.up * visuals.rendering.groundHeight;
            v.Present(visuals.unified.whiteGold, 1, .65f);
            v.ActivateOnce();
        }

        void EnsureDischarge()
        {
            if (kit != null) return;

            while (kitPool.Count > 0 && kit == null)
            {
                var pooled = kitPool.Pop();
                if (pooled.root) kit = pooled;
            }
            kit ??= BuildKit();

            kit.root.layer = gameObject.layer;
            kit.sparks.gameObject.layer = gameObject.layer;
            kit.root.transform.SetParent(transform, false);
            kit.root.SetActive(true);

            hit = kit.hit;
            flash = kit.flash;
            sparks = kit.sparks;
            hit.enabled = false;
            flash.enabled = false;
        }

        DischargeKit BuildKit()
        {
            var k = new DischargeKit { root = new GameObject("RES pixel discharge") };
            k.hit = CreateSprite("Contact / hit-spark", k.root.transform, tuning.combustionMaterial);
            k.flash = CreateSprite("Eruption / combo-flash", k.root.transform, tuning.combustionMaterial);

            var go = new GameObject("Angular pixel sparks");
            go.transform.SetParent(k.root.transform, false);
            k.sparks = go.AddComponent<ParticleSystem>();
            k.sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = k.sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startSpeed = 0;
            main.maxParticles = 48;
            main.gravityModifier = tuning.sparkGravity;

            var emission = k.sparks.emission;
            emission.enabled = false;
            var psShape = k.sparks.shape;
            psShape.enabled = false;

            var fade = k.sparks.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;

            var shrink = k.sparks.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, .35f));

            var renderer = k.sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = tuning.sparkMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = tuning.sparkStretch;
            renderer.lengthScale = 1;
            return k;
        }

        void ReleaseKit()
        {
            if (kit == null) return;

            var k = kit;
            kit = null;
            hit = null;
            flash = null;
            sparks = null;
            if (!k.root) return;

            k.sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            k.hit.enabled = false;
            k.flash.enabled = false;

            // detach before destroy so the next activation can reuse the kit
            k.root.transform.SetParent(null, false);
            k.root.SetActive(false);
            kitPool.Push(k);
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        internal void Advance(float delta)
        {
            _clock += Mathf.Max(0, delta);
            if (!_activation)
            {
                ApplyShape();
                return;
            }

            _elapsed += Mathf.Max(0, delta);
            FillProgress = Mathf.Clamp01(_elapsed / Mathf.Clamp(tuning.fillSeconds, .02f, .1f));

            if (transfer)
            {
                float progress = Mathf.Clamp01(_elapsed / Mathf.Clamp(tuning.transferSeconds, .01f, .07f));
                transfer.transform.position = Vector3.Lerp(contactPoint, transform.position, progress);
                transfer.DrawIncoming(transform.position - contactPoint);
                if (progress >= 1)
                {
                    transfer.gameObject.SetActive(false);
                    Destroy(transfer.gameObject);
                    transfer = null;
                }
            }

            if (_elapsed + .000001f >= tuning.fillSeconds) FillProgress = 1;
            if (FirstFullFrame < 0 && FillProgress >= 1) FirstFullFrame = _elapsed;

            if (!erupted && _elapsed + .000001f >= tuning.eruptionSeconds)
            {
                erupted = true;
                if (_elapsed < tuning.primaryEndSeconds) Erupt();
            }

            DrawHit(_elapsed);
            DrawFlash(_elapsed - tuning.eruptionSeconds);

            if (_elapsed + .000001f >= tuning.primaryEndSeconds && hit)
            {
                hit.enabled = false;
                flash.enabled = false;
            }

            ApplyShape();

            if (_elapsed + .000001f >= tuning.residualEndSeconds)
            {
                Clear();
                ReleaseKit();
                Destroy(gameObject);
            }
        }

        void ApplyShape()
        {
            if (tuning == null) return;

            float fill = _activation ? FillProgress : _filled ? 1 : 0;
            bool visible = !_activation || _elapsed < tuning.structureGoneSeconds;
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
            properties.SetFloat("_Gold", _activation ? fill : 0);
            properties.SetFloat("_Clock", _clock);
            properties.SetFloat("_Opacity", _opacity);
            properties.SetFloat("_Emission", tuning.intensity);
            properties.SetFloat("_BackgroundLayerOpacity", tuning.bodyOpacity);
            properties.SetFloat("_LayerOpacity", tuning.currentOpacity);
            properties.SetFloat("_FlowSpeed", tuning.flowSpeed);
            properties.SetFloat("_NoiseScale", tuning.noiseScale);
            properties.SetFloat("_Density", tuning.density);
            properties.SetFloat("_Turbulence", tuning.turbulence);

            float shock = _activation && erupted
                ? Mathf.Clamp01((_elapsed - tuning.eruptionSeconds) / Mathf.Max(.01f, tuning.structureGoneSeconds - tuning.eruptionSeconds))
                : -1;
            properties.SetFloat("_ShockStrength", shock >= 0 ? (1 - shock) * tuning.shockwaveStrength : 0);
            if (shock >= 0 && tuning.ring.Length > 0)
            {
                var f = tuning.ring[Mathf.Min(tuning.ring.Length - 1, Mathf.FloorToInt(shock * tuning.ring.Length))];
                var r = f.rect;
                properties.SetTexture("_ShockTex", f.texture);
                properties.SetVector("_ShockRect", new Vector4(r.x / f.texture.width, r.y / f.texture.height, r.width / f.texture.width, r.height / f.texture.height));
                properties.SetFloat("_ShockRadius", Mathf.Lerp(.2f, 1.8f, shock));
            }

            foreach (var part in parts) part.SetPropertyBlock(properties);
            ApplyLayeredField();
        }

        void DrawHit(float age)
        {
            if (!hit) return;

            var frame = age >= 0 && age < .095f
                ? SheetFrame(tuning.contactSheet, tuning.contactCell, tuning.sheetColumns, tuning.contactFirstFrame, tuning.contactFrameCount, age / .095f)
                : null;
            hit.enabled = frame != null;
            if (!frame) return;

            hit.sprite = frame;
            hit.transform.position = contactPoint + Vector3.up * .35f;
            hit.transform.rotation = ViewRotation;
            WorldScale(hit.transform, Vector3.one * (tuning.impactSize / frame.bounds.size.x));
            SpriteProperties(hit, _hue, 1, 0, tuning.contactGain, tuning.whiteGold, .9f);
        }

        void DrawFlash(float age)
        {
            if (!flash) return;

            float duration = Mathf.Min(tuning.combustionImpactSeconds, tuning.primaryEndSeconds - tuning.eruptionSeconds);
            var frame = erupted && age >= 0 && age < duration
                ? SheetFrame(tuning.flashSheet, tuning.flashCell, tuning.sheetColumns, tuning.flashFirstFrame, tuning.flashFrameCount, age / Mathf.Max(.001f, duration))
                : null;
            flash.enabled = frame != null;
            if (!frame) return;

            flash.sprite = frame;
            flash.transform.position = transform.position + Vector3.up * .43f;
            flash.transform.rotation = ViewRotation;
            WorldScale(flash.transform, Vector3.one * (tuning.flashSize / frame.bounds.size.x));
            SpriteProperties(flash, _hue, 1, 0, tuning.flashGain, tuning.whiteGold, .9f);
        }

        void DrawBeam(SpriteRenderer renderer, Vector3 head, Vector3 direction, float length, float width, float at, Color tint, float alpha)
        {
            renderer.enabled = true;
            renderer.sprite = tuning.beam[Mathf.FloorToInt(at * 90) % tuning.beam.Length];

            var camera = Camera.main;
            if (!camera)
            {
                renderer.enabled = false;
                return;
            }

            var d = Vector3.ProjectOnPlane(direction, camera.transform.forward).normalized;
            float angle = Mathf.Atan2(Vector3.Dot(d, camera.transform.up), Vector3.Dot(d, camera.transform.right)) * Mathf.Rad2Deg;
            renderer.transform.rotation = camera.transform.rotation * Quaternion.Euler(0, 0, angle - 90);
            renderer.transform.position = head - d * length * .5f;
            WorldScale(renderer.transform, new Vector3(width / renderer.sprite.bounds.size.x, length / renderer.sprite.bounds.size.y, 1));
            SpriteProperties(renderer, tint, alpha, 1, 1.7f);
        }

        // instrument hue everywhere, white-gold only for the hottest pixels via core
        void SpriteProperties(SpriteRenderer r, Color tint, float alpha, float taper, float gain, Color? core = null, float alphaPower = .4f)
        {
            properties.Clear();
            tint.a = alpha;

            var rect = r.sprite.rect;
            var tex = r.sprite.texture;
            properties.SetVector("_FrameRect", new Vector4(rect.x / tex.width, rect.y / tex.height, rect.width / tex.width, rect.height / tex.height));
            properties.SetColor("_TintColor", tint);
            properties.SetColor("_CoreColor", core ?? Color.Lerp(tint, Color.white, .8f));
            properties.SetFloat("_Intensity", tuning.intensity * gain);
            properties.SetFloat("_Taper", taper);
            properties.SetFloat("_AlphaPower", alphaPower);
            r.SetPropertyBlock(properties);
        }

        void Erupt()
        {
            sparkBlock ??= new MaterialPropertyBlock();
            sparkBlock.Clear();

            // take colour from the particle, only core spark white-gold
            sparkBlock.SetTexture("_MainTex", Texture2D.whiteTexture);
            sparkBlock.SetVector("_FrameRect", new Vector4(0, 0, 1, 1));
            sparkBlock.SetColor("_TintColor", Color.white);
            sparkBlock.SetColor("_CoreColor", Color.white);
            sparkBlock.SetFloat("_Intensity", tuning.intensity * 1.8f);
            sparks.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(sparkBlock);

            var random = new System.Random(813);
            float remaining = tuning.residualEndSeconds - _elapsed;
            var centre = new Vector3(shape.bounds.center.x, 0, shape.bounds.center.z);
            for (int i = 0; i < tuning.residualSparkCount; i++)
            {
                var p = EmissionPoint(random);
                var outward = transform.TransformDirection(new Vector3(p.x - centre.x, 0, p.z - centre.z));
                outward.y = 0;
                outward = outward.sqrMagnitude < .0001f
                    ? Quaternion.Euler(0, Range(random, 0, 360), 0) * Vector3.forward
                    : outward.normalized;

                var dir = Quaternion.Euler(0, Range(random, -35, 35), 0) * outward;
                if (shape.glyph == ReverberationGlyph.Encore)
                    dir = Quaternion.Euler(0, Range(random, -25, 25), 0) * Vector3.forward;
                else if (shape.glyph == ReverberationGlyph.Reprise || shape.glyph == ReverberationGlyph.Sustain)
                    dir = (dir + Vector3.Cross(Vector3.up, dir) * .7f).normalized;

                float speed = Range(random, tuning.sparkSpeed.x, tuning.sparkSpeed.y);
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = transform.TransformPoint(p),
                    velocity = dir * speed + Vector3.up * speed * .45f,
                    startLifetime = Mathf.Min(remaining, Range(random, tuning.sparkLifetime.x, tuning.sparkLifetime.y)),
                    startSize = Range(random, tuning.sparkSize.x, tuning.sparkSize.y),
                    startColor = random.NextDouble() < tuning.sparkGoldFraction
                        ? tuning.whiteGold
                        : Color.Lerp(_hue, tuning.whiteGold, Range(random, 0, .2f))
                }, 1);
            }
        }

        static float Range(System.Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        Vector3 EmissionPoint(System.Random random)
        {
            if (shape.glyph != ReverberationGlyph.Burst)
                return shape.emissionPoints[random.Next(shape.emissionPoints.Length)];

            float perimeter = Range(random, 0, 3.9999f);
            int side = Mathf.FloorToInt(perimeter);
            float t = perimeter - side;
            var e = shape.bounds.extents;
            var points = new[]
            {
                new Vector3(0, shape.surfaceHeight, e.z),
                new Vector3(e.x, shape.surfaceHeight, 0),
                new Vector3(0, shape.surfaceHeight, -e.z),
                new Vector3(-e.x, shape.surfaceHeight, 0)
            };

            // mix surface emission with irregular edge emission
            return random.NextDouble() < .55
                ? shape.emissionPoints[random.Next(shape.emissionPoints.Length)]
                : Vector3.Lerp(points[side], points[(side + 1) % 4], t);
        }

        static Quaternion ViewRotation => Camera.main ? Camera.main.transform.rotation : Quaternion.Euler(43.03f, 0, 0);

        static void WorldScale(Transform t, Vector3 scale)
        {
            var inherited = t.parent ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(scale.x / inherited.x, scale.y / inherited.y, scale.z / inherited.z);
        }

        void Clear()
        {
            if (sparks) sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void OnDisable() => Clear();
    }
}
