using UnityEngine;
using UnityEngine.EventSystems;

namespace TimingShow.HUD.LogGraphWindow
{
    public partial class LogGraphWindow
    {
        private const float ScatterDoubleClickSeconds = 0.3f;
        private const float ScatterDoubleClickDistance = 6f;
        private float _lastScatterClickTime = -10f;
        private Vector2 _lastScatterClickScreen;

        public void OnPanelPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (_windowRect == null) return;
            if (_view != GraphView.Scatter) _lastScatterClickTime = -10f;

            Vector2 screen = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
            if (_ignoreNextClick)
            {
                _ignoreNextClick = false;
                return;
            }

            if (_logSearchField != null && _logSearchField.IsEditing) _logSearchField.EndEdit();

            Vector2 local;
            if (!ScreenToLocal(screen, out local)) return;

            Vector2 size = _windowRect.sizeDelta;
            bool onClose = HitCloseButton(local, size);
            bool onSettings = !onClose && HitSettingsButton(local, size);
            bool onStats = !onClose && !onSettings && HitStatsButton(local, size);
            bool onLogList = !onClose && !onSettings && !onStats && HitLogListButton(local, size);

            if (_chartMenuOpen || _playerMenuOpen || _logContextMenuOpen || _logSortMenuOpen)
            {
                _ignoreNextClick = true;
                CloseMenus();
                return;
            }

            bool onGrip = !onClose && !onSettings && !onStats && !onLogList && HitResizeGrip(local, size);
            bool onTitleBar = !onClose && !onSettings && !onStats && !onLogList && !onGrip && local.y >= size.y - HeaderHeight;
            
            if (onClose || onSettings || onStats || onLogList) return;
            if (IsPointerInsideGraphArea(screen)) return;
            if (!onGrip && !onTitleBar) return;

            _resizing = onGrip;
            _updateFallbackDrag = false;
            _dragStartScreen = screen;
            _windowAtDragStart = _windowRect.anchoredPosition;
            _sizeAtDragStart = size;
            _dragging = true;
        }

        public void OnPanelDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (_windowRect == null) return;

            Vector2 screen = eventData != null ? eventData.position : (Vector2)Input.mousePosition;
            ApplyDrag(screen);
        }

        public void OnPanelPointerUp(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            EndDrag();
            EndLogListScrollbarDrag();
        }

        public void OnPanelPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
            if (_windowRect == null) return;
        }

        public void OnPanelPointerMove(PointerEventData eventData)
        {
            if (eventData == null) return;
            RefreshButtonHover(eventData.position);
        }
        
        public void OnPointerExit(PointerEventData eventData)
        {
            OnPanelPointerExit(eventData);
        }

        internal void OnPanelPointerExit(PointerEventData eventData)
        {
            if (_panel != null)
            {
                _panel.SetHover(false);
                _panel.SetSettingsHover(false);
                _panel.SetStatsHover(false);
                _panel.SetStatsActionHover(-1);
                _panel.SetLogListChipHover(false);
                _panel.SetLogSortHover(false);
                _panel.SetLogImportHover(false);
            }

            SetLogListHover(-1);
            HideLogTooltip();
        }
        
        private void UpdateInputFallback()
        {
            if (_dialogOpen) return;

            if (_ignoreNextClick && Input.GetMouseButtonUp(0)) _ignoreNextClick = false;

            Vector2 screen = Input.mousePosition;
            if (!Application.isFocused)
            {
                if (_dragging) EndDrag();
                EndLogListScrollbarDrag();
                _pendingButton = PendingButton.None;
                _pendingStatsAction = -1;
                if (_graphPanActive)
                {
                    _graphPanActive = false;
                    if (_graphPanRunning) Trace("Unfocused");
                    _graphPanRunning = false;
                    if (_drawer != null) _drawer.EndPan();
                }
                return;
            }

            if (Input.GetMouseButtonDown(0)) EndSearchEditingOnClick(screen);

            if (_graphPanActive)
            {
                if (Input.GetMouseButton(0))
                {
                    if (_drawer != null)
                    {
                        _drawer.MovePan(screen);
                        if (!_graphPanRunning && _drawer.IsGesturePanning)
                        {
                            _graphPanRunning = true;
                            Trace("Graph pan in progress");
                        }
                    }
                }
                else
                {
                    if (_graphPanRunning) Trace("Graph gesture ended");;
                    if (_drawer != null && _drawer.IsGesturePanning) _lastScatterClickTime = -10f;
                    _graphPanRunning = false;
                    _graphPanActive = false;
                    if (_drawer != null) _drawer.EndPan();
                }
                return;
            }
            
            if (_dragging)
            {
                if (!Input.GetMouseButton(0))
                {
                    EndDrag();
                    return;
                }

                if (_windowRect == null)
                {
                    EndDrag();
                    return;
                }

                if (!_updateFallbackDrag) return;  
                ApplyDrag(screen);
                return;
            }

            if (_logListScrollbarDragging)
            {
                if (!Input.GetMouseButton(0))
                {
                    EndLogListScrollbarDrag();
                    return;
                }

                UpdateLogListScrollbarDrag(screen);
                return;
            }

            if (_windowRect == null) return;

            if (_view != GraphView.Scatter) _lastScatterClickTime = -10f;
            if (Input.GetMouseButtonDown(1) && HandleLogContextRightClick(screen)) return;

            float wheel = Input.mouseScrollDelta.y;
            if (!Mathf.Approximately(wheel, 0f) && TryScrollLogList(screen, wheel)) return;

            if (!Mathf.Approximately(wheel, 0f)
                && _view == GraphView.Scatter
                && !_chartMenuOpen && !_playerMenuOpen
                && (_settingsUI == null || !_settingsUI.IsOpen)
                && !IsPointerInsideScatterSearch(screen)
                && IsPointerInsideGraphArea(screen))
            {
                if (_drawer != null && _drawer.ZoomAt(wheel, screen))
                {
                    return;
                }
            }
            
            if (Input.GetMouseButtonUp(0) && _pendingButton != PendingButton.None)
            {
                PendingButton pending = _pendingButton;
                _pendingButton = PendingButton.None;

                Vector2 upLocal;
                if (ScreenToLocal(screen, out upLocal) && HitRect(upLocal, _windowRect.sizeDelta))
                {
                    if (pending == PendingButton.Close && HitCloseButton(upLocal, _windowRect.sizeDelta))
                    {
                        Close();
                        return;
                    }

                    if (pending == PendingButton.Settings && HitSettingsButton(upLocal, _windowRect.sizeDelta))
                    {
                        ToggleSettingsPanel();
                        return;
                    }

                    if (pending == PendingButton.Stats && HitStatsButton(upLocal, _windowRect.sizeDelta))
                    {
                        ToggleStatsPanel();
                        return;
                    }

                    if (pending == PendingButton.LogList && HitLogListButton(upLocal, _windowRect.sizeDelta))
                    {
                        ToggleLogListPanel();
                        return;
                    }

                    if (pending == PendingButton.LogSort && HitLogSortButton(upLocal, _windowRect.sizeDelta))
                    {
                        ToggleLogSortMenu();
                        return;
                    }

                    if (pending == PendingButton.LogImport && HitLogImportButton(upLocal, _windowRect.sizeDelta))
                    {
                        ImportLogFromList();
                        return;
                    }
                }
                return;
            }

            if (Input.GetMouseButtonUp(0) && _pendingStatsAction >= 0)
            {
                int pendingAction = _pendingStatsAction;
                _pendingStatsAction = -1;

                Vector2 upLocal;
                if (ScreenToLocal(screen, out upLocal) &&
                    HitStatsAction(upLocal, _windowRect.sizeDelta) == pendingAction)
                {
                    ExecuteStatsAction(pendingAction);
                    return;
                }
            }

            if (Input.GetMouseButtonUp(0) && _pendingLogRow >= 0)
            {
                int pendingRow = _pendingLogRow;
                _pendingLogRow = -1;

                Vector2 upLocal;
                int row;
                if (ScreenToLocal(screen, out upLocal) &&
                    HitLogListRows(upLocal, _windowRect.sizeDelta, out row) && row == pendingRow)
                {
                    BeginLoadLog(row);
                    return;
                }
            }

            if (!Input.GetMouseButtonDown(0)) return;

            if (_ignoreNextClick)
            {
                _ignoreNextClick = false;
                return;
            }

            if (_logContextMenuOpen)
            {
                if (IsPointerInsideLogContextMenu(screen)) return;
                _ignoreNextClick = true;
                CloseLogContextMenu();
                return;
            }

            if (_chartMenuOpen || _playerMenuOpen)
            {
                if (IsPointerInsideOpenMenu(screen) || IsPointerInsideSelectorButton(screen)) return;
                _ignoreNextClick = true;
                CloseMenus();
                return;
            }

            if (_logSortMenuOpen)
            {
                if (IsPointerInsideLogSortMenu(screen)) return;

                Vector2 menuLocal;
                if (ScreenToLocal(screen, out menuLocal) && HitLogSortButton(menuLocal, _windowRect.sizeDelta))
                {
                    _pendingButton = PendingButton.LogSort;
                    return;
                }

                _ignoreNextClick = true;
                CloseLogSortMenu();
                return;
            }

            Vector2 local;
            if (!ScreenToLocal(screen, out local)) return;

            Vector2 size = _windowRect.sizeDelta;
            if (!HitRect(local, size)) return;

            if (HitCloseButton(local, size))
            {
                _pendingButton = PendingButton.Close;
                return;
            }

            if (HitSettingsButton(local, size))
            {
                _pendingButton = PendingButton.Settings;
                return;
            }

            if (HitStatsButton(local, size))
            {
                _pendingButton = PendingButton.Stats;
                return;
            }

            if (HitLogListButton(local, size))
            {
                _pendingButton = PendingButton.LogList;
                return;
            }

            if (HitLogSortButton(local, size))
            {
                _pendingButton = PendingButton.LogSort;
                return;
            }

            if (HitLogImportButton(local, size))
            {
                _pendingButton = PendingButton.LogImport;
                return;
            }

            if (HitLogListScrollbar(local, size))
            {
                BeginLogListScrollbarDrag(local, size);
                return;
            }

            if (HitResizeGrip(local, size))
            {
                _resizing = true;
                _updateFallbackDrag = true;
                _dragStartScreen = screen;
                _windowAtDragStart = _windowRect.anchoredPosition;
                _sizeAtDragStart = size;
                _dragging = true;
                return;
            }
            
            if (_settingsUI != null && _settingsUI.IsOpen && _settingsUI.ContainsScreenPoint(screen))
            {
                return;
            }

            int logRow;
            if (HitLogListRows(local, size, out logRow))
            {
                _pendingLogRow = logRow;
                return;
            }

            int statsAction = HitStatsAction(local, size);
            if (statsAction >= 0)
            {
                _pendingStatsAction = statsAction;
                return;
            }
            
            if (!HitStatsButton(local, size) && !HitLogListButton(local, size) && local.y >= size.y - HeaderHeight)
            {
                Trace("press -> header");
                _resizing = false;
                _updateFallbackDrag = true;
                _dragStartScreen = screen;
                _windowAtDragStart = _windowRect.anchoredPosition;
                _sizeAtDragStart = size;
                _dragging = true;
                return;
            }
            
            if (_drawer != null && _view == GraphView.Scatter && IsPointerInsideGraphArea(screen)
                && !IsPointerInsideScatterSearch(screen))
            {
                if (_drawer.TryPlayerLegendClick(screen)) return;
                float elapsed = Time.unscaledTime - _lastScatterClickTime;
                bool doubleClick = elapsed >= 0f && elapsed <= ScatterDoubleClickSeconds
                    && (screen - _lastScatterClickScreen).sqrMagnitude <= ScatterDoubleClickDistance * ScatterDoubleClickDistance;
                if (doubleClick)
                {
                    _lastScatterClickTime = -10f;
                    _drawer.ResetView();
                    return;
                }
                _lastScatterClickTime = Time.unscaledTime;
                _lastScatterClickScreen = screen;
                _graphPanActive = true;
                _drawer.BeginPan(screen);
                return;
            }
            
        }


        private bool HandleLogContextRightClick(Vector2 screen)
        {
            if (_windowRect == null) return false;

            if (LogListVisible)
            {
                Vector2 local;
                int row;
                if (ScreenToLocal(screen, out local) && HitLogListRows(local, _windowRect.sizeDelta, out row))
                {
                    OpenLogContextMenu(row, local);
                    return true;
                }
            }

            if (_logContextMenuOpen)
            {
                CloseLogContextMenu();
                return true;
            }

            return false;
        }

        private bool IsPointerInsideLogContextMenu(Vector2 screenPosition)
        {
            return _logContextMenuOpen && _logContextMenu != null
                && RectTransformUtility.RectangleContainsScreenPoint(_logContextMenu.rectTransform, screenPosition, null);
        }

        private bool IsPointerInsideOpenMenu(Vector2 screenPosition)
        {
            if (_chartMenuOpen && _chartMenu != null
                && RectTransformUtility.RectangleContainsScreenPoint(_chartMenu.rectTransform, screenPosition, null))
                return true;

            if (_playerMenuOpen && _playerMenu != null
                && RectTransformUtility.RectangleContainsScreenPoint(_playerMenu.rectTransform, screenPosition, null))
                return true;

            return false;
        }

        private bool IsPointerInsideSelectorButton(Vector2 screenPosition)
        {
            if (_chartButton != null && _chartButton.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(_chartButton.rectTransform, screenPosition, null))
                return true;

            if (_playerButton != null && _playerButton.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(_playerButton.rectTransform, screenPosition, null))
                return true;

            return false;
        }

        private bool IsPointerInsideGraphArea(Vector2 screenPosition)
        {
            if (_windowRect == null) return false;

            Vector2 local;
            if (!ScreenToLocal(screenPosition, out local)) return false;

            Vector2 size = _windowRect.sizeDelta;
            Rect graph = ResolvedPlotRect();
            return local.x >= graph.xMin && local.x <= graph.xMax && local.y >= graph.yMin && local.y <= graph.yMax;
        }

        private static bool HitRect(Vector2 local, Vector2 size)
        {
            return local.x >= 0f && local.x <= size.x && local.y >= 0f && local.y <= size.y;
        }


        
    }
}
