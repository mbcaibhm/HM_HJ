using System;
using Unity.Netcode;
using UnityEngine;

namespace SpaceCoopPrototype.Ikaruga
{
    /// <summary>
    /// Bottom gauge HUD for SampleScene_ikaruga:
    /// - Solo (1P): centered bottom bar
    /// - Multiplayer (2P): P1 on bottom-left, P2 on bottom-right
    /// </summary>
    public class IkarugaHUD : MonoBehaviour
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

            var players = FindObjectsByType<IkarugaPlayer>(FindObjectsSortMode.None);
            if (players == null || players.Length == 0) return;

            Array.Sort(players, (a, b) => a.OwnerClientId.CompareTo(b.OwnerClientId));

            // Top-center current section banner
            string section = IkarugaRailController.Instance != null ? IkarugaRailController.Instance.CurrentSectionName : "Space";
            var topStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            GUI.Box(new Rect((Screen.width - 280f) * 0.5f, 12f, 280f, 28f), section, topStyle);

            if (players.Length == 1)
            {
                float width = Mathf.Min(Screen.width - 40f, 760f);
                float x = (Screen.width - width) * 0.5f;
                DrawPlayerPanel(players[0], new Rect(x, Screen.height - 98f, width, 86f), "P1");
            }
            else
            {
                float margin = 18f;
                float gap = 16f;
                float panelW = Mathf.Min((Screen.width - margin * 2f - gap) * 0.5f, 520f);
                float y = Screen.height - 98f;

                DrawPlayerPanel(players[0], new Rect(margin, y, panelW, 86f), "P1");
                DrawPlayerPanel(players[1], new Rect(Screen.width - margin - panelW, y, panelW, 86f), "P2");
            }
        }

        private void DrawPlayerPanel(IkarugaPlayer player, Rect panelRect, string slotName)
        {
            GUI.color = new Color(0.04f, 0.07f, 0.14f, 0.88f);
            GUI.DrawTexture(panelRect, _whiteTex);
            GUI.color = Color.white;

            string tag = player.IsOwner ? $"{slotName} (YOU)" : slotName;
            float gaugeW = panelRect.width * 0.44f;

            GUI.Label(new Rect(panelRect.x + 12f, panelRect.y + 4f, 120f, 20f), $"<b>{tag}</b>");

            DrawBar(new Rect(panelRect.x + 12f, panelRect.y + 26f, gaugeW, 20f), player.Health.Value / 100f,
                new Color(0.2f, 0.9f, 0.45f), $"SHIELD {player.Health.Value}/100");

            float chargeRatio = player.ChargeEnergy.Value / 100f;
            Color chargeCol = player.ChargeEnergy.Value >= 70f
                ? new Color(0.2f, 1f, 1f)
                : new Color(0.4f, 0.7f, 1f);
            DrawBar(new Rect(panelRect.x + 12f, panelRect.y + 54f, gaugeW, 20f), chargeRatio, chargeCol,
                $"CHARGE {player.ChargeEnergy.Value:F0}%");

            float midX = panelRect.x + gaugeW + 24f;
            Polarity pol = (Polarity)player.CurrentPolarity.Value;
            Color polCol = pol == Polarity.Cyan ? new Color(0.15f, 0.85f, 1f) : new Color(1f, 0.5f, 0.1f);
            GUI.color = polCol;
            GUI.DrawTexture(new Rect(midX, panelRect.y + 14f, 92f, 56f), _whiteTex);
            GUI.color = Color.white;

            var boldCenter = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 11
            };
            GUI.Label(new Rect(midX, panelRect.y + 14f, 92f, 56f), $"{pol}\n(Q/Tab)", boldCenter);

            float rightX = midX + 104f;
            GUI.Label(new Rect(rightX, panelRect.y + 16f, 140f, 24f), $"<b>MISSILE: LV.{player.MissileLevel.Value}</b>");
            GUI.Label(new Rect(rightX, panelRect.y + 44f, 140f, 24f), $"<b>SCORE: {player.Score.Value}</b>");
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
