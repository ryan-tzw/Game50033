namespace Game50033
{
    using System;
    using System.Collections;
    using UnityEngine;
    using UnityEngine.UIElements;
    using Object = UnityEngine.Object;

    // plays inside the existing encounter intro, the caller handles the walk in and starting the fight
    internal sealed class BossEncounterReveal
    {
        private readonly Transform _owner;
        private readonly BossEncounterRevealTuning _tuning;
        private readonly BossEncounterRevealTuning.Profile _profile;
        private readonly BaseBoss _boss;
        private readonly int _number;
        private Camera _camera;
        private Vector3 _returnPosition;
        private float _returnSize;
        private GameObject _documentObject;
        private VisualElement _root, _upper, _face, _lower, _title, _hitFlash;
        private VisualElement _signature, _bottle;
        private float _signatureProgress;
        private Label _overprint, _numberInk;
        private VisualElement _playerHud;
        private StyleEnum<Visibility> _hudVisibility;
        private AudioSource _whoosh, _impact, _signatureAudio;
        private MusicManager _music;
        private bool _playing;
        internal float SoundtrackFadeSeconds => _tuning.soundtrackFadeSeconds;

        internal BossEncounterReveal(Transform owner, BossEncounterRevealTuning tuning,
            BossEncounterRevealTuning.Profile profile, BaseBoss boss, int number)
        {
            _owner = owner;
            _tuning = tuning;
            _profile = profile;
            _boss = boss;
            _number = number;
        }

        internal IEnumerator Play(Camera camera, Vector3 returnPosition, float returnSize,
            float duration, Action reachedBoss = null, Action exitStarted = null)
        {
            _camera = camera;
            _returnPosition = returnPosition;
            _returnSize = returnSize;
            _playing = true;

            var startPosition = camera.transform.position;
            var startSize = camera.orthographicSize;
            var right = camera.transform.right;
            var up = camera.transform.up;
            var toBoss = _boss.transform.position + Vector3.up * _profile.focusHeight - startPosition;
            var focusPosition = startPosition + right * Vector3.Dot(toBoss, right) + up * Vector3.Dot(toBoss, up);
            var focusSize = returnSize * _profile.zoom;
            var panTime = duration * _profile.panPortion;
            var returnTime = duration * _profile.exitPortion;
            var exitAt = duration - returnTime;
            var stabTransient = _tuning.titleStab
                ? Mathf.Clamp(_tuning.stabTransientSeconds, 0f, _tuning.titleStab.length - 0.001f) : 0f;
            var stabStart = panTime - stabTransient;
            // the impact frame holds still for the hit stop, then everything after the hit plays out from there
            var hitStop = Mathf.Clamp(_tuning.hitStopSeconds, 0f, Mathf.Max(0f, exitAt - panTime));
            var holdSpan = exitAt - panTime - hitStop;
            var pushedSize = focusSize * (1f - _tuning.holdPush);
            var signatureAt = Mathf.Min(panTime + hitStop + _profile.signatureDelay, Mathf.Max(panTime, exitAt - 0.02f));

            BuildCard();
            StartWhoosh(panTime);
            _music = MusicManager.Current;

            var elapsed = 0f;
            var landed = false;
            var exiting = false;
            var stabStarted = false;
            var signatureStarted = false;
            while (_playing && _camera && !SoundCue.IsChangingScene)
            {
                if (!stabStarted && elapsed >= stabStart)
                {
                    stabStarted = true;
                    StartStab(Mathf.Min(stabTransient, elapsed - stabStart));
                }
                if (!landed && elapsed >= panTime)
                {
                    landed = true;
                    _whoosh.Stop();
                    reachedBoss?.Invoke();
                }
                if (!exiting && elapsed >= exitAt)
                {
                    exiting = true;
                    exitStarted?.Invoke();
                }
                if (!_playing) yield break;
                if (!signatureStarted && landed && elapsed >= signatureAt)
                {
                    signatureStarted = true;
                    if (_signatureAudio) _signatureAudio.PlayDelayed(_profile.signatureClipDelay);
                }

                var pan = Fraction(elapsed, panTime);
                var exit = exiting ? Fraction(elapsed - exitAt, returnTime) : 0f;
                var cameraEase = OutCubic(pan);
                var returnEase = Mathf.SmoothStep(0f, 1f, exit);
                var sinceImpact = elapsed - panTime;
                // time since the hit stop released, 0 while the impact frame is frozen
                var settle = Mathf.Max(0f, sinceImpact - hitStop);
                // slow push in over the hold, then the return starts from the pushed framing
                var push = landed ? Fraction(settle, holdSpan) : 0f;
                var position = exiting ? Vector3.Lerp(focusPosition, returnPosition, returnEase)
                    : Vector3.Lerp(startPosition, focusPosition, cameraEase);
                var size = exiting ? Mathf.Lerp(pushedSize, returnSize, returnEase)
                    : Mathf.Lerp(startSize, focusSize, cameraEase) * (1f - _tuning.holdPush * push);
                if (landed)
                {
                    // frozen on the first shake offset and full punch during the hit stop
                    var shake = _profile.shakeDistance * (1f - Fraction(settle, _profile.shakeSeconds));
                    position += right * (Mathf.Sin(settle * 96f + 0.85f) * shake)
                        + up * (Mathf.Cos(settle * 79f) * shake * 0.55f);
                    // small zoom punch on the hit
                    var punch = 1f - Fraction(settle, 0.28f);
                    size *= 1f - 0.06f * punch * punch;
                }
                camera.transform.position = position;
                camera.orthographicSize = size;

                var cardExit = exiting ? Fraction(elapsed - exitAt, _tuning.cardExitSeconds) : 0f;
                Draw(pan, sinceImpact, settle, cardExit);
                DrawSignature(elapsed - signatureAt);
                TrimSignatureAudio(elapsed - signatureAt - _profile.signatureClipDelay);
                if (!landed)
                    _whoosh.volume = _tuning.swishVolume * (1f - Mathf.InverseLerp(0.96f, 1f, pan));
                if (exiting) _impact.volume = _tuning.stabVolume * (1f - Mathf.SmoothStep(0f, 1f, exit));
                if (_music)
                {
                    // bring the music back up once the new track takes over
                    var blend = Fraction(sinceImpact, _tuning.soundtrackFadeSeconds);
                    var titleGain = Mathf.Lerp(_tuning.musicGain, _tuning.titleMusicGain, blend * blend);
                    var gain = landed ? Mathf.Lerp(titleGain, 1f, returnEase)
                        : Mathf.Lerp(1f, _tuning.musicGain, OutCubic(Fraction(elapsed, _tuning.musicDuckSeconds)));
                    _music.SetEncounterRevealGain(gain);
                }
                if (elapsed >= duration) break;
                yield return null;
                elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
            }
            Stop();
        }

        private void BuildCard()
        {
            _documentObject = new GameObject("Boss Encounter Reveal");
            _documentObject.SetActive(false);
            _documentObject.transform.SetParent(_owner, false);
            var document = _documentObject.AddComponent<UIDocument>();
            document.panelSettings = _tuning.panel;
            document.visualTreeAsset = _tuning.titleCard;
            document.sortingOrder = 25f;
            _documentObject.SetActive(true);
            document.rootVisualElement.pickingMode = PickingMode.Ignore;
            _root = document.rootVisualElement.Q("encounter-reveal");
            _upper = _root.Q("upper-ink");
            _face = _root.Q("ribbon-face");
            _lower = _root.Q("lower-ink");
            _title = _root.Q("title");
            _hitFlash = _root.Q("hit-flash");

            var theme = _tuning.theme;
            _upper.style.backgroundColor = _profile.accent;
            _face.style.backgroundColor = Color.Lerp(theme.BasePlum, _profile.overprint, 0.30f);
            // cream highlight edges, with a dark ink line under the face ribbon
            _upper.style.borderTopColor = _upper.style.borderBottomColor = theme.Cream;
            _lower.style.borderTopColor = _lower.style.borderBottomColor = theme.Cream;
            _face.style.borderTopColor = theme.Cream;
            _face.style.borderBottomColor = theme.BasePlum;
            _lower.style.backgroundColor = _profile.overprint;
            _hitFlash.style.backgroundColor = _profile.accent;
            BindSignature();
            var number = _root.Q<Label>("encounter-number");
            number.text = $"ENCOUNTER {_number:00}";
            number.style.backgroundColor = _profile.accent;
            CrescendoDecorations.StyleText(number, theme.Numbers, theme.BasePlum);
            var name = _boss.DisplayName.ToUpperInvariant();
            var nameplate = _root.Q<Label>("boss-name");
            nameplate.text = name;
            CrescendoDecorations.StyleText(nameplate, theme.Heading, _tuning.nameColor);
            nameplate.style.unityTextOutlineWidth = _tuning.nameOutlineWidth;
            nameplate.style.unityTextOutlineColor = theme.BasePlum;
            _overprint = _root.Q<Label>("boss-overprint");
            _overprint.text = name;
            CrescendoDecorations.StyleText(_overprint, theme.Heading, _profile.accent);
            _numberInk = _root.Q<Label>("number-overprint");
            _numberInk.text = _number.ToString("00");
            CrescendoDecorations.StyleText(_numberInk, theme.Numbers, _profile.accent);

            var gameplayHud = Object.FindFirstObjectByType<GameplayHUD>();
            if (gameplayHud)
            {
                _playerHud = gameplayHud.GetComponent<UIDocument>().rootVisualElement;
                _hudVisibility = _playerHud.style.visibility;
                _playerHud.style.visibility = Visibility.Hidden;
            }

            _whoosh = AddSource();
            _impact = AddSource();
            if (_profile.signatureClip)
            {
                _signatureAudio = AddSource();
                _signatureAudio.clip = _profile.signatureClip;
                _signatureAudio.volume = _profile.signatureVolume;
            }
        }

        private void BindSignature()
        {
            var bark = _root.Q("signature-bark");
            var bottle = _root.Q("signature-bottle");
            var arc = _root.Q("signature-arc");
            bark.style.display = bottle.style.display = arc.style.display = DisplayStyle.None;
            switch (_profile.signatureEffect)
            {
                case BossEncounterRevealTuning.SignatureEffect.Bark:
                    _signature = bark;
                    var tint = CrescendoDecorations.Alpha(_profile.accent, 0.7f);
                    foreach (var ring in _signature.Children())
                    {
                        ring.style.borderTopColor = ring.style.borderRightColor =
                            ring.style.borderBottomColor = ring.style.borderLeftColor = tint;
                    }
                    break;
                case BossEncounterRevealTuning.SignatureEffect.Bottle:
                    _signature = bottle;
                    _bottle = new VisualElement { pickingMode = PickingMode.Ignore };
                    _bottle.style.position = Position.Absolute;
                    _bottle.style.width = _bottle.style.height = BottleSize;
                    _bottle.style.backgroundImage = _profile.signatureSprite
                        ? new StyleBackground(_profile.signatureSprite) : StyleKeyword.None;
                    _signature.Add(_bottle);
                    _signature.generateVisualContent += PaintShards;
                    break;
                case BossEncounterRevealTuning.SignatureEffect.Arc:
                    _signature = arc;
                    _signature.generateVisualContent += PaintArc;
                    break;
            }
            if (_signature != null)
            {
                _signature.style.display = DisplayStyle.Flex;
                _signature.style.opacity = 0f;
            }
        }

        private const float BottleSize = 96f;
        private const float BottleFlight = 0.55f;
        private const int ShardCount = 14;

        // throw path as fractions of the screen
        private static readonly Vector2 ThrowFrom = new(0.40f, 0.62f), ThrowTo = new(0.66f, 0.60f);
        private const float ThrowLift = 0.26f;

        private Vector2 BottlePosition(Rect rect, float flight) => new(
            rect.width * Mathf.Lerp(ThrowFrom.x, ThrowTo.x, flight),
            rect.height * (Mathf.Lerp(ThrowFrom.y, ThrowTo.y, flight) - ThrowLift * 4f * flight * (1f - flight)));

        private static readonly Color Liquor = new(0.97f, 0.64f, 0.20f, 1f);
        private const int CrownSpikes = 13;
        private const int Droplets = 22;

        // bottle 
        private void PaintShards(MeshGenerationContext context)
        {
            if (_signatureProgress < BottleFlight) return;
            var burst = Fraction(_signatureProgress - BottleFlight, 1f - BottleFlight);
            var rect = context.visualElement.contentRect;
            var painter = context.painter2D;
            var center = BottlePosition(rect, 1f);
            var unit = Mathf.Min(rect.width, rect.height);
            var spread = OutCubic(Fraction(burst, 0.55f));
            var radius = unit * 0.20f * spread;
            var fade = 1f - Mathf.SmoothStep(0.6f, 1f, burst);
            const float squash = 0.38f;

            // ring
            painter.strokeColor = CrescendoDecorations.Alpha(_tuning.theme.Cream, 0.8f * (1f - Fraction(burst, 0.35f)));
            painter.lineWidth = 4f;
            painter.BeginPath();
            Ellipse(center, unit * 0.30f * OutCubic(Fraction(burst, 0.35f)), squash);
            painter.Stroke();

            // puddle
            Fill(CrescendoDecorations.Alpha(_profile.overprint, 0.85f * fade), center + new Vector2(0f, 6f), radius * 1.08f, squash);
            Fill(CrescendoDecorations.Alpha(Liquor, 0.95f * fade), center, radius, squash);
            Fill(CrescendoDecorations.Alpha(_tuning.theme.Cream, 0.55f * fade), center + new Vector2(-radius * 0.15f, -radius * 0.05f), radius * 0.45f, squash);

            // crown spikes
            var lift = Mathf.Sin(Mathf.PI * Fraction(burst, 0.7f));
            for (var i = 0; i < CrownSpikes; i++)
            {
                var angle = (i + 0.5f) * (2f * Mathf.PI / CrownSpikes);
                var jitter = 0.6f + 0.4f * ((i * 5) % 4) / 3f;
                var foot = center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * squash);
                var height = unit * 0.16f * jitter * lift * (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(angle)));
                var lean = new Vector2(Mathf.Cos(angle) * height * 0.35f, -height);
                var half = unit * 0.014f * (1f + 0.5f * lift);
                painter.fillColor = CrescendoDecorations.Alpha(i % 2 == 0 ? Liquor : _tuning.theme.Cream, 0.95f * fade);
                painter.BeginPath();
                painter.MoveTo(foot + new Vector2(-half, 0f));
                painter.LineTo(foot + lean);
                painter.LineTo(foot + new Vector2(half, 0f));
                painter.ClosePath();
                painter.Fill();
            }

            // droplets
            for (var i = 0; i < Droplets; i++)
            {
                var angle = (i * 2.399f) % (2f * Mathf.PI);
                var speed = unit * (0.28f + 0.30f * ((i * 3) % 7) / 6f);
                var life = burst * (0.8f + 0.2f * (i % 3) / 2f);
                var at = center + new Vector2(Mathf.Cos(angle) * speed * 1.2f * life,
                    -Mathf.Abs(Mathf.Sin(angle)) * speed * 1.3f * life + unit * 0.9f * life * life);
                var size = Mathf.Lerp(unit * 0.014f, unit * 0.005f, life) * (1f + (i % 4) * 0.25f);
                Fill(CrescendoDecorations.Alpha(i % 4 == 0 ? _tuning.theme.Cream : Liquor, fade), at, size, 1f);
            }

            // glass shards
            for (var i = 0; i < ShardCount; i++)
            {
                var angle = (i + 0.37f * (i % 3)) * (2f * Mathf.PI / ShardCount);
                var speed = unit * (0.34f + 0.26f * ((i * 7) % 5) / 4f);
                var at = center + new Vector2(Mathf.Cos(angle) * speed * 1.3f * burst,
                    Mathf.Sin(angle) * speed * burst - unit * 0.18f * Mathf.Sin(Mathf.PI * burst) + unit * 0.45f * burst * burst);
                var spin = angle + burst * (4f + i % 5);
                var along = new Vector2(Mathf.Cos(spin), Mathf.Sin(spin));
                var across = new Vector2(-along.y, along.x) * 0.4f;
                var size = Mathf.Lerp(unit * 0.030f, unit * 0.014f, burst);
                painter.fillColor = CrescendoDecorations.Alpha(i % 3 == 0 ? _tuning.theme.Cream : _profile.accent, fade);
                painter.BeginPath();
                painter.MoveTo(at + along * size);
                painter.LineTo(at + across * size);
                painter.LineTo(at - along * size * 0.6f);
                painter.LineTo(at - across * size);
                painter.ClosePath();
                painter.Fill();
            }

            void Ellipse(Vector2 at, float r, float flat)
            {
                const int steps = 28;
                for (var k = 0; k <= steps; k++)
                {
                    var a = k * (2f * Mathf.PI / steps);
                    var point = at + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * flat);
                    if (k == 0) painter.MoveTo(point);
                    else painter.LineTo(point);
                }
            }

            void Fill(Color color, Vector2 at, float r, float flat)
            {
                if (r <= 0.5f) return;
                painter.fillColor = color;
                painter.BeginPath();
                Ellipse(at, r, flat);
                painter.ClosePath();
                painter.Fill();
            }
        }

        // bouncing arc beam with one bounce
        private static readonly Vector2[] ArcPath = { new(0.02f, 0.82f), new(0.58f, 0.16f), new(0.98f, 0.58f) };

        private void PaintArc(MeshGenerationContext context)
        {
            var rect = context.visualElement.contentRect;
            var painter = context.painter2D;
            var first = Vector2.Distance(Scaled(rect, 0), Scaled(rect, 1));
            var total = first + Vector2.Distance(Scaled(rect, 1), Scaled(rect, 2));
            var head = total * OutCubic(Fraction(_signatureProgress, 0.7f));
            var tail = Mathf.Lerp(Mathf.Max(0f, head - total * 0.55f), head, Fraction(_signatureProgress - 0.55f, 0.45f));
            Stroke(_profile.overprint, 26f);
            Stroke(_profile.accent, 10f);
            Stroke(_tuning.theme.Cream, 3f);

            if (head > first)
            {
                // spark at the bounce
                var bounce = Scaled(rect, 1);
                var flash = 1f - Fraction(head - first, total * 0.3f);
                painter.strokeColor = CrescendoDecorations.Alpha(_tuning.theme.Cream, flash);
                painter.lineWidth = 3f;
                painter.BeginPath();
                painter.Arc(bounce, Mathf.Lerp(12f, 46f, 1f - flash), 0f, 360f);
                painter.Stroke();
            }

            void Stroke(Color color, float width)
            {
                painter.strokeColor = color;
                painter.lineWidth = width;
                painter.lineCap = LineCap.Round;
                painter.lineJoin = LineJoin.Round;
                painter.BeginPath();
                painter.MoveTo(At(tail));
                if (tail < first && head > first) painter.LineTo(Scaled(rect, 1));
                painter.LineTo(At(head));
                painter.Stroke();
            }

            Vector2 At(float distance) => distance <= first
                ? Vector2.Lerp(Scaled(rect, 0), Scaled(rect, 1), distance / first)
                : Vector2.Lerp(Scaled(rect, 1), Scaled(rect, 2), (distance - first) / (total - first));
        }

        private static Vector2 Scaled(Rect rect, int index) => Vector2.Scale(ArcPath[index], rect.size);

        private void DrawSignature(float age)
        {
            if (_signature == null || age < 0f) return;
            var progress = Fraction(age, _profile.signatureDuration);
            _signatureProgress = progress;
            switch (_profile.signatureEffect)
            {
                case BossEncounterRevealTuning.SignatureEffect.Bottle:
                    DrawBottle(progress);
                    return;
                case BossEncounterRevealTuning.SignatureEffect.Arc:
                    _signature.style.opacity = 1f - Mathf.SmoothStep(0.65f, 1f, progress);
                    _signature.MarkDirtyRepaint();
                    return;
            }
            var eased = OutCubic(progress);
            _signature.style.opacity = 0.85f * (1f - Mathf.SmoothStep(0f, 1f, progress));
            var scale = Mathf.Lerp(0.52f, 1.25f, eased);
            _signature.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void DrawBottle(float progress)
        {
            var rect = _signature.contentRect;
            if (rect.width <= 0f) return;
            _signature.style.opacity = 1f - Mathf.SmoothStep(0.8f, 1f, progress);
            var inFlight = progress < BottleFlight;
            _bottle.style.display = inFlight ? DisplayStyle.Flex : DisplayStyle.None;
            if (inFlight)
            {
                var flight = progress / BottleFlight;
                var position = BottlePosition(rect, flight) - Vector2.one * (BottleSize * 0.5f);
                _bottle.style.left = position.x;
                _bottle.style.top = position.y;
                _bottle.style.rotate = new Rotate(new Angle(flight * 600f - 20f, AngleUnit.Degree));
            }
            _signature.MarkDirtyRepaint();
        }

        // glass clip has a fire sound, need cut
        private void TrimSignatureAudio(float age)
        {
            var limit = _profile.signatureClipSeconds;
            if (!_signatureAudio || limit <= 0f || age < 0f || !_signatureAudio.isPlaying) return;
            const float fade = 0.12f;
            _signatureAudio.volume = _profile.signatureVolume * (1f - Fraction(age - (limit - fade), fade));
            if (age >= limit) _signatureAudio.Stop();
        }

        private AudioSource AddSource()
        {
            var source = _documentObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = 40;
            source.outputAudioMixerGroup = _tuning.output;
            return source;
        }

        private void StartWhoosh(float panTime)
        {
            var clip = _tuning.panSwish;
            if (!clip || panTime <= 0f || SoundCue.IsChangingScene) return;
            var peak = Mathf.Clamp(_tuning.swishPeakSeconds, 0.001f, clip.length);
            var pitch = Mathf.Clamp(Mathf.Min(_tuning.swishLeadSeconds, peak) / panTime, 0.25f, 3f);
            _whoosh.clip = clip;
            _whoosh.timeSamples = Mathf.RoundToInt(Mathf.Max(0f, peak - pitch * panTime) * clip.frequency);
            _whoosh.pitch = pitch;
            _whoosh.volume = _tuning.swishVolume;
            _whoosh.Play();
        }

        private void StartStab(float offset)
        {
            var clip = _tuning.titleStab;
            if (!clip || SoundCue.IsChangingScene) return;
            _impact.clip = clip;
            _impact.timeSamples = Mathf.Min(clip.samples - 1, Mathf.RoundToInt(offset * clip.frequency));
            _impact.volume = _tuning.stabVolume;
            _impact.Play();
        }

        // ribbon widths each ribbon travels to clear the screen on the way out
        private const float RibbonExitTravel = 0.95f;
        // ribbon width in screen widths, matching the USS; used until the first layout
        private const float RibbonScreenWidths = 1.8f;
        // screen widths the title travels to clear the screen on the way out
        private const float TitleExitTravel = 1.05f;

        private void Draw(float pan, float sinceImpact, float settle, float cardExit)
        {
            var sweep = OutCubic(Mathf.InverseLerp(_profile.ribbonDelay, _profile.ribbonArrival, pan));
            // each ribbon keeps creeping the way it came in, then accelerates off the far side.
            // entry and exit are in ribbon widths so they always clear the screen; the drift is in screen widths.
            var drift = _tuning.ribbonDrift * settle;
            var fly = cardExit * cardExit;
            var direction = _profile.sweepFromRight ? -1f : 1f;
            Slide(_upper, direction * (-1.05f * (1f - sweep) + fly * RibbonExitTravel), direction * drift);
            Slide(_face, direction * (1.01f * (1f - sweep) - fly * RibbonExitTravel), -direction * drift);
            Slide(_lower, direction * (-1.19f * (1f - sweep) + fly * RibbonExitTravel), direction * drift * 1.3f);
            // fade only the last quarter of the fly off
            _root.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, cardExit));
            var visible = sinceImpact >= 0f;
            _title.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
            // the flash holds at full through the hit stop, then decays
            _hitFlash.style.opacity = visible ? 0.55f * Mathf.Pow(1f - Fraction(settle, 0.2f), 2f) : 0f;
            if (!visible) return;

            var t = Fraction(settle, _profile.titleSettleSeconds);
            // title slams down from big once the hit stop releases
            var scale = Mathf.Lerp(_profile.titlePeakScale, 1f, OutCubic(t));
            _title.style.scale = new Scale(new Vector3(scale, scale, 1f));
            var titleOffset = _profile.titleEntryOffset * (1f - OutCubic(t));
            var screenWidth = _root.resolvedStyle.width;
            if (float.IsNaN(screenWidth) || screenWidth <= 0f) screenWidth = 1920f;
            var travel = _tuning.titleDrift * settle + fly * TitleExitTravel * screenWidth;
            _title.style.translate = new Translate(titleOffset.x + direction * travel, titleOffset.y);
            _overprint.style.translate = new Translate(direction * Mathf.Lerp(18f, 6f, t), Mathf.Lerp(12f, 5f, t));
            _numberInk.style.opacity = Mathf.Lerp(0.46f, 0.20f, t);
        }

        private void Slide(VisualElement ribbon, float widths, float screens)
        {
            var ribbonWidth = ribbon.resolvedStyle.width;
            var screenWidth = _root.resolvedStyle.width;
            var perScreen = ribbonWidth > 0f && screenWidth > 0f ? screenWidth / ribbonWidth : 1f / RibbonScreenWidths;
            ribbon.style.translate = new Translate(Length.Percent((widths + screens * perScreen) * 100f), 0f);
        }

        private static float Fraction(float time, float duration) => duration > 0f ? Mathf.Clamp01(time / duration) : 1f;

        private static float OutCubic(float t)
        {
            var inverse = 1f - t;
            return 1f - inverse * inverse * inverse;
        }

        internal void Stop()
        {
            if (!_playing) return;
            _playing = false;
            if (_camera)
            {
                _camera.transform.position = _returnPosition;
                _camera.orthographicSize = _returnSize;
            }
            if (_playerHud != null) _playerHud.style.visibility = _hudVisibility;
            if (_music) _music.SetEncounterRevealGain(1f);
            if (_documentObject)
            {
                _documentObject.SetActive(false);
                Object.Destroy(_documentObject);
            }
        }
    }
}
