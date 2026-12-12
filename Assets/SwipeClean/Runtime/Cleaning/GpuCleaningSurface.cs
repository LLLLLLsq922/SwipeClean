using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SwipeClean.Cleaning
{
    public enum SurfaceStain
    {
        Fingerprint,
        Dust
    }

    /// <summary>
    /// M1 single-layer GPU cleaning surface. Owns all render textures and only exposes a composite output.
    /// </summary>
    public sealed class GpuCleaningSurface : MonoBehaviour, IDisposable
    {
        private const int MaxStampsPerBatch = 16;
        private const int MaxCommandsPerFrame = 48;
        private const int MaxPassesPerFrame = 4;
        private const double CoverageIntervalSeconds = 0.125d;
        private const double FingerprintCoverageIntervalSeconds = 0.025d;
        private const double ConfirmationDelaySeconds = 0.04d;
        private const int MaxFingerprintReadbacksInFlight = 3;
        private const string ExplicitBrushStateKeyword = "SWIPECLEAN_EXPLICIT_BRUSH_STATE";
        private static readonly int BrushStateTextureId = Shader.PropertyToID("_BrushStateTex");

        private readonly BrushCommandQueue _commands = new BrushCommandQueue(256);
        private readonly Vector4[] _stamp0 = new Vector4[MaxStampsPerBatch];
        private readonly Vector4[] _stamp1 = new Vector4[MaxStampsPerBatch];
        private readonly List<RenderTexture> _reductionChain = new List<RenderTexture>();

        private Material _initializeMaterial;
        private Material _updateMaterial;
        private Material _compositeMaterial;
        private Material _reduceMaterial;
        private RenderTexture _stateRead;
        private RenderTexture _stateWrite;
        private RenderTexture _composite;
        private Texture2D _coveragePixel;
        private double _nextCoverageAt;
        private float _initialMeanMass = -1f;
        private int _pendingCoverageRequests;
        private int _coverageRequestId;
        private int _lastAppliedCoverageRequestId;
        private bool _coverageDirty;
        private bool _forceSynchronousCoverage;
        private bool _useGlesSynchronousCoverage;
        private int _generation;
        private SurfaceStain _stain;
#if SWIPECLEAN_M1_DIAGNOSTICS
        private float _diagnosticTarget;
        private bool _traceThreshold;
        private bool _injectReadbackFailure;
        private bool _diagnosticHasWiped;
        private int _probeGeneration;
        private int _probeCrossingFrame = int.MaxValue;
        private int _probeReductionFrame = -1;
        private int _probeBrushFrame = -1;
        private double _probeBrushStartedAt;

        public void ConfigureDiagnostics(float target, bool traceThreshold, bool injectReadbackFailure)
        {
            _diagnosticTarget = target;
            _traceThreshold = traceThreshold;
            _injectReadbackFailure = injectReadbackFailure;
        }
#endif

        public RenderTexture OutputTexture => _composite;
        public float Cleanliness01 { get; private set; }
        public bool IsInitialized { get; private set; }
        public bool IsCoverageReady => _initialMeanMass > 0f;
        public int PendingCommandCount => _commands.Count;
        public int DroppedCommandCount { get; private set; }
        public int PeakQueueDepth { get; private set; }
        public bool UsesSynchronousCoverage =>
            _useGlesSynchronousCoverage || _forceSynchronousCoverage || !SystemInfo.supportsAsyncGPUReadback;
        public double LastReadbackMilliseconds { get; private set; } = -1d;
        public double LastInputToSubmitMilliseconds { get; private set; } = -1d;
        public double LastCoverageRequestTimeSeconds { get; private set; } = -1d;

        public event Action<float> CoverageSampled;

        public bool Initialize(int resolution = 512, SurfaceStain stain = SurfaceStain.Fingerprint)
        {
            DisposeResources();
            resolution = Mathf.Clamp(Mathf.ClosestPowerOfTwo(resolution), 128, 1024);

            var initializeShader = Shader.Find("Hidden/SwipeClean/StainInitialize");
            var updateShader = Shader.Find("Hidden/SwipeClean/StainUpdate");
            var compositeShader = Shader.Find("Hidden/SwipeClean/SurfaceComposite");
            var reduceShader = Shader.Find("Hidden/SwipeClean/CoverageReduce");
            if (initializeShader == null || updateShader == null || compositeShader == null || reduceShader == null)
            {
                Debug.LogError("[SwipeClean] Required cleaning shaders are unavailable in this player build. " +
                               "Run SwipeClean > Project > Configure Project and rebuild the application.");
                return false;
            }

            _initializeMaterial = new Material(initializeShader) { hideFlags = HideFlags.HideAndDontSave };
            _updateMaterial = new Material(updateShader) { hideFlags = HideFlags.HideAndDontSave };
            _compositeMaterial = new Material(compositeShader) { hideFlags = HideFlags.HideAndDontSave };
            _reduceMaterial = new Material(reduceShader) { hideFlags = HideFlags.HideAndDontSave };
            _stain = stain;
            _useGlesSynchronousCoverage = SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3;
            if (_useGlesSynchronousCoverage)
                _updateMaterial.EnableKeyword(ExplicitBrushStateKeyword);
            _initializeMaterial.SetInt("_StainKind", (int)stain);
            _compositeMaterial.SetInt("_StainKind", (int)stain);

            _stateRead = CreateRenderTexture(resolution, resolution, "SwipeClean State A");
            _stateWrite = CreateRenderTexture(resolution, resolution, "SwipeClean State B");
            _composite = CreateRenderTexture(resolution, resolution, "SwipeClean Composite");
            CreateReductionChain(resolution);

            Graphics.Blit(null, _stateRead, _initializeMaterial);
            Graphics.Blit(_stateRead, _stateWrite);
            Graphics.Blit(_stateRead, _composite, _compositeMaterial);

            _generation++;
#if SWIPECLEAN_M1_DIAGNOSTICS
            _probeGeneration++;
            _probeCrossingFrame = int.MaxValue;
            _probeReductionFrame = -1;
            _probeBrushFrame = -1;
            _diagnosticHasWiped = false;
#endif
            _nextCoverageAt = 0d;
            _initialMeanMass = -1f;
            _forceSynchronousCoverage = false;
            Cleanliness01 = 0f;
            DroppedCommandCount = PeakQueueDepth = 0;
            LastReadbackMilliseconds = LastInputToSubmitMilliseconds = -1d;
            IsInitialized = true;
            RequestCoverage();
            return true;
        }

        public bool Enqueue(in BrushCommand command, double inputReceivedAt = -1d)
        {
            if (!IsInitialized || command.LayerIndex != 0 ||
                (command.Operation != BrushOperation.Clean &&
                 !(command.Operation == BrushOperation.Push && _stain == SurfaceStain.Dust &&
                   command.DirectionUv.sqrMagnitude > 0f && command.DeltaTime > 0f && command.StrengthPerSecond > 0f)))
            {
                return false;
            }

            if (!_commands.TryEnqueue(command, inputReceivedAt))
            {
                DroppedCommandCount++;
                return false;
            }

            PeakQueueDepth = Mathf.Max(PeakQueueDepth, _commands.Count);
            return true;
        }

        public void CancelQueuedStrokes() => _commands.Clear();

        public void RequestConfirmation()
        {
            var delay = _stain == SurfaceStain.Fingerprint ? 0d : ConfirmationDelaySeconds;
            _nextCoverageAt = Math.Min(_nextCoverageAt, Time.realtimeSinceStartupAsDouble + delay);
        }

        private void OnDisable()
        {
            CancelQueuedStrokes();
            if (IsCoverageReady)
            {
                // An in-flight sample from before the pause must not count toward completion after resume.
                _generation++;
                _pendingCoverageRequests = 0;
                _nextCoverageAt = 0d;
            }
        }

        private void Update()
        {
            if (!IsInitialized)
            {
                return;
            }

            if (IsCoverageReady)
            {
                FlushCommands();
            }
            var now = Time.realtimeSinceStartupAsDouble;
            var sampleGlesChange = _useGlesSynchronousCoverage && _coverageDirty;
            var sampleFreshFingerprint = _coverageDirty && _stain == SurfaceStain.Fingerprint && !UsesSynchronousCoverage &&
                                         now >= LastCoverageRequestTimeSeconds + FingerprintCoverageIntervalSeconds;
            if (sampleGlesChange || sampleFreshFingerprint || now >= _nextCoverageAt)
            {
                RequestCoverage(sampleFreshFingerprint);
            }
        }

        private void FlushCommands()
        {
#if SWIPECLEAN_M1_DIAGNOSTICS
            var beforeBrush = Time.realtimeSinceStartupAsDouble;
#endif
            var processed = 0;
            var oldestInput = double.PositiveInfinity;
            for (var pass = 0; pass < MaxPassesPerFrame && processed < MaxCommandsPerFrame &&
                 _commands.TryPeek(out var first); pass++)
            {
                if (first.Operation == BrushOperation.Push)
                {
                    _commands.TryDequeue(out var push, out var pushInputTime);
                    if (pushInputTime >= 0d)
                        oldestInput = Math.Min(oldestInput, pushInputTime);
                    _updateMaterial.SetVector("_AirBrush", new Vector4(push.CenterUv.x, push.CenterUv.y,
                        push.RadiusUv, Mathf.Clamp01(push.StrengthPerSecond * push.DeltaTime)));
                    var step = push.DirectionUv * 0.060f;
                    // Snap the displacement to whole texels to preserve transported mass.
                    step = new Vector2(Mathf.Round(step.x * _stateRead.width) / _stateRead.width,
                        Mathf.Round(step.y * _stateRead.height) / _stateRead.height);
                    _updateMaterial.SetVector("_AirStep", new Vector4(step.x, step.y,
                        Mathf.Lerp(0.15f, 0.9f, push.Hardness01), 0f));
                    ApplyBrushPass(1);
                    processed++;
                    continue;
                }

                var batchCount = 0;
                while (batchCount < MaxStampsPerBatch && processed < MaxCommandsPerFrame &&
                       _commands.TryPeek(out var next) && next.Operation == BrushOperation.Clean &&
                       _commands.TryDequeue(out var command, out var inputTime))
                {
                    if (inputTime >= 0d)
                        oldestInput = Math.Min(oldestInput, inputTime);
                    _stamp0[batchCount] = new Vector4(command.CenterUv.x, command.CenterUv.y,
                        command.RadiusUv, command.Hardness01);
                    _stamp1[batchCount] = new Vector4(command.DirectionUv.x, command.DirectionUv.y,
                        command.StrengthPerSecond, command.DeltaTime);
                    batchCount++;
                    processed++;
                }

                _updateMaterial.SetInt("_StampCount", batchCount);
                _updateMaterial.SetVectorArray("_Stamp0", _stamp0);
                _updateMaterial.SetVectorArray("_Stamp1", _stamp1);
                ApplyBrushPass(0);
            }

            if (processed > 0)
            {
                Graphics.Blit(_stateRead, _composite, _compositeMaterial);
                _coverageDirty = true;
#if SWIPECLEAN_M1_DIAGNOSTICS
                _diagnosticHasWiped = true;
                if (_useGlesSynchronousCoverage)
                {
                    _probeBrushFrame = Time.frameCount;
                    _probeBrushStartedAt = beforeBrush;
                }
                else
                {
                    SampleThresholdProbe(beforeBrush);
                }
#endif
                if (!double.IsPositiveInfinity(oldestInput))
                {
                    LastInputToSubmitMilliseconds = (Time.realtimeSinceStartupAsDouble - oldestInput) * 1000d;
                }
            }
        }

        private void ApplyBrushPass(int pass)
        {
            if (_useGlesSynchronousCoverage)
            {
                if (!DrawGlesBrushPass(pass))
                    return;
            }
            else
            {
                Graphics.Blit(_stateRead, _stateWrite, _updateMaterial, pass);
            }

            (_stateRead, _stateWrite) = (_stateWrite, _stateRead);
        }

        private bool DrawGlesBrushPass(int pass)
        {
            var previousTarget = RenderTexture.active;
            var previousSrgb = GL.sRGBWrite;
            GL.PushMatrix();
            try
            {
                RenderTexture.active = _stateWrite;
                GL.sRGBWrite = false;
                GL.LoadOrtho();
                _updateMaterial.SetTexture(BrushStateTextureId, _stateRead);
                if (!_updateMaterial.SetPass(pass))
                {
                    Debug.LogError("[SwipeClean] OpenGLES3 could not bind the cleaning brush pass.");
                    return false;
                }

                GL.Begin(GL.TRIANGLE_STRIP);
                GL.TexCoord2(0f, 0f);
                GL.Vertex3(0f, 0f, 0f);
                GL.TexCoord2(1f, 0f);
                GL.Vertex3(1f, 0f, 0f);
                GL.TexCoord2(0f, 1f);
                GL.Vertex3(0f, 1f, 0f);
                GL.TexCoord2(1f, 1f);
                GL.Vertex3(1f, 1f, 0f);
                GL.End();
                return true;
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previousTarget;
                GL.sRGBWrite = previousSrgb;
            }
        }

        private void RequestCoverage(bool sampleFreshFingerprint = false)
        {
            // Keep fresh snapshots moving during a wipe, even while earlier snapshots are returning.
            var pendingLimit = sampleFreshFingerprint && !UsesSynchronousCoverage ? MaxFingerprintReadbacksInFlight : 1;
            if (_pendingCoverageRequests >= pendingLimit || _reductionChain.Count == 0)
            {
                return;
            }

            var requestedAt = Time.realtimeSinceStartupAsDouble;
            _nextCoverageAt = requestedAt + CoverageIntervalSeconds;
            LastCoverageRequestTimeSeconds = requestedAt;
            _coverageDirty = false;
#if SWIPECLEAN_M1_DIAGNOSTICS
            if (_probeReductionFrame != Time.frameCount)
#endif
                ReduceCoverage();

            if (!UsesSynchronousCoverage)
            {
                _pendingCoverageRequests++;
                var requestGeneration = _generation;
                var requestId = ++_coverageRequestId;
#if SWIPECLEAN_M1_DIAGNOSTICS
                var injectFailure = _injectReadbackFailure && _diagnosticHasWiped;
                AsyncGPUReadback.Request(_reductionChain[^1], 0, TextureFormat.RGBA32,
                    request => OnCoverageReadback(request, requestGeneration, requestId, requestedAt, injectFailure));
#else
                AsyncGPUReadback.Request(_reductionChain[^1], 0, TextureFormat.RGBA32,
                    request => OnCoverageReadback(request, requestGeneration, requestId, requestedAt));
#endif
            }
            else
            {
                ReadCoverageSynchronously(requestedAt);
            }
        }

        private void ReduceCoverage()
        {
            Texture source = _stateRead;
            for (var i = 0; i < _reductionChain.Count; i++)
            {
                _reduceMaterial.SetInt("_InputIsPacked", i == 0 ? 0 : 1);
                Graphics.Blit(source, _reductionChain[i], _reduceMaterial);
                source = _reductionChain[i];
            }
        }

#if SWIPECLEAN_M1_DIAGNOSTICS
        private void SampleThresholdProbe(double beforeBrush)
        {
            if (!_traceThreshold || !SystemInfo.supportsAsyncGPUReadback || _probeCrossingFrame != int.MaxValue)
                return;

            var frame = Time.frameCount;
            var generation = _probeGeneration;
            var initialMass = _initialMeanMass;
            ReduceCoverage();
            _probeReductionFrame = frame;
            AsyncGPUReadback.Request(_reductionChain[^1], 0, TextureFormat.RGBA32, request =>
            {
                if (!IsInitialized || generation != _probeGeneration || request.hasError)
                    return;

                var data = request.GetData<byte>();
                if (data.Length < 2)
                    return;

                RecordThresholdProbe(frame, beforeBrush, initialMass, DecodeMass(data[0], data[1]));
            });
        }

        private void RecordThresholdProbe(int frame, double beforeBrush, float initialMass, float currentMass)
        {
            if (frame >= _probeCrossingFrame)
                return;

            var score = Mathf.Clamp01(1f - currentMass / initialMass);
            if (score >= _diagnosticTarget)
            {
                _probeCrossingFrame = frame;
                Debug.Log(FormattableString.Invariant(
                    $"[SwipeClean M1 QA] crossing stain={_stain} frame={frame} beforeBrush={beforeBrush:F6} score={score:F5}"));
            }
            else if (score >= _diagnosticTarget - 0.025f)
            {
                Debug.Log(FormattableString.Invariant(
                    $"[SwipeClean M1 QA] below stain={_stain} frame={frame} score={score:F5}"));
            }
        }
#endif

        private void OnCoverageReadback(AsyncGPUReadbackRequest request, int requestGeneration, int requestId, double requestedAt,
            bool injectFailure = false)
        {
            if (!IsInitialized || requestGeneration != _generation)
            {
                return;
            }

            _pendingCoverageRequests--;
            if (requestId <= _lastAppliedCoverageRequestId)
                return;

            if (request.hasError || injectFailure)
            {
#if SWIPECLEAN_M1_DIAGNOSTICS
                if (injectFailure)
                    Debug.Log($"[SwipeClean M1 QA] injected async failure frame={Time.frameCount} stain={_stain}");
#endif
                _forceSynchronousCoverage = true;
                _generation++;
                _pendingCoverageRequests = 0;
                Debug.LogWarning("[SwipeClean] Async GPU coverage readback failed; using synchronous mobile fallback.");
                ReduceCoverage();
                _coverageDirty = false;
                ReadCoverageSynchronously(requestedAt);
                return;
            }

            var data = request.GetData<byte>();
            if (data.Length >= 2)
            {
                _lastAppliedCoverageRequestId = requestId;
                LastReadbackMilliseconds = (Time.realtimeSinceStartupAsDouble - requestedAt) * 1000d;
                ApplyMeanMass(DecodeMass(data[0], data[1]));
            }
        }

        private void ReadCoverageSynchronously(double requestedAt)
        {
            var mass = ReadCoverageMassSynchronously();
#if SWIPECLEAN_M1_DIAGNOSTICS
            if (_traceThreshold && _useGlesSynchronousCoverage && _probeBrushFrame == Time.frameCount)
                RecordThresholdProbe(_probeBrushFrame, _probeBrushStartedAt, _initialMeanMass, mass);
#endif
            LastReadbackMilliseconds = (Time.realtimeSinceStartupAsDouble - requestedAt) * 1000d;
            ApplyMeanMass(mass);
#if SWIPECLEAN_M1_DIAGNOSTICS
            if (_injectReadbackFailure)
            {
                Debug.Log(FormattableString.Invariant(
                    $"[SwipeClean M1 QA] sync stain={_stain} frame={Time.frameCount} score={Cleanliness01:F5} readbackMs={LastReadbackMilliseconds:F2}"));
            }
#endif
        }

        private float ReadCoverageMassSynchronously()
        {
            if (_coveragePixel == null)
            {
                _coveragePixel = new Texture2D(1, 1, TextureFormat.RGBA32, false, true)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = _reductionChain[^1];
                _coveragePixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                var packed = _coveragePixel.GetRawTextureData<byte>();
                return DecodeMass(packed[0], packed[1]);
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private static float DecodeMass(byte highByte, byte lowByte) =>
            (highByte * 256 + lowByte) / 65535f;

        public Vector2 FindDensestRegion()
        {
            var tileMass = _reductionChain.Find(texture => texture.width == 4);
            if (tileMass == null)
            {
                return Vector2.one * 0.5f;
            }

            var previous = RenderTexture.active;
            var pixels = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
            try
            {
                RenderTexture.active = tileMass;
                pixels.ReadPixels(new Rect(0, 0, 4, 4), 0, 0, false);
                var bytes = pixels.GetRawTextureData<byte>();
                var strongestTile = 0;
                var strongestMass = -1f;
                for (var tile = 0; tile < 16; tile++)
                {
                    var mass = DecodeMass(bytes[tile * 4], bytes[tile * 4 + 1]);
                    if (mass > strongestMass)
                    {
                        strongestMass = mass;
                        strongestTile = tile;
                    }
                }
                return new Vector2((strongestTile % 4 + 0.5f) / 4f, (strongestTile / 4 + 0.5f) / 4f);
            }
            finally
            {
                RenderTexture.active = previous;
                DestroyOwned(pixels);
            }
        }

        private void ApplyMeanMass(float currentMeanMass)
        {
            if (_initialMeanMass < 0f)
            {
                _initialMeanMass = Mathf.Max(currentMeanMass, 0.000001f);
                return;
            }

            Cleanliness01 = Mathf.Clamp01(1f - currentMeanMass / _initialMeanMass);
            CoverageSampled?.Invoke(Cleanliness01);
        }

        private void CreateReductionChain(int resolution)
        {
            var size = Mathf.Max(1, resolution / 2);
            while (true)
            {
                _reductionChain.Add(CreateRenderTexture(size, size, $"SwipeClean Coverage {size}", FilterMode.Point));
                if (size == 1)
                {
                    break;
                }

                size = Mathf.Max(1, size / 2);
            }
        }

        private static RenderTexture CreateRenderTexture(int width, int height, string textureName,
            FilterMode filterMode = FilterMode.Bilinear)
        {
            var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear)
            {
                name = textureName,
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            return texture;
        }

        public void Dispose()
        {
#if SWIPECLEAN_M1_DIAGNOSTICS
            _probeGeneration++;
#endif
            DisposeResources();
            IsInitialized = false;
            _generation++;
        }

        private void OnDestroy() => Dispose();

        private void DisposeResources()
        {
            CancelQueuedStrokes();
            ReleaseRenderTexture(ref _stateRead);
            ReleaseRenderTexture(ref _stateWrite);
            ReleaseRenderTexture(ref _composite);
            DestroyOwned(_coveragePixel);
            _coveragePixel = null;
            for (var i = 0; i < _reductionChain.Count; i++)
            {
                var texture = _reductionChain[i];
                ReleaseRenderTexture(ref texture);
            }

            _reductionChain.Clear();
            DestroyOwned(_initializeMaterial);
            DestroyOwned(_updateMaterial);
            DestroyOwned(_compositeMaterial);
            DestroyOwned(_reduceMaterial);
            _initializeMaterial = null;
            _updateMaterial = null;
            _compositeMaterial = null;
            _reduceMaterial = null;
            _pendingCoverageRequests = 0;
            _coverageRequestId = _lastAppliedCoverageRequestId = 0;
            _coverageDirty = false;
            _forceSynchronousCoverage = false;
        }

        private static void ReleaseRenderTexture(ref RenderTexture texture)
        {
            if (texture == null)
            {
                return;
            }

            if (RenderTexture.active == texture)
            {
                RenderTexture.active = null;
            }

            texture.Release();
            DestroyOwned(texture);
            texture = null;
        }

        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (value == null)
            {
                return;
            }

            if (UnityEngine.Application.isPlaying)
            {
                UnityEngine.Object.Destroy(value);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }
    }
}
