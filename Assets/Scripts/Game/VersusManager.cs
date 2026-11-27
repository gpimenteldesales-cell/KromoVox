using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// MODO 2 JOGADORES ("dança das cadeiras") do KROMOVOX.
///
/// REGRAS:
///  - Os dois jogadores dividem o mesmo tabuleiro. A cada rodada sorteia-se uma cor-alvo e so existe
///    UM bloco com essa cor.
///  - Quem chegar primeiro no bloco certo e FICAR nele por "tempoParaConfirmar" segundos ganha o ponto
///    (passar correndo por cima nao vale).
///  - Se o tempo acabar e ninguem confirmou, ninguem pontua.
///  - Quem fizer "pontosParaVencer" pontos primeiro ganha a partida. Depois: REVANCHE ou MENU.
///
/// Nao depende do GameManager (que continua sendo so do modo 1 jogador). Usa GridBlock, ColorUtils e
/// AudioManager. A UI inteira e montada por codigo, no mesmo estilo pixel dos outros scripts.
///
/// COMO USAR (resumo; passo a passo no chat):
///  1) Duplique a cena Game e chame de Versus. Apague GameManager, GameOverUI, HUD e Tutorial.
///  2) Crie um segundo Player (duplique o primeiro). No PlayerMove: Esquema = Jogador1 / Jogador2.
///     Deixe a Tag dos dois como Untagged (o modo nao usa os triggers dos blocos).
///  3) Crie um GameObject vazio "VersusManager", coloque este script e arraste: Blocks Parent
///     (Plataformers), Jogador 1, Jogador 2 e a Fonte Pixel.
/// </summary>
[DisallowMultipleComponent]
public class VersusManager : MonoBehaviour
{
    enum Fase { Preparo, Rodada, Resultado, Fim }

    class BotaoPixel
    {
        public Button botao;
        public RectTransform raiz;
        public List<Image> borda = new List<Image>();
        public List<Image> fundo = new List<Image>();
        public float sel;
    }

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    // ------------------------------------------------------------------ Inspector
    [Header("Cena")]
    [Tooltip("Objeto pai que contem todos os blocos (Plataformers).")]
    public Transform blocksParent;
    public Transform jogador1;
    public Transform jogador2;
    public string nomeCenaMenu = "MainMenu";

    [Header("Partida")]
    [Range(1, 10)] public int pontosParaVencer = 5;
    public float tempoInicial = 8f;
    public float tempoMinimo = 3.5f;
    [Range(0.5f, 0.99f)] public float reducaoPorRodada = 0.92f;
    [Tooltip("Quanto tempo o jogador precisa ficar em cima do bloco certo para valer (evita ganhar so passando por cima).")]
    public float tempoParaConfirmar = 0.35f;
    public float tempoPreparo = 3f;
    [Tooltip("Aviso 'RODADA n' antes de revelar as cores (a partir da 2a rodada).")]
    public float avisoRodada = 1f;
    [Tooltip("Tempo mostrando o resultado da rodada.")]
    public float pausaAposRodada = 1.8f;
    [Range(1f, 1.25f)] public float velocidadeMusicaMax = 1.15f;
    public bool tiqueTaque = true;
    public float segundosDeTique = 3f;

    [Header("Cores do tabuleiro")]
    [Range(0f, 1f)] public float saturacaoMinima = 0.65f;
    [Range(0f, 1f)] public float brilhoMinimo = 0.85f;
    [Range(0f, 1f)] public float distanciaMinInicial = 0.30f;
    [Range(0f, 1f)] public float distanciaMinFinal = 0.15f;
    public int rodadasAteDistanciaFinal = 12;
    public Color corNeutraBlocos = new Color(0.13f, 0.09f, 0.24f);
    public Color corBlocosApagados = new Color(0.25f, 0.25f, 0.30f);
    public float duracaoOndaMax = 0.40f;
    [Range(0f, 0.5f)] public float fracaoOndaDaRodada = 0.15f;

    [Header("Jogadores")]
    public Color corJogador1 = new Color(0.20f, 0.85f, 1.00f);
    public Color corJogador2 = new Color(1.00f, 0.55f, 0.15f);
    [Tooltip("Pinta o cubo de cada jogador com a cor dele.")]
    public bool tingirJogadores = true;
    [Tooltip("Plaquinha 'J1' / 'J2' flutuando em cima de cada cubo.")]
    public bool mostrarMarcadores = true;
    public float alturaMarcador = 4.5f;
    public float tamanhoMarcador = 20f;

    [Header("Textos")]
    public string textoRodada = "RODADA";
    public string textoAlvo = "COR ALVO";
    public string textoJogador = "JOGADOR";
    public string rotuloMarcador = "J";
    public string textoVai = "VAI!";
    public string textoPonto = "PONTO PARA";
    public string textoTempo = "TEMPO ESGOTADO!";
    public string textoVenceu = "VENCEU!";
    public string textoRevanche = "REVANCHE";
    public string textoMenu = "MENU";
    public string textoControles = "J1: WASD     |     J2: SETAS";

    [Header("Estilo pixel (igual ao resto do jogo)")]
    [Tooltip("Arraste a MESMA fonte pixel dos outros paineis (TMP Font Asset).")]
    public TMP_FontAsset fontePixel;
    public int sortingOrder = 8;
    public float pixel = 5f;
    public float margemLateral = 24f;
    [Range(0f, 0.5f)] public float contornoTexto = 0.22f;

    [Header("Paleta")]
    public Color corBorda = new Color(0.43f, 0.25f, 1.00f);
    public Color corFundoPainel = new Color(0.03f, 0.02f, 0.07f, 1f);
    public Color corTextoSuave = new Color(1f, 1f, 1f, 0.75f);
    public Color corDestaque = new Color(1.00f, 0.82f, 0.25f);
    public Color corVerde = new Color(0.24f, 0.86f, 0.52f);
    public Color corPerigo = new Color(0.95f, 0.25f, 0.25f);
    public Color corPreparo = new Color(0.62f, 0.42f, 1.00f);
    public Color corTrilho = new Color(0.04f, 0.02f, 0.09f, 1f);
    public Color corAlvoVazia = new Color(0.16f, 0.13f, 0.24f);
    public Color corMolduraAlvo = new Color(0.96f, 0.96f, 1.00f);
    public Color corBotaoBorda = new Color(0.43f, 0.25f, 1.00f);
    public Color corBotaoFundo = new Color(0.13f, 0.08f, 0.26f);
    public Color corBotaoBordaSel = new Color(0.24f, 0.86f, 0.52f);
    public Color corBotaoFundoSel = new Color(0.05f, 0.22f, 0.15f);

    // ------------------------------------------------------------------ Runtime
    readonly List<GridBlock> blocks = new List<GridBlock>();
    Renderer[] rends;
    Vector3 centroTabuleiro;

    Transform[] jogadores;
    PlayerMove[] moves;
    Rigidbody[] rbs;
    Vector3[] posInicial;
    readonly int[] pontos = new int[2];
    readonly float[] hold = new float[2];

    GridBlock blocoCorreto;
    Color targetColor;
    int rodada;
    float tempoAtual;
    float inicioRodada;
    int vencedorRodada = -1;
    Fase fase = Fase.Preparo;
    float progressoBarra = 1f;

    Coroutine fluxo;
    Coroutine onda;
    Camera cam;

    // UI
    CanvasGroup bannerGrupo;
    RectTransform bannerRt;
    TextMeshProUGUI txtBanner;
    float bannerInicio;
    float bannerFim;
    TextMeshProUGUI txtRodada;
    Image chipAlvo;
    RectTransform barraFill;
    Image barraFillImg;
    readonly TextMeshProUGUI[] txtPontos = new TextMeshProUGUI[2];
    readonly List<Image>[] pips = { new List<Image>(), new List<Image>() };
    GameObject fimRaiz;
    BotaoPixel btnRevanche;
    BotaoPixel btnMenu;

    // Marcadores 3D
    readonly Transform[] marcadores = new Transform[2];
    readonly TextMeshPro[] txtMarcadores = new TextMeshPro[2];

    // ------------------------------------------------------------------ Ciclo de vida
    void Awake()
    {
        if (blocksParent == null)
        {
            Debug.LogError("VersusManager: 'Blocks Parent' nao foi definido.", this);
            enabled = false;
            return;
        }

        if (jogador1 == null || jogador2 == null)
        {
            Debug.LogError("VersusManager: arraste o Jogador 1 e o Jogador 2 no Inspector.", this);
            enabled = false;
            return;
        }

        blocks.AddRange(blocksParent.GetComponentsInChildren<GridBlock>());

        if (blocks.Count == 0)
        {
            Debug.LogError("VersusManager: nenhum GridBlock encontrado em Blocks Parent.", this);
            enabled = false;
            return;
        }

        rends = new Renderer[blocks.Count];
        Vector3 soma = Vector3.zero;
        for (int i = 0; i < blocks.Count; i++)
        {
            rends[i] = blocks[i].GetComponent<Renderer>();
            soma += blocks[i].transform.position;
        }
        centroTabuleiro = soma / blocks.Count;

        jogadores = new[] { jogador1, jogador2 };
        moves = new PlayerMove[2];
        rbs = new Rigidbody[2];
        posInicial = new Vector3[2];

        for (int i = 0; i < 2; i++)
        {
            moves[i] = jogadores[i].GetComponent<PlayerMove>();
            rbs[i] = jogadores[i].GetComponent<Rigidbody>();
            posInicial[i] = jogadores[i].position;

            if (moves[i] != null)
                moves[i].esquema = i == 0 ? PlayerMove.Esquema.Jogador1 : PlayerMove.Esquema.Jogador2;
        }

        pontosParaVencer = Mathf.Clamp(pontosParaVencer, 1, 10);
        tempoAtual = tempoInicial;

        BuildUI();

        if (mostrarMarcadores)
            CriarMarcadores();
    }

    void Start()
    {
        Time.timeScale = 1f;
        cam = Camera.main;

        if (tingirJogadores)
        {
            Tingir(jogador1, corJogador1);
            Tingir(jogador2, corJogador2);
        }

        if (AudioManager.Instance != null)
            AudioManager.Instance.OnBeat += AoBater;

        fluxo = StartCoroutine(FluxoPartida());
    }

    void OnDestroy()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.OnBeat -= AoBater;
    }

    // ------------------------------------------------------------------ Fluxo da partida
    IEnumerator FluxoPartida()
    {
        ResetarPartida();

        fase = Fase.Preparo;
        yield return Contagem(tempoPreparo);

        while (true)
        {
            yield return RodadaRoutine();
            yield return ResultadoRoutine();

            if (pontos[0] >= pontosParaVencer || pontos[1] >= pontosParaVencer)
                break;
        }

        yield return FimRoutine();
    }

    void ResetarPartida()
    {
        PararOnda();

        pontos[0] = pontos[1] = 0;
        hold[0] = hold[1] = 0f;
        rodada = 0;
        tempoAtual = tempoInicial;
        vencedorRodada = -1;
        blocoCorreto = null;
        progressoBarra = 1f;

        for (int i = 0; i < 2; i++)
        {
            if (moves[i] != null) moves[i].enabled = true;

            if (rbs[i] != null)
            {
                rbs[i].linearVelocity = Vector3.zero;
                rbs[i].position = posInicial[i];
            }

            jogadores[i].position = posInicial[i];
        }

        foreach (GridBlock b in blocks)
            b.SetColor(corNeutraBlocos);

        chipAlvo.color = corAlvoVazia;
        txtRodada.text = textoRodada;
        AtualizarPlacar();

        if (fimRaiz != null) fimRaiz.SetActive(false);
        OcultarBanner();

        AudioManager am = AudioManager.Instance;
        if (am != null)
        {
            am.SetState(AudioManager.MusicState.Gameplay, 0.8f);
            am.SetMusicSpeed(1f, 0.8f);
        }
    }

    IEnumerator Contagem(float duracao)
    {
        float fim = Time.time + Mathf.Max(0.1f, duracao);
        int ultimo = -1;

        while (Time.time < fim)
        {
            int n = Mathf.CeilToInt(fim - Time.time);

            if (n != ultimo)
            {
                ultimo = n;
                MostrarBanner(n.ToString(CultureInfo.InvariantCulture), corPreparo, 0.95f);
            }

            yield return null;
        }

        MostrarBanner(textoVai, corVerde, 0.7f);
    }

    IEnumerator RodadaRoutine()
    {
        rodada++;
        txtRodada.text = textoRodada + " " + rodada.ToString(CultureInfo.InvariantCulture);
        vencedorRodada = -1;
        hold[0] = hold[1] = 0f;

        // Aviso curto antes de revelar (tabuleiro neutro, jogadores ja podem se posicionar).
        if (rodada > 1)
        {
            fase = Fase.Preparo;
            MostrarBanner(txtRodada.text, corPreparo, avisoRodada);
            yield return new WaitForSeconds(avisoRodada);
        }

        SortearCores();
        chipAlvo.color = targetColor;
        IniciarOnda();

        fase = Fase.Rodada;
        inicioRodada = Time.time;
        OcultarBanner();

        while (true)
        {
            float restante = tempoAtual - (Time.time - inicioRodada);
            if (restante <= 0f) break;

            progressoBarra = Mathf.Clamp01(restante / tempoAtual);

            float dt = Time.deltaTime;

            for (int i = 0; i < 2; i++)
            {
                GridBlock b = BlocoSob(jogadores[i].position);
                hold[i] = (b != null && b == blocoCorreto) ? hold[i] + dt : 0f;
            }

            bool a = hold[0] >= tempoParaConfirmar;
            bool c = hold[1] >= tempoParaConfirmar;

            if (a || c)
            {
                if (a && c)
                    vencedorRodada = hold[0] > hold[1] ? 0 : (hold[1] > hold[0] ? 1 : Random.Range(0, 2));
                else
                    vencedorRodada = a ? 0 : 1;

                break;
            }

            yield return null;
        }

        PararOnda();
        foreach (GridBlock b in blocks)
            b.SetVisualColor(b.BlockColor);
    }

    IEnumerator ResultadoRoutine()
    {
        fase = Fase.Resultado;

        int v = vencedorRodada;
        Color corV = v >= 0 ? CorDoJogador(v) : corBlocosApagados;
        AudioManager am = AudioManager.Instance;

        if (v >= 0)
        {
            pontos[v]++;
            AtualizarPlacar();
            MostrarBanner(textoPonto + " " + textoJogador + " " + (v + 1).ToString(CultureInfo.InvariantCulture),
                corV, pausaAposRodada);
            if (am != null) am.PlayCorrect();
        }
        else
        {
            MostrarBanner(textoTempo, corPerigo, pausaAposRodada);
            if (am != null) am.PlayError();
        }

        // Revelacao: os blocos errados apagam, o certo fica (e pulsa na cor de quem ganhou).
        float dur = Mathf.Max(0.3f, pausaAposRodada);
        float t = 0f;

        while (t < dur)
        {
            t += Time.deltaTime;

            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.5f));
            float pulso = v >= 0 ? 0.6f * Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI) : 0f;

            for (int i = 0; i < blocks.Count; i++)
            {
                GridBlock b = blocks[i];

                if (b == blocoCorreto)
                    b.SetVisualColor(Color.Lerp(targetColor, corV, pulso));
                else
                    b.SetVisualColor(Color.Lerp(b.BlockColor, corBlocosApagados, 0.75f * k));
            }

            yield return null;
        }

        // Proxima rodada fica mais curta e a musica acelera junto.
        tempoAtual = Mathf.Max(tempoMinimo, tempoAtual * reducaoPorRodada);
        AtualizarVelocidadeMusica();

        foreach (GridBlock b in blocks)
            b.SetColor(corNeutraBlocos);

        blocoCorreto = null;
    }

    IEnumerator FimRoutine()
    {
        fase = Fase.Fim;

        int v = pontos[0] >= pontosParaVencer ? 0 : 1;

        for (int i = 0; i < 2; i++)
            if (moves[i] != null) moves[i].enabled = false;

        MostrarBannerFixo(textoJogador + " " + (v + 1).ToString(CultureInfo.InvariantCulture) + " " + textoVenceu,
            CorDoJogador(v));

        AudioManager am = AudioManager.Instance;
        if (am != null)
        {
            am.PlayJingle();
            am.SetMusicSpeed(1f, 1f);
        }

        yield return new WaitForSeconds(0.9f);

        fimRaiz.SetActive(true);
        Selecionar(btnRevanche.botao.gameObject);
    }

    // ------------------------------------------------------------------ Botoes (publicos)
    public void Revanche()
    {
        if (fluxo != null) StopCoroutine(fluxo);
        fluxo = StartCoroutine(FluxoPartida());
    }

    public void IrParaMenu()
    {
        SceneManager.LoadScene(nomeCenaMenu);
    }

    // ------------------------------------------------------------------ Logica do tabuleiro
    void SortearCores()
    {
        targetColor = ColorUtils.RandomVibrant(saturacaoMinima, brilhoMinimo);

        float t = Mathf.Clamp01((rodada - 1) / (float)Mathf.Max(1, rodadasAteDistanciaFinal));
        float distanciaMin = Mathf.Lerp(distanciaMinInicial, distanciaMinFinal, t);

        foreach (GridBlock b in blocks)
            b.SetColor(ColorUtils.RandomVibrantAwayFrom(targetColor, distanciaMin, saturacaoMinima, brilhoMinimo));

        blocoCorreto = blocks[Random.Range(0, blocks.Count)];
        blocoCorreto.SetColor(targetColor);
    }

    /// <summary>
    /// Bloco sob o CENTRO do jogador, por posicao (limites do renderer no plano XZ).
    /// Nao depende de fisica nem de tag, entao funciona igual para os dois jogadores.
    /// </summary>
    GridBlock BlocoSob(Vector3 p)
    {
        for (int i = 0; i < rends.Length; i++)
        {
            Bounds b = rends[i].bounds;

            if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z)
                return blocks[i];
        }

        return null;
    }

    void IniciarOnda()
    {
        PararOnda();

        float duracao = Mathf.Min(duracaoOndaMax, tempoAtual * fracaoOndaDaRodada);
        if (duracao <= 0.02f) return;

        onda = StartCoroutine(OndaRevelacao(duracao));
    }

    void PararOnda()
    {
        if (onda != null)
        {
            StopCoroutine(onda);
            onda = null;
        }
    }

    IEnumerator OndaRevelacao(float duracao)
    {
        int n = blocks.Count;
        float[] atraso = new float[n];
        float maisLonge = 0.0001f;

        for (int i = 0; i < n; i++)
        {
            Vector3 d = blocks[i].transform.position - centroTabuleiro;
            d.y = 0f;
            atraso[i] = d.magnitude;
            maisLonge = Mathf.Max(maisLonge, atraso[i]);
        }

        float fade = duracao * 0.45f;
        float espalhar = duracao - fade;

        for (int i = 0; i < n; i++)
        {
            atraso[i] = atraso[i] / maisLonge * espalhar;
            blocks[i].SetVisualColor(corNeutraBlocos);
        }

        float t = 0f;

        while (t < duracao)
        {
            t += Time.deltaTime;

            for (int i = 0; i < n; i++)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - atraso[i]) / fade));
                blocks[i].SetVisualColor(Color.Lerp(corNeutraBlocos, blocks[i].BlockColor, k));
            }

            yield return null;
        }

        for (int i = 0; i < n; i++)
            blocks[i].SetVisualColor(blocks[i].BlockColor);

        onda = null;
    }

    void AoBater(int beat)
    {
        if (!tiqueTaque || fase != Fase.Rodada) return;

        AudioManager am = AudioManager.Instance;
        if (am == null) return;

        float restante = tempoAtual - (Time.time - inicioRodada);

        if (restante > segundosDeTique || restante < 0.15f) return;
        if (tempoAtual - restante < 0.4f) return;

        am.PlayTick();
    }

    void AtualizarVelocidadeMusica()
    {
        AudioManager am = AudioManager.Instance;
        if (am == null) return;

        float faixa = Mathf.Max(0.01f, tempoInicial - tempoMinimo);
        float dificuldade01 = Mathf.Clamp01((tempoInicial - tempoAtual) / faixa);

        am.SetMusicSpeed(1f + (velocidadeMusicaMax - 1f) * dificuldade01, 1.5f);
    }

    Color CorDoJogador(int i)
    {
        return i == 0 ? corJogador1 : corJogador2;
    }

    void Tingir(Transform t, Color c)
    {
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.materials;

            for (int k = 0; k < mats.Length; k++)
            {
                if (mats[k].HasProperty(BaseColorId)) mats[k].SetColor(BaseColorId, c);
                else if (mats[k].HasProperty(LegacyColorId)) mats[k].SetColor(LegacyColorId, c);
            }
        }
    }

    // ------------------------------------------------------------------ Atualizacao visual
    void Update()
    {
        if (bannerGrupo == null) return;

        float dt = Time.unscaledDeltaTime;
        float agora = Time.unscaledTime;

        // Banner central.
        bannerGrupo.alpha = Mathf.MoveTowards(bannerGrupo.alpha, agora < bannerFim ? 1f : 0f, dt * 8f);
        float s = 1f + 0.35f * Mathf.Exp(-9f * Mathf.Max(0f, agora - bannerInicio));
        bannerRt.localScale = new Vector3(s, s, 1f);

        // Barra de tempo.
        float p = fase == Fase.Preparo ? 1f : progressoBarra;
        barraFill.anchorMax = new Vector2(Mathf.Clamp01(p), 1f);
        barraFillImg.enabled = p > 0.003f;
        barraFillImg.color = Color.Lerp(corPerigo, corVerde, Mathf.InverseLerp(0.15f, 0.45f, p));

        // Botoes do fim de partida.
        if (fimRaiz != null && fimRaiz.activeSelf)
        {
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            AtualizarBotao(btnRevanche, sel, dt);
            AtualizarBotao(btnMenu, sel, dt);
        }
    }

    void LateUpdate()
    {
        if (!mostrarMarcadores || jogadores == null) return;

        if (cam == null) cam = Camera.main;

        for (int i = 0; i < 2; i++)
        {
            if (marcadores[i] == null) continue;

            marcadores[i].position = jogadores[i].position + Vector3.up * alturaMarcador;
            if (cam != null) marcadores[i].rotation = cam.transform.rotation;

            // Enquanto confirma o bloco certo, a plaquinha cresce e fica dourada.
            float p = (fase == Fase.Rodada && tempoParaConfirmar > 0.01f)
                ? Mathf.Clamp01(hold[i] / tempoParaConfirmar)
                : 0f;

            marcadores[i].localScale = Vector3.one * (1f + 0.5f * p);
            txtMarcadores[i].color = Color.Lerp(CorDoJogador(i), corDestaque, p);
        }
    }

    void AtualizarPlacar()
    {
        for (int i = 0; i < 2; i++)
        {
            txtPontos[i].text = pontos[i].ToString(CultureInfo.InvariantCulture);

            for (int k = 0; k < pips[i].Count; k++)
                pips[i][k].color = k < pontos[i] ? CorDoJogador(i) : corAlvoVazia;
        }
    }

    void AtualizarBotao(BotaoPixel b, GameObject selecionado, float dt)
    {
        bool ativo = selecionado == b.botao.gameObject;
        b.sel = Mathf.MoveTowards(b.sel, ativo ? 1f : 0f, dt * 10f);

        Color cBorda = Color.Lerp(corBotaoBorda, corBotaoBordaSel, b.sel);
        Color cFundo = Color.Lerp(corBotaoFundo, corBotaoFundoSel, b.sel);

        for (int i = 0; i < b.borda.Count; i++) b.borda[i].color = cBorda;
        for (int i = 0; i < b.fundo.Count; i++) b.fundo[i].color = cFundo;

        b.raiz.localScale = Vector3.one * (1f + 0.05f * b.sel);
    }

    void MostrarBanner(string texto, Color cor, float duracao)
    {
        txtBanner.text = texto;
        txtBanner.color = cor;
        bannerInicio = Time.unscaledTime;
        bannerFim = Time.unscaledTime + duracao;
    }

    void MostrarBannerFixo(string texto, Color cor)
    {
        MostrarBanner(texto, cor, 0f);
        bannerFim = float.MaxValue;
    }

    void OcultarBanner()
    {
        bannerFim = 0f;
    }

    static void Selecionar(GameObject alvo)
    {
        if (alvo != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(alvo);
    }

    // ------------------------------------------------------------------ Marcadores 3D (J1 / J2)
    void CriarMarcadores()
    {
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("Marcador_J" + (i + 1).ToString(CultureInfo.InvariantCulture));
            go.transform.SetParent(transform, false);

            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = rotuloMarcador + (i + 1).ToString(CultureInfo.InvariantCulture);
            tmp.fontSize = tamanhoMarcador;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = CorDoJogador(i);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.rectTransform.sizeDelta = new Vector2(10f, 3f);

            if (fontePixel != null) tmp.font = fontePixel;
            else tmp.fontStyle = FontStyles.Bold;

            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = Color.black;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            marcadores[i] = go.transform;
            txtMarcadores[i] = tmp;
        }
    }

    // ------------------------------------------------------------------ Construcao da UI (tudo por codigo)
    void BuildUI()
    {
        var canvasGo = new GameObject("VersusCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        var root = (RectTransform)canvasGo.transform;

        // ---- Topo central: rodada, cor-alvo e barra de tempo
        RectTransform topoMiolo;
        RectTransform topo = CaixaPixel(root, "Topo", corBorda, corFundoPainel, pixel * 2f, pixel, null, null, out topoMiolo);
        topo.anchorMin = topo.anchorMax = new Vector2(0.5f, 1f);
        topo.pivot = new Vector2(0.5f, 1f);
        topo.anchoredPosition = new Vector2(0f, -24f);
        topo.sizeDelta = new Vector2(560f, 245f);

        txtRodada = MakeText(topoMiolo, "Rodada", textoRodada, 44f, Color.white, TextAlignmentOptions.Center, true);
        PlaceTop(txtRodada.rectTransform, 10f, 50f, 16f);

        TextMeshProUGUI lblAlvo = MakeText(topoMiolo, "LabelAlvo", textoAlvo, 26f, corTextoSuave, TextAlignmentOptions.Center, false);
        PlaceTop(lblAlvo.rectTransform, 62f, 32f, 16f);

        Image moldura = NovaImagem(topoMiolo, "MolduraAlvo", corMolduraAlvo);
        PlaceTop(moldura.rectTransform, 98f, 76f, 120f);
        chipAlvo = NovaImagem(moldura.rectTransform, "Cor", corAlvoVazia);
        Inset(chipAlvo.rectTransform, 5f);

        Image molduraBarra = NovaImagem(topoMiolo, "BarraMoldura", corBorda);
        PlaceTop(molduraBarra.rectTransform, 186f, 28f, 30f);
        Image trilho = NovaImagem(molduraBarra.rectTransform, "Trilho", corTrilho);
        Inset(trilho.rectTransform, 3f);
        barraFillImg = NovaImagem(trilho.rectTransform, "Fill", corVerde);
        Place(barraFillImg.rectTransform, Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));
        barraFill = barraFillImg.rectTransform;

        // ---- Placares dos jogadores (esquerda e direita)
        for (int i = 0; i < 2; i++)
        {
            Color c = CorDoJogador(i);

            RectTransform pm;
            RectTransform p = CaixaPixel(root, "Placar" + (i + 1).ToString(CultureInfo.InvariantCulture),
                c, corFundoPainel, pixel * 2f, pixel, null, null, out pm);

            float lado = i == 0 ? 0f : 1f;
            p.anchorMin = p.anchorMax = new Vector2(lado, 1f);
            p.pivot = new Vector2(lado, 1f);
            p.anchoredPosition = new Vector2(i == 0 ? margemLateral : -margemLateral, -24f);
            p.sizeDelta = new Vector2(320f, 225f);

            TextMeshProUGUI nome = MakeText(pm, "Nome", textoJogador + " " + (i + 1).ToString(CultureInfo.InvariantCulture),
                34f, c, TextAlignmentOptions.Center, true);
            PlaceTop(nome.rectTransform, 10f, 44f, 12f);

            txtPontos[i] = MakeText(pm, "Pontos", "0", 110f, Color.white, TextAlignmentOptions.Center, true);
            PlaceTop(txtPontos[i].rectTransform, 56f, 110f, 12f);

            RectTransform pr = NovoRect("Pips", pm);
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f);
            pr.anchoredPosition = new Vector2(0f, 26f);

            float ladoPip = pixel * 4f;
            float passo = ladoPip + pixel * 1.6f;

            for (int k = 0; k < pontosParaVencer; k++)
            {
                Image pip = NovaImagem(pr, "Pip" + k, corAlvoVazia);
                pip.rectTransform.sizeDelta = new Vector2(ladoPip, ladoPip);
                pip.rectTransform.anchoredPosition = new Vector2((k - (pontosParaVencer - 1) * 0.5f) * passo, 0f);
                pips[i].Add(pip);
            }
        }

        // ---- Controles embaixo
        TextMeshProUGUI controles = MakeText(root, "Controles", textoControles, 28f, corTextoSuave, TextAlignmentOptions.Center, false);
        Place(controles.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 16f), new Vector2(0f, 60f));

        // ---- Banner central (contagem, pontos, vencedor)
        bannerRt = NovoRect("Banner", root);
        bannerRt.anchorMin = bannerRt.anchorMax = new Vector2(0.5f, 0.58f);
        bannerRt.sizeDelta = new Vector2(1500f, 220f);
        bannerGrupo = bannerRt.gameObject.AddComponent<CanvasGroup>();
        bannerGrupo.alpha = 0f;
        bannerGrupo.interactable = false;
        bannerGrupo.blocksRaycasts = false;

        txtBanner = MakeText(bannerRt, "Texto", "", 120f, Color.white, TextAlignmentOptions.Center, true);
        Inset(txtBanner.rectTransform, 0f);

        // ---- Botoes do fim de partida
        RectTransform fim = NovoRect("Fim", root);
        fim.anchorMin = fim.anchorMax = new Vector2(0.5f, 0.28f);
        fim.sizeDelta = new Vector2(440f, 190f);
        fimRaiz = fim.gameObject;

        btnRevanche = CriarBotao(fim, "BotaoRevanche", textoRevanche, 0f, 80f, Revanche);
        btnMenu = CriarBotao(fim, "BotaoMenu", textoMenu, 100f, 80f, IrParaMenu);

        fimRaiz.SetActive(false);
    }

    BotaoPixel CriarBotao(RectTransform pai, string nome, string texto, float top, float altura, UnityAction aoClicar)
    {
        var b = new BotaoPixel();

        RectTransform miolo;
        b.raiz = CaixaPixel(pai, nome, corBotaoBorda, corBotaoFundo, pixel, pixel, b.borda, b.fundo, out miolo);
        PlaceTop(b.raiz, top, altura, 0f);

        foreach (Image img in b.borda) img.raycastTarget = true;
        foreach (Image img in b.fundo) img.raycastTarget = true;

        var botao = b.raiz.gameObject.AddComponent<Button>();
        botao.transition = Selectable.Transition.None;   // cores controladas por AtualizarBotao
        botao.targetGraphic = b.fundo[1];
        botao.onClick.AddListener(aoClicar);
        b.botao = botao;

        // Passar o mouse seleciona (so um botao fica aceso).
        var et = b.raiz.gameObject.AddComponent<EventTrigger>();
        var entrada = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        GameObject alvo = b.raiz.gameObject;
        entrada.callback.AddListener(_ => Selecionar(alvo));
        et.triggers.Add(entrada);

        TextMeshProUGUI t = MakeText(miolo, "Texto", texto, 34f, Color.white, TextAlignmentOptions.Center, true);
        Inset(t.rectTransform, pixel * 2f);

        b.raiz.gameObject.AddComponent<ButtonSfx>();   // sons de hover e clique
        return b;
    }

    // ------------------------------------------------------------------ Pecas de pixel art
    RectTransform CaixaPixel(RectTransform pai, string nome, Color corBordaCaixa, Color corFundo,
        float borda, float quina, List<Image> imgsBorda, List<Image> imgsFundo, out RectTransform miolo)
    {
        RectTransform raiz = NovoRect(nome, pai);
        Banda3(raiz, "Borda", corBordaCaixa, quina, imgsBorda);

        RectTransform dentro = NovoRect("Miolo", raiz);
        Inset(dentro, borda);
        Banda3(dentro, "Fundo", corFundo, quina, imgsFundo);

        miolo = dentro;
        return raiz;
    }

    /// <summary>Retangulo com os 4 cantos cortados em "escada": 3 faixas (topo, meio, base).</summary>
    void Banda3(RectTransform pai, string nome, Color cor, float quina, List<Image> lista)
    {
        Image topo = NovaImagem(pai, nome + "T", cor);
        Place(topo.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(quina, -quina), new Vector2(-quina, 0f));

        Image meio = NovaImagem(pai, nome + "M", cor);
        Place(meio.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(0f, quina), new Vector2(0f, -quina));

        Image baixo = NovaImagem(pai, nome + "B", cor);
        Place(baixo.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(quina, 0f), new Vector2(-quina, quina));

        if (lista != null)
        {
            lista.Add(topo);
            lista.Add(meio);   // indice 1 = faixa do meio (targetGraphic dos botoes)
            lista.Add(baixo);
        }
    }

    static RectTransform NovoRect(string nome, RectTransform pai)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        return rt;
    }

    static Image NovaImagem(RectTransform pai, string nome, Color cor)
    {
        RectTransform rt = NovoRect(nome, pai);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = cor;
        img.raycastTarget = false;
        return img;
    }

    TextMeshProUGUI MakeText(RectTransform parent, string nome, string texto,
        float tamanho, Color cor, TextAlignmentOptions alinhamento, bool comContorno)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);

        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = texto;
        t.color = cor;
        t.alignment = alinhamento;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;

        t.enableAutoSizing = true;
        t.fontSizeMax = tamanho;
        t.fontSizeMin = tamanho * 0.4f;
        t.fontSize = tamanho;

        if (fontePixel != null) t.font = fontePixel;
        else t.fontStyle = FontStyles.Bold;

        if (comContorno && contornoTexto > 0f)
        {
            t.outlineWidth = contornoTexto;
            t.outlineColor = Color.black;
        }

        return t;
    }

    static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    /// <summary>De cima para baixo: "top" px do topo, "altura" px de altura, margens laterais iguais.</summary>
    static void PlaceTop(RectTransform rt, float top, float altura, float margemX)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(margemX, -(top + altura));
        rt.offsetMax = new Vector2(-margemX, -top);
    }

    static void Inset(RectTransform rt, float px)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(px, px);
        rt.offsetMax = new Vector2(-px, -px);
    }
}
