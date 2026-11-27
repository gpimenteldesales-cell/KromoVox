using System;
using UnityEngine;

/// <summary>
/// Configuracao do modo de movimento do cubo (Livre x Grid), salva em PlayerPrefs.
///
/// - Livre: o cubo anda solto pelo tabuleiro (comportamento original).
/// - Grid:  o cubo anda de tile em tile, sempre parando no centro de um bloco.
///
/// Qualquer script le MovementSettings.Atual. O PlayerMove ja consulta isso todo frame,
/// entao trocar o modo vale na hora (menu, pausa, etc.).
/// Padrao: Livre (nao muda o jogo de quem nunca mexeu na opcao).
/// </summary>
public static class MovementSettings
{
    public enum Modo { Livre = 0, Grid = 1 }

    const string Chave = "kromovox_modo_movimento";

    static Modo atual;
    static bool carregado;

    /// <summary>Disparado quando o modo muda.</summary>
    public static event Action<Modo> Mudou;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Resetar()
    {
        carregado = false;
        Mudou = null;
    }

    public static Modo Atual
    {
        get
        {
            if (!carregado)
            {
                atual = PlayerPrefs.GetInt(Chave, (int)Modo.Livre) == (int)Modo.Grid ? Modo.Grid : Modo.Livre;
                carregado = true;
            }
            return atual;
        }
        set
        {
            if (Atual == value) return;

            atual = value;
            PlayerPrefs.SetInt(Chave, (int)value);
            PlayerPrefs.Save();
            Mudou?.Invoke(value);
        }
    }

    public static void Alternar()
    {
        Atual = Atual == Modo.Livre ? Modo.Grid : Modo.Livre;
    }
}
