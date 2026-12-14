using UnityEngine;

namespace ColorMatch
{
    public static class BoardCameraFitter
    {
        public static void Fit(Camera camera, Bounds boardBounds, float reservedTopPx, float reservedBottomPx,
            float paddingRatio)
        {
            if (camera == null || !camera.orthographic || boardBounds.size == Vector3.zero)
                return;

            float screenWidth = Screen.width;
            float screenHeight = Screen.height;

            var horizontalPadding = screenWidth * paddingRatio;
            var verticalPadding = screenHeight * paddingRatio * 0.5f;

            var availableHeight = Mathf.Max(1f, screenHeight - reservedTopPx - reservedBottomPx - verticalPadding * 2f);
            var availableWidth = Mathf.Max(1f, screenWidth - horizontalPadding * 2f);

            var size = Mathf.Max(
                boardBounds.size.y * screenHeight / (2f * availableHeight),
                boardBounds.size.x * screenHeight / (2f * availableWidth));

            camera.orthographicSize = size;

            var unitsPerPixel = 2f * size / screenHeight;
            var offsetY = (reservedBottomPx - reservedTopPx) * 0.5f * unitsPerPixel;

            var position = camera.transform.position;
            camera.transform.position = new Vector3(boardBounds.center.x, boardBounds.center.y - offsetY, position.z);
        }
    }
}
