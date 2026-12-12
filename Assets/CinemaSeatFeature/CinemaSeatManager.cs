using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;

namespace CinemaSeatFeature
{
    [DisallowMultipleComponent]
    public sealed class CinemaSeatManager : MonoBehaviour
    {
        public Transform basicCinema, imaxCinema, basicScreen, imaxScreen;
        public XROrigin xrOrigin;
        [Range(0.95f, 1.35f)] public float eyeHeight = 1.15f;
        public float forwardOffset = 0.10f;
        public bool disableFreeLocomotion = true;
        public bool disableOldCinemaCameras = true;
        public bool CurrentIsIMAX { get; private set; }
        public string CurrentSeatName { get; private set; } = "";
        public event Action<bool, string> SeatChanged;
        public Camera HeadCamera => xrOrigin != null ? xrOrigin.Camera : null;
        private readonly List<Transform>[,] rows = new List<Transform>[2,16];
        private readonly List<GameObject> temporarilyDisabled = new List<GameObject>();
        private Transform currentSeat;
        private readonly List<CharacterController> disabledControllers = new List<CharacterController>();
        public int RowCount(bool imax) => imax ? 16 : 10;
        public bool IsWheelchair(Transform seat) => seat.name.EndsWith(" Wheelchair", StringComparison.Ordinal);
        public string SeatName(Transform seat) => seat.name.Split(' ')[0];
        public int SeatNumber(Transform seat) => int.TryParse(SeatName(seat).Substring(1), out int number) ? number : 0;
        public Vector3 ScreenCenter(bool imax)
        {
            Transform screen = Screen(imax);
            var renderer = screen.GetComponent<Renderer>();
            return renderer != null ? renderer.bounds.center : screen.position;
        }
        public Transform Cinema(bool imax) => imax ? imaxCinema : basicCinema;
        public Transform Screen(bool imax) => imax ? imaxScreen : basicScreen;

        public bool Configure()
        {
            if (basicCinema == null || imaxCinema == null || basicScreen == null || imaxScreen == null || HeadCamera == null)
            {
                Debug.LogError("Cinema Seat: missing cinema, screen or XR Origin reference.", this);
                return false;
            }
            int basic = 0, imax = 0, wheelchairs = 0;
            for (int i = 0; i < 2; i++)
            {
                bool imaxFlag = i == 1;
                Transform chair = Cinema(imaxFlag).Find(imaxFlag ? "Yongsan Seats" : "Standard Seats");
                for (int r = 0; r < RowCount(imaxFlag); r++)
                {
                    var list = new List<Transform>();
                    rows[i,r] = list;
                    char rowLetter = (char)('A' + r);
                    Transform row = chair != null ? chair.Find("Row " + rowLetter) : null;
                    if (row == null || !row.gameObject.activeInHierarchy) continue;
                    var numbers = new HashSet<int>();
                    foreach (Transform seat in row)
                    {
                        if (!seat.gameObject.activeInHierarchy) continue;
                        string id = SeatName(seat);
                        if (id.Length < 2 || id[0] != rowLetter || !int.TryParse(id.Substring(1), out int n) || n <= 0) continue;
                        if (!numbers.Add(n))
                        {
                            Debug.LogWarning($"Cinema Seat: duplicate seat {id} in {Cinema(imaxFlag).name}", this);
                            continue;
                        }
                        list.Add(seat);
                        if (imaxFlag && IsWheelchair(seat)) wheelchairs++;
                    }
                    list.Sort((a,b) => SeatX(imaxFlag,a).CompareTo(SeatX(imaxFlag,b)));
                    if (imaxFlag) imax += list.Count; else basic += list.Count;
                }
            }
            Debug.Log($"Cinema Seat: Basic {basic}, IMAX {imax} (wheelchair {wheelchairs}) seats found.", this);
            if (basic != 240 || imax != 624 || wheelchairs != 6)
                Debug.LogWarning("Cinema Seat: expected Basic 240, IMAX 624 including 6 wheelchair positions. Check imported chair prefabs or updated scene layout.", this);
            return basic > 0 && imax > 0;
        }
        public IReadOnlyList<Transform> Seats(bool imax, int row) => row >= 0 && row < RowCount(imax) ? ((IReadOnlyList<Transform>)rows[imax ? 1 : 0,row] ?? Array.Empty<Transform>()) : Array.Empty<Transform>();
        public float SeatX(bool imax, Transform seat) => Cinema(imax).InverseTransformPoint(seat.position).x;
        public void PrepareRig()
        {
            if (disableFreeLocomotion)
            {
                foreach (Transform t in xrOrigin.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Locomotion") DisableTemporarily(t.gameObject);
                foreach (var controller in xrOrigin.GetComponentsInChildren<CharacterController>(true))
                {
                    if (!controller.enabled) continue;
                    disabledControllers.Add(controller);
                    controller.enabled = false;
                }
            }
            if (disableOldCinemaCameras)
            {
                foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                    if ((root.name == "Main Camera" || root.name == "Main Camera (1)") && root != HeadCamera.gameObject && root.GetComponent<Camera>() != null)
                        DisableTemporarily(root);
            }
        }
        private void DisableTemporarily(GameObject target)
        {
            if (!target.activeSelf) return;
            temporarilyDisabled.Add(target);
            target.SetActive(false);
        }
        private void OnDestroy()
        {
            foreach (GameObject target in temporarilyDisabled)
                if (target != null) target.SetActive(true);
            foreach (var controller in disabledControllers)
                if (controller != null) controller.enabled = true;
        }
        public bool SelectSeat(bool imax, int row, int number)
        {
            if (row < 0 || row >= RowCount(imax) || HeadCamera == null) return false;
            Transform seat = null;
            foreach (var candidate in Seats(imax,row))
                if (SeatNumber(candidate) == number) { seat = candidate; break; }
            if (seat == null) return false;
            Vector3 center = ScreenCenter(imax);
            Vector3 front = Vector3.ProjectOnPlane(center - seat.position, Vector3.up).normalized;
            Vector3 target = seat.position + Vector3.up * eyeHeight + front * forwardOffset;
            Vector3 direction = Vector3.ProjectOnPlane(center - target, Vector3.up);
            if (direction.sqrMagnitude > 0.001f)
                xrOrigin.MatchOriginUpCameraForward(Vector3.up, direction.normalized);
            if (!xrOrigin.MoveCameraToWorldLocation(target)) return false;
            currentSeat = seat;
            CurrentIsIMAX = imax;
            CurrentSeatName = SeatName(seat);
            SeatChanged?.Invoke(imax, CurrentSeatName);
            return true;
        }
        public void ChangeEyeHeight(float delta)
        {
            float old = eyeHeight;
            eyeHeight = Mathf.Clamp(eyeHeight + delta, 0.95f, 1.35f);
            if (currentSeat != null && HeadCamera != null)
                xrOrigin.MoveCameraToWorldLocation(HeadCamera.transform.position + Vector3.up * (eyeHeight-old));
        }
        public float GetScreenDistance() => currentSeat == null || HeadCamera == null ? 0f : Vector3.Distance(HeadCamera.transform.position, ScreenCenter(CurrentIsIMAX));
    }
}
