using System.Collections.Generic;
using TimingShow.Diagnostics;
using UnityEngine;
using UnityEngine.UI;

namespace TimingShow.HUD
{
    public abstract partial class ScatterDrawerBase
    {
        private sealed class ScatterLayerGraphic : MaskableGraphic
        {
            public ScatterDrawerBase Owner;
            public int StartIndex;
            public int EndIndex;
            public bool IsOverlay;
            public int LastVertexCount;
            public float LastMeshMs;

            public void Configure(ScatterDrawerBase owner, bool overlay)
            {
                Owner = owner;
                IsOverlay = overlay;
                raycastTarget = false;
                color = Color.white;
                material = defaultMaterial;
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                if (Owner == null) return;
                Owner.PopulateLayerMesh(this, vh);
            }
        }

        private readonly List<ScatterLayerGraphic> _pointLayers = new List<ScatterLayerGraphic>();
        private ScatterLayerGraphic _overlayLayerGraphic;
        private bool _usesLayeredPoints;
        private int _layerUsedCount;
        private int _pointLayerDataSerial;
        private int _lastPointLayerSignature;
        private bool _pointLayerSignatureValid;
        private readonly System.Diagnostics.Stopwatch _layerPerfStopwatch = new System.Diagnostics.Stopwatch();

        protected override int PerfVertexCount
        {
            get
            {
                int total = base.PerfVertexCount;
                if (!_usesLayeredPoints) return total;
                for (int i = 0; i < _layerUsedCount && i < _pointLayers.Count; i++) total += _pointLayers[i].LastVertexCount;
                if (_overlayLayerGraphic != null) total += _overlayLayerGraphic.LastVertexCount;
                return total;
            }
        }

        protected override float PerfMeshMs
        {
            get
            {
                float total = base.PerfMeshMs;
                if (!_usesLayeredPoints) return total;
                for (int i = 0; i < _layerUsedCount && i < _pointLayers.Count; i++) total += _pointLayers[i].LastMeshMs;
                if (_overlayLayerGraphic != null) total += _overlayLayerGraphic.LastMeshMs;
                return total;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            InitializeRenderLayers();
        }

        private void InitializeRenderLayers()
        {
            int childCount = transform.childCount;
            Transform[] existingChildren = new Transform[childCount];
            for (int i = 0; i < childCount; i++) existingChildren[i] = transform.GetChild(i);

            _overlayLayerGraphic = CreateLayerGraphic("ScatterOverlayLayer", true);
            for (int i = 0; i < existingChildren.Length; i++) existingChildren[i].SetAsLastSibling();
        }

        private ScatterLayerGraphic CreateLayerGraphic(string name, bool overlay)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
            ScatterLayerGraphic layer = go.AddComponent<ScatterLayerGraphic>();
            layer.Configure(this, overlay);
            return layer;
        }

        private void EnsurePointLayerCount(int count)
        {
            while (_pointLayers.Count < count)
            {
                ScatterLayerGraphic layer = CreateLayerGraphic("ScatterPointLayer" + _pointLayers.Count, false);
                layer.transform.SetSiblingIndex(_overlayLayerGraphic.transform.GetSiblingIndex());
                _pointLayers.Add(layer);
            }
        }

        private int LayeredCircleSegmentsFor(int pointCount)
        {
            float scale = Mathf.Max(0.01f, Scale);
            float radius = Mathf.Max(0.5f, ScatterPointSize * scale * 0.5f);
            return CircleSegmentsFor(pointCount, radius, false, MaxMeshVertexCount - FixedVertexBudget);
        }

        private void PrepareRenderLayers(int count)
        {
            bool layered = count > MaxRenderPoints;
            _usesLayeredPoints = layered;
            _pointLayerSignatureValid = false;
            if (!layered)
            {
                _layerUsedCount = 0;
                UpdateRenderLayerVisibility(IsEnabled && ShowGraph);
                return;
            }

            int segments = LayeredCircleSegmentsFor(count);
            int capacity = Mathf.Max(1, (MaxMeshVertexCount - FixedVertexBudget) / segments);
            int layerCount = (count + capacity - 1) / capacity;
            EnsurePointLayerCount(layerCount);
            _layerUsedCount = layerCount;
            for (int i = 0; i < layerCount; i++)
            {
                ScatterLayerGraphic layer = _pointLayers[i];
                layer.StartIndex = i * capacity;
                layer.EndIndex = Mathf.Min(count, (i + 1) * capacity);
            }
            UpdateRenderLayerVisibility(IsEnabled && ShowGraph);
        }

        private void UpdateRenderLayerVisibility(bool active)
        {
            if (_overlayLayerGraphic == null) return;
            bool show = active && _usesLayeredPoints && _renderPoints.Count > MaxRenderPoints;
            for (int i = 0; i < _pointLayers.Count; i++)
            {
                bool want = show && i < _layerUsedCount;
                if (_pointLayers[i].gameObject.activeSelf != want) _pointLayers[i].gameObject.SetActive(want);
            }
            if (_overlayLayerGraphic.gameObject.activeSelf != show) _overlayLayerGraphic.gameObject.SetActive(show);
        }

        private void DrawPointLayer(VertexHelper vh, float w, float h, int startIndex, int endIndex)
        {
            if (!_usesLayeredPoints) return;
            int count = _renderPoints.Count;
            if (startIndex < 0 || startIndex >= count) return;
            if (endIndex > count) endIndex = count;
            if (startIndex >= endIndex) return;
            DrawPointRange(vh, startIndex, endIndex, w, h, LayeredCircleSegmentsFor(count), false, FindHighlightedSourceIndex());
        }

        private void PopulateLayerMesh(ScatterLayerGraphic layer, VertexHelper vh)
        {
            Rect rect = layer.rectTransform.rect;
            long mark = layer.IsOverlay ? 0L : PerfPhases.Mark();
            _layerPerfStopwatch.Restart();
            if (layer.IsOverlay) DrawLayerOverlay(vh, rect.width, rect.height);
            else DrawPointLayer(vh, rect.width, rect.height, layer.StartIndex, layer.EndIndex);
            _layerPerfStopwatch.Stop();
            layer.LastVertexCount = vh.currentVertCount;
            layer.LastMeshMs = (float)_layerPerfStopwatch.Elapsed.TotalMilliseconds;
            if (!layer.IsOverlay) PerfPhases.Record(PerfPhase.DrawPoints, PerfPhases.Since(mark));
            if (!_usesLayeredPoints || !PerfStatsRecorder.IsRecording) return;

            PerfStatsRecorder.DrawerStats ds = PerfStatsRecorder.GetDrawer(PerfName);
            ds.LastMeshMs = PerfMeshMs;
            ds.LastVertices = PerfVertexCount;
            ds.LastRenderPoints = GetDataCount();
        }

        private void DrawLayerOverlay(VertexHelper vh, float w, float h)
        {
            if (!_usesLayeredPoints || _renderPoints.Count <= MaxRenderPoints) return;
            DrawPlayerLegendSwatches(vh, w, h);
            if (ShowOutOfRangeIndicators) DrawOutOfRangeMarkers(vh, w, h);
            DrawDetailPanel(vh, Mathf.Max(0.01f, Scale));
        }

        public override void SetVerticesDirty()
        {
            base.SetVerticesDirty();
            if (_overlayLayerGraphic == null) return;
            _overlayLayerGraphic.SetVerticesDirty();
            if (!_usesLayeredPoints) return;
            int signature = ComputePointLayerSignature();
            if (_pointLayerSignatureValid && signature == _lastPointLayerSignature) return;
            _pointLayerSignatureValid = true;
            _lastPointLayerSignature = signature;
            for (int i = 0; i < _layerUsedCount && i < _pointLayers.Count; i++) _pointLayers[i].SetVerticesDirty();
        }

        private int ComputePointLayerSignature()
        {
            unchecked
            {
                int hash = _pointLayerDataSerial;
                hash = hash * 31 + _layerUsedCount;
                hash = hash * 31 + _highlightedSourceIndex;
                hash = hash * 31 + ComputeSettingsHash();
                hash = hash * 31 + _minY.GetHashCode();
                hash = hash * 31 + _maxY.GetHashCode();
                hash = hash * 31 + _viewXMin.GetHashCode();
                hash = hash * 31 + _viewXMax.GetHashCode();
                Rect rect = rectTransform.rect;
                hash = hash * 31 + rect.width.GetHashCode();
                hash = hash * 31 + rect.height.GetHashCode();
                return hash;
            }
        }
    }
}
