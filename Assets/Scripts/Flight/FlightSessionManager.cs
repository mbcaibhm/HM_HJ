using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace SpaceCoopPrototype.Flight
{
    /// <summary>
    /// Session manager for SampleScene_flight supporting Solo Play (instant Host),
    /// 2-Player UGS Relay (Host/Join Code), and Local Host/Join.
    /// </summary>
    public class FlightSessionManager : MonoBehaviour
    {
        public static FlightSessionManager Instance { get; private set; }

        public ISession CurrentSession { get; private set; }
        public string JoinCode { get; private set; } = "";
        public string StatusMessage { get; private set; } = "Select Solo or Multiplayer";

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
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
                _ugsInitialized = true;
                StatusMessage = "UGS Ready";
            }
            catch (Exception e)
            {
                StatusMessage = $"Offline/Local Ready ({e.Message})";
            }
        }

        public void StartSoloPlay()
        {
            if (NetworkManager.Singleton == null) return;
            if (NetworkManager.Singleton.StartHost())
            {
                JoinCode = "SOLO";
                StatusMessage = "Solo Flight Active";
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
                    StatusMessage = "UGS unavailable. Use Solo or Local Host.";
                    return;
                }

                var options = new SessionOptions
                {
                    Name = "StarSparrow_Flight",
                    MaxPlayers = 2,
                    IsPrivate = false
                }.WithRelayNetwork();

                IHostSession host = await MultiplayerService.Instance.CreateSessionAsync(options);
                CurrentSession = host;
                JoinCode = host.Code;
                StatusMessage = $"UGS Host | Code: {JoinCode}";
            }
            catch (Exception e)
            {
                StatusMessage = $"UGS Host Error: {e.Message}";
            }
            finally
            {
                _isBusy = false;
            }
        }

        public async void JoinUgsSession(string code)
        {
            if (_isBusy || string.IsNullOrWhiteSpace(code)) return;
            _isBusy = true;
            try
            {
                if (!_ugsInitialized) await InitializeUgsAsync();
                if (!_ugsInitialized) return;

                CurrentSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                JoinCode = code.Trim().ToUpperInvariant();
                StatusMessage = $"Joined: {JoinCode}";
            }
            catch (Exception e)
            {
                StatusMessage = $"Join Error: {e.Message}";
            }
            finally
            {
                _isBusy = false;
            }
        }

        public void StartLocalHost()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.StartHost())
            {
                JoinCode = "LOCAL";
                StatusMessage = "Local Host Active";
            }
        }

        public void StartLocalClient()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.StartClient())
            {
                StatusMessage = "Connecting Local...";
            }
        }

        public async void LeaveSession()
        {
            if (CurrentSession != null)
            {
                try { await CurrentSession.LeaveAsync(); } catch { }
                CurrentSession = null;
            }
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                NetworkManager.Singleton.Shutdown();
            }
            JoinCode = "";
            StatusMessage = "Disconnected";
        }

        private void OnGUI()
        {
            bool isConnected = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            GUILayout.BeginArea(new Rect(14, 14, 310, isConnected ? 130 : 225), GUI.skin.box);
            GUILayout.Label("<b>StarSparrow Flight (Gradius Prototype)</b>");
            GUILayout.Label($"Status: {StatusMessage}");

            if (!isConnected)
            {
                GUI.enabled = !_isBusy;
                if (GUILayout.Button("Solo Play (1P)")) StartSoloPlay();
                if (GUILayout.Button("UGS Host (2P Relay)")) CreateUgsSession();

                GUILayout.BeginHorizontal();
                _joinCodeInput = GUILayout.TextField(_joinCodeInput, 12, GUILayout.Width(150));
                if (GUILayout.Button("UGS Join")) JoinUgsSession(_joinCodeInput);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Local Host")) StartLocalHost();
                if (GUILayout.Button("Local Join")) StartLocalClient();
                GUILayout.EndHorizontal();
                GUI.enabled = true;
            }
            else
            {
                if (!string.IsNullOrEmpty(JoinCode) && JoinCode != "SOLO" && JoinCode != "LOCAL")
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"<b>Code: {JoinCode}</b>");
                    if (GUILayout.Button("Copy", GUILayout.Width(55))) GUIUtility.systemCopyBuffer = JoinCode;
                    GUILayout.EndHorizontal();
                }

                GUILayout.Label("WASD: Move | Space/J/LMB: Shoot\nHold K/X/RMB: Charge -> Release: Mega Shot");
                if (GUILayout.Button("Disconnect")) LeaveSession();
            }

            GUILayout.EndArea();
        }
    }
}
