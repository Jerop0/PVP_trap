using System.Collections.Generic;
using UnityEngine;

namespace RuneTrap
{
    // Interface languages. English text is the key; anything without a translation simply stays English.
    public static class Words
    {
        public static readonly string[] Languages = { "English", "Deutsch", "Español" };
        public static int Language { get { return PlayerPrefs.GetInt("set.lang", Application.systemLanguage == SystemLanguage.German ? 1 : Application.systemLanguage == SystemLanguage.Spanish ? 2 : 0); } set { PlayerPrefs.SetInt("set.lang", value); } }

        public static string T(string s)
        {
            string[] t;
            int l = Language;
            return l > 0 && s != null && table.TryGetValue(s, out t) && l <= t.Length ? t[l - 1] : s;
        }

        static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>
        {
            { "World", new[] { "Welt", "Mundo" } }, { "Arena", new[] { "Arena", "Arena" } }, { "Hero", new[] { "Held", "Héroe" } }, { "Rankings", new[] { "Rangliste", "Clasificación" } }, { "Shop", new[] { "Laden", "Tienda" } },
            { "Season", new[] { "Saison", "Temporada" } }, { "Settings", new[] { "Einstellungen", "Ajustes" } }, { "Account", new[] { "Konto", "Cuenta" } }, { "Back", new[] { "Zurück", "Atrás" } }, { "Close", new[] { "Schließen", "Cerrar" } },
            { "Continue mission", new[] { "Mission fortsetzen", "Continuar misión" } }, { "Skills", new[] { "Zauber", "Habilidades" } }, { "Equipment", new[] { "Ausrüstung", "Equipo" } }, { "Looks", new[] { "Aussehen", "Aspecto" } }, { "Talents", new[] { "Talente", "Talentos" } },
            { "Enter battle", new[] { "In den Kampf", "Entrar en combate" } }, { "Locked", new[] { "Gesperrt", "Bloqueado" } }, { "Victory", new[] { "Sieg", "Victoria" } }, { "Defeat", new[] { "Niederlage", "Derrota" } }, { "Draw", new[] { "Unentschieden", "Empate" } },
            { "Try again", new[] { "Nochmal", "Reintentar" } }, { "Next mission", new[] { "Nächste Mission", "Siguiente misión" } }, { "Lobby", new[] { "Lobby", "Vestíbulo" } }, { "Paused", new[] { "Pause", "Pausa" } }, { "Keep fighting", new[] { "Weiterkämpfen", "Seguir luchando" } }, { "Leave fight", new[] { "Kampf verlassen", "Abandonar" } },
            { "Ranked duel", new[] { "Ranglistenduell", "Duelo clasificatorio" } }, { "Casual duel", new[] { "Freies Duell", "Duelo casual" } }, { "Boss hunt", new[] { "Bossjagd", "Caza de jefes" } }, { "Training", new[] { "Training", "Entrenamiento" } }, { "Private room", new[] { "Privater Raum", "Sala privada" } },
            { "Same Wi-Fi", new[] { "Gleiches WLAN", "Misma Wi-Fi" } }, { "Cancel", new[] { "Abbrechen", "Cancelar" } }, { "Accept", new[] { "Annehmen", "Aceptar" } }, { "Easy", new[] { "Leicht", "Fácil" } }, { "Normal", new[] { "Normal", "Normal" } }, { "Hard", new[] { "Schwer", "Difícil" } },
            { "Choose your vocation", new[] { "Wähle deine Berufung", "Elige tu vocación" } }, { "Try it", new[] { "Ausprobieren", "Probar" } }, { "Buy", new[] { "Kaufen", "Comprar" } }, { "Wear", new[] { "Anlegen", "Equipar" } }, { "Worn", new[] { "Angelegt", "Equipado" } }, { "Upgrade", new[] { "Verbessern", "Mejorar" } },
            { "Salvage", new[] { "Zerlegen", "Desmontar" } }, { "Craft", new[] { "Herstellen", "Fabricar" } }, { "Claim", new[] { "Abholen", "Recoger" } }, { "Claimed", new[] { "Abgeholt", "Recogido" } }, { "Graphics", new[] { "Grafik", "Gráficos" } }, { "Sound", new[] { "Ton", "Sonido" } }, { "Language", new[] { "Sprache", "Idioma" } },
            { "Controls", new[] { "Steuerung", "Controles" } }, { "Skip", new[] { "Überspringen", "Saltar" } }, { "Daily", new[] { "Täglich", "Diario" } }, { "Weekly", new[] { "Wöchentlich", "Semanal" } }, { "Achievements", new[] { "Erfolge", "Logros" } }, { "Confirm", new[] { "Bestätigen", "Confirmar" } },
        };
    }
}
