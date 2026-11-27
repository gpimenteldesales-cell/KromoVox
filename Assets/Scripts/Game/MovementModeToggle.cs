using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controle da opcao "Movimento: Livre / Grid" para o painel de Opcoes.
///
/// COMO USAR (o jeito mais simples):
///  1) No painel de Opcoes, crie um Button (ou duplique um existente) e coloque este script nele.
///  2) Arraste um TextMeshPro para o campo "Rotulo": o texto muda sozinho (MOVE: FREE / MOVE: GRID).
///  3) (Opcional) Adicione o ButtonSfx no mesmo botao para ter os sons de hover e clique do menu.
///
/// ALTERNATIVAS:
///  - Em vez de texto, arraste objetos (imagens) para "Mostrar No Livre" e "Mostrar No Grid":
///    cada grupo so fica ligado no seu modo.
///  - Com dois botoes separados, ligue um em DefinirLivre() e o outro em DefinirGrid() (OnClick).
///
/// Funciona com mouse, teclado, controle e toque (e um Button comum).
/// </summary>
public class MovementModeToggle : MonoBehaviour
{
    [Header("Texto (opcional)")]
    public TMP_Text rotulo;
    public string textoLivre = "MOVE: FREE";
    public string textoGrid = "MOVE: GRID";

    [Header("Visual alternativo (opcional)")]
    public GameObject[] mostrarNoLivre;
    public GameObject[] mostrarNoGrid;

    Button botao;

    void Awake()
    {
        botao = GetComponent<Button>();
    }

    void OnEnable()
    {
        if (botao != null) botao.onClick.AddListener(Alternar);
        MovementSettings.Mudou += AoMudar;
        Atualizar();
    }

    void OnDisable()
    {
        if (botao != null) botao.onClick.RemoveListener(Alternar);
        MovementSettings.Mudou -= AoMudar;
    }

    public void Alternar() => MovementSettings.Alternar();
    public void DefinirLivre() => MovementSettings.Atual = MovementSettings.Modo.Livre;
    public void DefinirGrid() => MovementSettings.Atual = MovementSettings.Modo.Grid;

    void AoMudar(MovementSettings.Modo _) => Atualizar();

    void Atualizar()
    {
        bool grid = MovementSettings.Atual == MovementSettings.Modo.Grid;

        if (rotulo != null)
            rotulo.text = grid ? textoGrid : textoLivre;

        Ligar(mostrarNoLivre, !grid);
        Ligar(mostrarNoGrid, grid);
    }

    static void Ligar(GameObject[] objetos, bool ligado)
    {
        if (objetos == null) return;

        for (int i = 0; i < objetos.Length; i++)
            if (objetos[i] != null) objetos[i].SetActive(ligado);
    }
}
