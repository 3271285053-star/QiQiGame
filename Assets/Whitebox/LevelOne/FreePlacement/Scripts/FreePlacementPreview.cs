using UnityEngine;

namespace QiQiGame.Whitebox
{
    /// <summary>Free layout inspection in the level-one review scene.</summary>
    [DisallowMultipleComponent]
    public sealed class FreePlacementPreview : MonoBehaviour
    {
        [SerializeField] private Camera sceneCamera;
        [SerializeField] private GameObject grid;
        [SerializeField] private Transform[] pieces = System.Array.Empty<Transform>();
        [SerializeField] private Rect playArea = Rect.MinMaxRect(-11.8f, -8.8f, 7.95f, 8.8f);

        private static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);
        private Transform dragged;
        private Vector3 pointerOffset;

        public bool GridVisible => grid && grid.activeSelf;
        public bool DragEnabled { get; set; } = true;
        public Rect PlayArea => playArea;
        public Camera SceneCamera => sceneCamera;

        public bool TryGetEmptyGround(Vector2 screenPosition, out Vector3 point)
        {
            point = default;
            if (!sceneCamera) return false;
            Ray ray = sceneCamera.ScreenPointToRay(screenPosition);
            if (!Ground.Raycast(ray, out float distance) || Pick(ray)) return false;
            point = ray.GetPoint(distance);
            return playArea.Contains(new Vector2(point.x, point.z));
        }

        public void SetGridVisible(bool visible)
        {
            if (grid) grid.SetActive(visible);
        }

        private void OnDisable()
        {
            dragged = null;
            SetGridVisible(false);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F3)) SetGridVisible(!GridVisible);
            if (!DragEnabled || !sceneCamera || !Input.GetMouseButton(0)) { dragged = null; return; }
            Ray ray = sceneCamera.ScreenPointToRay(Input.mousePosition);
            if (!Ground.Raycast(ray, out float distance)) return;
            Vector3 point = ray.GetPoint(distance);
            if (Input.GetMouseButtonDown(0))
            {
                dragged = Pick(ray);
                if (dragged) pointerOffset = dragged.position - point;
            }
            if (dragged) TryMove(dragged, point + pointerOffset);
        }

        private Transform Pick(Ray ray)
        {
            Transform hit = null;
            float closest = float.PositiveInfinity;
            foreach (var piece in pieces)
            {
                if (!piece) continue;
                foreach (var part in piece.GetComponentsInChildren<Renderer>())
                    if (part.bounds.IntersectRay(ray, out float distance) && distance < closest)
                    {
                        closest = distance;
                        hit = piece;
                    }
            }
            return hit;
        }

        public bool TryMove(Transform piece, Vector3 target)
        {
            if (!piece || pieces == null || System.Array.IndexOf(pieces, piece) < 0) return false;
            target.y = piece.position.y;
            if (!playArea.Contains(new Vector2(target.x, target.z))) return false;
            var delta = target - piece.position;
            foreach (var part in piece.GetComponentsInChildren<Renderer>())
            {
                var bounds = part.bounds;
                if (bounds.min.x + delta.x < playArea.xMin || bounds.max.x + delta.x > playArea.xMax ||
                    bounds.min.z + delta.z < playArea.yMin || bounds.max.z + delta.z > playArea.yMax)
                    return false;
            }
            piece.position = target;
            return true;
        }
    }
}
