using System;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Flight
{
    /// <summary>
    /// Bottom gauge HUD for SampleScene_flight:
    /// - Solo (1P): centered bottom bar
    /// - Multiplayer (2P): P1 on bottom-left, P2 on bottom-right
    /// </summary>
    public class FlightBottomHUD : MonoBehaviour
    {
        private Texture2D _whiteTex;

        private void Awake()
        {
            _whiteTex = new Texture2D(1, 1);
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();
        }

        private void OnGUI()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

            var players = FindObjectsByType<FlightPlayer>(FindObjectsSortMode.None);
            if (players == null || players.Length == 0) return;

            Array.Sort(players, (a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));

            var spawner = FindFirstObjectByType<FlightEnemySpawner>();
            int wave = spawner != null ? spawner.CurrentWave.Value : 1;
            var topStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            GUI.Box(new Rect((Screen.width - 160f) * 0.5f, 12f, 160f, 28f), $"WAVE {wave}", topStyle);

            if (players.Length == 1)
            {
                float width = Mathf.Min(Screen.width - 40f, 800f);
                float x = (Screen.width - width) * 0.5f;
                DrawPlayerPanel(players[0], new Rect(x, Screen.height - 96f, width, 84f), "P1");
            }
            else
            {
                float margin = 18f;
                float gap = 16f;
                float panelW = Mathf.Min((Screen.width - margin * 2f - gap) * 0.5f, 540f);
                float y = Screen.height - 96f;

                DrawPlayerPanel(players[0], new Rect(margin, y, panelW, 84f), "P1");
                DrawPlayerPanel(players[1], new Rect(Screen.width - margin - panelW, y, panelW, 84f), "P2");
            }
        }

        private void DrawPlayerPanel(FlightPlayer player, Rect panelRect, string slotName)
        {
            GUI.color = new Color(0.05f, 0.08f, 0.15f, 0.88f);
            GUI.DrawTexture(panelRect, _whiteTex);
            GUI.color = Color.white;

            string tag = player.IsOwner ? $"{slotName} (YOU)" : slotName;
            GUI.Label(new Rect(panelRect.x + 12f, panelRect.y + 4f, 120f, 20f), $"<b>{tag}</b>");

            float gaugeW = panelRect.width * 0.42f;
            DrawBar(new Rect(panelRect.x + 12f, panelRect.y + 26f, gaugeW, 20f), player.Health.Value / 100f,
                new Color(0.2f, 0.9f, 0.4f), $"SHIELD {player.Health.Value}/100");

            float chargeRatio = player.ChargeEnergy.Value / 100f;
            Color chargeCol = player.ChargeEnergy.Value >= 70f
                ? new Color(0.2f, 1f, 1f)
                : player.ChargeEnergy.Value >= 30f
                    ? new Color(0.35f, 0.7f, 1f)
                    : new Color(0.45f, 0.45f, 0.6f);
            DrawBar(new Rect(panelRect.x + 12f, panelRect.y + 52f, gaugeW, 20f), chargeRatio, chargeCol,
                $"CHARGE {player.ChargeEnergy.Value:F0}%");

            float slotStartX = panelRect.x + gaugeW + 24f;
            float slotAreaW = panelRect.width - gaugeW - 36f;
            float slotW = slotAreaW / 4f - 4f;
            string[] slotNames = { "LV1", "LV2", "LV3", "LV4" };
            int currentLv = player.MissileLevel.Value;

            GUI.Label(new Rect(slotStartX, panelRect.y + 4f, slotAreaW, 20f), $"<b>MISSILE | SCORE: {player.Score.Value}</b>");
            for (int i = 0; i < 4; i++)
            {
                bool active = (i + 1) <= currentLv;
                Rect r = new Rect(slotStartX + i * (slotW + 4f), panelRect.y + 30f, slotW, 38f);
                GUI.color = active ? new Color(1f, 0.55f, 0.1f, 0.95f) : new Color(0.18f, 0.22f, 0.3f, 0.9f);
                GUI.DrawTexture(r, _whiteTex);
                GUI.color = Color.white;

                var style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 11,
                    fontStyle = active ? FontStyle.Bold : FontStyle.Normal
                };
                GUI.Label(r, slotNames[i], style);
            }
        }

        private void DrawBar(Rect rect, float ratio, Color fillColor, string label)
        {
            GUI.color = new Color(0.15f, 0.18f, 0.25f, 1f);
            GUI.DrawTexture(rect, _whiteTex);

            GUI.color = fillColor;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(ratio), rect.height), _whiteTex);
            GUI.color = Color.white;

            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            GUI.Label(rect, label, style);
        }
    }
}
