using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace SpaceCoopPrototype.Network
{
    /// <summary>
    /// Manages Unity Gaming Services (UGS) Relay sessions and local Netcode fallback,
    /// along with a lightweight prototype HUD for hosting, joining, and tracking mission state.
    /// </summary>
    public class MultiplayerSessionManager : MonoBehaviour
    {
        public static MultiplayerSessionManager Instance { get; private set; }

        [Header("Scene Mode")]
        [SerializeField] private bool is2DMode;

        public ISession CurrentSession { get; private set; }
        public string JoinCode { get; private set; } = "";
        public string StatusMessage { get; private set; } = "Ready";
        public string MissionStatus { get; set; } = "Reach the SpaceStation together!";

        private string _joinCodeInput = "";
        private bool _ugsInitialized;
        private bool _isBusy;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private async void Start()
        {
            await InitializeUgsAsync();
        }

        private async Task InitializeUgsAsync()
        {
            if (_ugsInitialized) return;

            try
            {
                StatusMessage = "Initializing UGS...";
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                _ugsInitialized = true;
                StatusMessage = $"UGS Ready ({AuthenticationService.Instance.PlayerId[..Mathf.Min(6, AuthenticationService.Instance.PlayerId.Length)]})";
            }
            catch (Exception e)
            {
                StatusMessage = $"UGS Init Failed (Local mode still works): {e.Message}";
                Debug.LogWarning($"[MultiplayerSessionManager] UGS Init Failed: {e.Message}");
            }
        }

        public async void CreateUgsSession()
        {
            if (_isBusy) return;
            _isBusy = true;

            try
            {
                if (!_ugsInitialized) await InitializeUgsAsync();
                if (!_ugsInitialized)
                {
                    StatusMessage = "UGS unavailable. Use Local Host instead.";
                    return;
                }

                StatusMessage = "Creating UGS Relay Session...";
                var options = new SessionOptions
                {
                    Name = is2DMode ? "SpaceCoop_2D" : "SpaceCoop_3D",
                    MaxPlayers = 2,
                    IsPrivate = false
                }.WithRelayNetwork();

                IHostSession hostSession = await MultiplayerService.Instance.CreateSessionAsync(options);
                CurrentSession = hostSession;
                JoinCode = hostSession.Code;
                StatusMessage = $"UGS Host Active | Code: {JoinCode}";
            }
            catch (Exception e)
            {
                StatusMessage = $"UGS Host Error: {e.Message}";
                Debug.LogError($"[MultiplayerSessionManager] CreateUgsSession failed: {e}");
            }
            finally
            {
                _isBusy = false;
            }
        }

        public async void JoinUgsSessionByCode(string code)
        {
            if (_isBusy || string.IsNullOrWhiteSpace(code)) return;
            _isBusy = true;

            try
            {
                if (!_ugsInitialized) await InitializeUgsAsync();
                if (!_ugsInitialized)
                {
                    StatusMessage = "UGS unavailable. Use Local Join instead.";
                    return;
                }

                StatusMessage = $"Joining '{code.Trim()}'...";
                CurrentSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                JoinCode = code.Trim().ToUpperInvariant();
                StatusMessage = $"Joined UGS Session: {JoinCode}";
            }
            catch (Exception e)
            {
                StatusMessage = $"UGS Join Error: {e.Message}";
                Debug.LogError($"[MultiplayerSessionManager] JoinUgsSession failed: {e}");
            }
            finally
            {
                _isBusy = false;
            }
        }

        public void StartLocalHost()
        {
            if (NetworkManager.Singleton == null) return;
            if (NetworkManager.Singleton.StartHost())
            {
                JoinCode = "LOCAL";
                StatusMessage = "Local Host Active (127.0.0.1)";
            }
            else
            {
                StatusMessage = "Failed to start Local Host";
            }
        }

        public void StartLocalClient()
        {
            if (NetworkManager.Singleton == null) return;
            if (NetworkManager.Singleton.StartClient())
            {
                StatusMessage = "Connecting to Local Host...";
            }
            else
            {
                StatusMessage = "Failed to start Local Client";
            }
        }

        public async void LeaveSession()
        {
            if (CurrentSession != null)
            {
                try
                {
                    await CurrentSession.LeaveAsync();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[MultiplayerSessionManager] LeaveAsync warning: {e.Message}");
                }
                CurrentSession = null;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }

            JoinCode = "";
            MissionStatus = "Reach the SpaceStation together!";
            StatusMessage = "Disconnected";
        }

        private void OnGUI()
        {
            bool isConnected = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

            GUILayout.BeginArea(new Rect(14, 14, 340, 320), GUI.skin.box);
            GUILayout.Label($"<b>Space Co-op Prototype ({(is2DMode ? "2D" : "3D")})</b>");
            GUILayout.Label($"Status: {StatusMessage}");

            if (!isConnected)
            {
                GUI.enabled = !_isBusy;
                if (GUILayout.Button("UGS Host (Relay)"))
                {
                    CreateUgsSession();
                }

                GUILayout.BeginHorizontal();
                _joinCodeInput = GUILayout.TextField(_joinCodeInput, 12, GUILayout.Width(160));
                if (GUILayout.Button("UGS Join"))
                {
                    JoinUgsSessionByCode(_joinCodeInput);
                }
                GUILayout.EndHorizontal();

                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Local Host"))
                {
                    StartLocalHost();
                }
                if (GUILayout.Button("Local Join"))
                {
                    StartLocalClient();
                }
                GUILayout.EndHorizontal();
                GUI.enabled = true;
            }
            else
            {
                if (!string.IsNullOrEmpty(JoinCode) && JoinCode != "LOCAL")
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"<b>Join Code: {JoinCode}</b>");
                    if (GUILayout.Button("Copy", GUILayout.Width(60)))
                    {
                        GUIUtility.systemCopyBuffer = JoinCode;
                    }
                    GUILayout.EndHorizontal();
                }

                GUILayout.Label($"Mission: {MissionStatus}");

                var localPlayer = Player.SpacePlayerBase.LocalPlayer;
                if (localPlayer != null)
                {
                    GUILayout.Label($"Oxygen: {localPlayer.Oxygen.Value:F0} / 100");
                    GUILayout.Label($"Booster: {localPlayer.Booster.Value:F0} / 100");
                }

                GUILayout.Space(4);
                GUILayout.Label(is2DMode
                    ? "Controls: WASD Move | Shift Boost\n1:Help 2:Come 3:Alert | F:Tether | E:Switch | R:Reset"
                    : "Controls: WASD Move | Space/Ctrl Up/Down | RMB Look\nShift Boost | 1/2/3 Signal | F:Tether | E:Switch | R:Reset");

                if (GUILayout.Button("Disconnect"))
                {
                    LeaveSession();
                }
            }

            GUILayout.EndArea();
        }
    }
}
