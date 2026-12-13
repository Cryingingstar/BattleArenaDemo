using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float smoothTime = 0.12f;
    [SerializeField] private Vector2 boundsMin = new Vector2(-18.2f, -9.2f);
    [SerializeField] private Vector2 boundsMax = new Vector2(18.2f, 9.2f);

    private Camera cam;
    private Vector3 velocity;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void LateUpdate()
    {
        Vector3 desired = new Vector3(target.position.x, target.position.y, transform.position.z);
        Vector3 next = Vector3.SmoothDamp(transform.position, Clamp(desired), ref velocity, smoothTime);
        transform.position = Clamp(next);
    }

    private Vector3 Clamp(Vector3 position)
    {
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        float minX = boundsMin.x + halfWidth;
        float maxX = boundsMax.x - halfWidth;
        float minY = boundsMin.y + halfHeight;
        float maxY = boundsMax.y - halfHeight;
        position.x = minX > maxX ? (boundsMin.x + boundsMax.x) * 0.5f : Mathf.Clamp(position.x, minX, maxX);
        position.y = minY > maxY ? (boundsMin.y + boundsMax.y) * 0.5f : Mathf.Clamp(position.y, minY, maxY);
        return position;
    }

    public void SnapToTarget()
    {
        Vector3 desired = new Vector3(target.position.x, target.position.y, transform.position.z);
        transform.position = Clamp(desired);
        velocity = Vector3.zero;
    }
}
