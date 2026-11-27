using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Movimento do cubo. Aceita, ao mesmo tempo:
///  - TECLADO: WASD / setas;
///  - CONTROLE: analogico esquerdo e direcional (PS4/DualShock, Xbox, etc.).
///
/// DOIS MODOS (escolhidos em MovementSettings, salvo em PlayerPrefs):
///  - LIVRE: o cubo anda solto, por velocidade (comportamento original).
///  - GRID:  o cubo anda de tile em tile. Um aperto = um passo para o bloco vizinho
///           (8 vizinhos, escolhe o que melhor combina com a direcao apertada, ja relativa a camera).
///           Segurar a direcao encadeia passos sem parar. Um toque rapido durante um passo fica
///           guardado por um instante e vira o proximo passo. Se o cubo estiver fora do centro
///           de um tile (ex.: trocou de modo andando), ele se acomoda no tile mais proximo.
///           Os tiles sao achados sozinhos (GridBlock) e o espacamento e calculado, sem configurar nada.
///
/// O que o jogo "pede" fica em InputAtual (x = direita, y = frente), para outros scripts
/// (como o PlayerJuice) usarem exatamente a mesma leitura.
///
/// COLISAO: o movimento e feito por VELOCIDADE (rb.linearVelocity), nunca por MovePosition,
/// entao a fisica bloqueia o cubo nas paredes nos dois modos.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerMove : MonoBehaviour
{
    [Header("Movimento")]
    public float velocidade = 6f;

    [Header("Câmera isométrica")]
    [Tooltip("Câmera usada como referência de direção. Se vazio, usa Camera.main")]
    public Transform referenciaCamera;

    [Header("Entradas aceitas")]
    public bool usarTeclado = true;
    public bool usarControle = true;

    [Header("Sensação (modo livre)")]
    [Tooltip("LIGADO: o cubo para na hora ao soltar (preciso, recomendado). " +
             "DESLIGADO: acelera e freia suave (pode escorregar para o tile ao lado).")]
    public bool entradaCrua = true;

    [Tooltip("Velocidade da suavização (só vale com Entrada Crua desligada).")]
    public float suavizacao = 14f;

    [Tooltip("Zona morta do analógico do controle (0 a 1).")]
    [Range(0f, 0.9f)] public float zonaMorta = 0.2f;

    [Header("Modo grid")]
    [Tooltip("Tempo para ir de um tile ao vizinho, em segundos (menor = mais ágil).")]
    public float tempoPorPasso = 0.14f;

    [Tooltip("Quanto o analógico precisa ser empurrado para dar um passo (0 a 1). Teclado sempre passa.")]
    [Range(0.2f, 0.9f)] public float limiarGrid = 0.5f;

    [Tooltip("Por quanto tempo um toque rápido, feito no meio de um passo, fica guardado (segundos).")]
    public float bufferEntrada = 0.15f;

    /// <summary>Direção pedida pelo jogador agora: x = direita, y = frente (tamanho 0 a 1).</summary>
    public Vector2 InputAtual { get; private set; }

    public bool Movendo => InputAtual.sqrMagnitude > 0.01f;

    /// <summary>True quando o modo escolhido é Grid (e existem tiles para andar).</summary>
    public bool EmGrid => MovementSettings.Atual == MovementSettings.Modo.Grid && tiles.Count > 0;

    private Rigidbody rb;
    private Vector3 direcaoMovimento;
    private Vector2 suave;

    // --- grid ---
    private readonly List<GridBlock> tiles = new List<GridBlock>();
    private float espacamento = 1f;
    private float passoVel;
    private bool emPasso;
    private GridBlock tileDestino;
    private Vector3 destino;
    private float passoInicio;
    private float passoTimeout;

    private bool acimaAntes;
    private Vector3 dirBuffer;
    private float bufferAte;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // Trava todas as rotações (X, Y e Z) — o player nunca gira, nem por física nem por script
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        // Move em FixedUpdate mas desenha a cada frame: sem isso o cubo "treme" em telas de 120/144 Hz.
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // Detecção contínua: não atravessa colliders finos, mesmo em velocidade alta.
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        if (referenciaCamera == null && Camera.main != null)
            referenciaCamera = Camera.main.transform;
    }

    void Start()
    {
        CacheTiles();
    }

    /// <summary>Acha os tiles da cena e calcula o espaçamento (menor distância entre dois tiles).</summary>
    void CacheTiles()
    {
        tiles.Clear();
        tiles.AddRange(FindObjectsByType<GridBlock>(FindObjectsSortMode.None));

        float menor = float.MaxValue;
        for (int i = 0; i < tiles.Count; i++)
        {
            for (int j = i + 1; j < tiles.Count; j++)
            {
                Vector3 d = tiles[i].transform.position - tiles[j].transform.position;
                d.y = 0f;
                float m = d.magnitude;
                if (m > 0.01f && m < menor) menor = m;
            }
        }

        espacamento = menor < float.MaxValue ? menor : 1f;
        passoVel = espacamento / Mathf.Max(0.03f, tempoPorPasso);
    }

    void Update()
    {
        // Lê o input em Update (mais responsivo), aplica o movimento em FixedUpdate
        Vector2 alvo = Vector2.zero;

        if (usarTeclado) alvo = MaiorMagnitude(alvo, LerTeclado());
        if (usarControle) alvo = MaiorMagnitude(alvo, LerControle());

        alvo = Vector2.ClampMagnitude(alvo, 1f);

        // No grid o input é sempre "cru": a suavização só atrapalharia a escolha do vizinho.
        if (entradaCrua || EmGrid)
            suave = alvo;
        else
            suave = Vector2.MoveTowards(suave, alvo, suavizacao * Time.unscaledDeltaTime);

        InputAtual = suave;

        Vector3 inputBruto = new Vector3(suave.x, 0f, suave.y);
        if (inputBruto.sqrMagnitude > 1f)
            inputBruto.Normalize();

        if (referenciaCamera != null)
        {
            // Pega a direção "pra frente" e "pra direita" da câmera, achatadas no chão (ignora inclinação)
            Vector3 camForward = referenciaCamera.forward;
            camForward.y = 0f;
            camForward.Normalize();

            Vector3 camRight = referenciaCamera.right;
            camRight.y = 0f;
            camRight.Normalize();

            // W = "pra frente" na tela, D = "pra direita" na tela, mesmo com a câmera em diagonal
            direcaoMovimento = camForward * inputBruto.z + camRight * inputBruto.x;
        }
        else
        {
            // Fallback: eixos do mundo, caso não tenha câmera de referência
            direcaoMovimento = inputBruto;
        }

        // Grid: guarda o "aperto" (borda de subida) para não perder toques rápidos entre dois passos.
        bool acima = InputAtual.sqrMagnitude >= limiarGrid * limiarGrid;
        if (acima && !acimaAntes && direcaoMovimento.sqrMagnitude > 0.0001f)
        {
            dirBuffer = direcaoMovimento.normalized;
            bufferAte = Time.unscaledTime + bufferEntrada;
        }
        acimaAntes = acima;
    }

    void FixedUpdate()
    {
        if (EmGrid)
        {
            MoverGrid();
            return;
        }

        // Saiu do grid no meio de um passo: cancela.
        emPasso = false;

        // Velocidade em vez de MovePosition: a física bloqueia nas paredes e o cubo desliza ao longo delas.
        // Mantém o Y atual para a gravidade continuar funcionando.
        Vector3 vel = direcaoMovimento * velocidade;
        vel.y = rb.linearVelocity.y;   // no Unity antigo (antes do 6), troque por rb.velocity
        rb.linearVelocity = vel;
    }

    void OnDisable()
    {
        suave = Vector2.zero;
        InputAtual = Vector2.zero;
        direcaoMovimento = Vector3.zero;
        emPasso = false;
        acimaAntes = false;
        bufferAte = 0f;

        if (rb != null)
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
    }

    // ------------------------------------------------------------------
    // MODO GRID
    // ------------------------------------------------------------------
    void MoverGrid()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 pos = rb.position;

        if (emPasso)
        {
            Vector3 falta = destino - pos;
            falta.y = 0f;

            bool chegou = falta.magnitude <= passoVel * dt;
            bool travou = Time.time - passoInicio > passoTimeout;   // bateu em algo e não chega nunca

            if (!chegou && !travou)
            {
                Vector3 v = falta.normalized * passoVel;
                v.y = rb.linearVelocity.y;
                rb.linearVelocity = v;
                return;
            }

            if (chegou)
                rb.position = new Vector3(destino.x, pos.y, destino.z);

            emPasso = false;
            pos = rb.position;
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }

        // Parado num tile: decide o próximo passo.
        GridBlock aqui = tileDestino != null && !travouAnterior(pos) ? tileDestino : TileMaisPerto(pos);

        Vector3 dir = Vector3.zero;
        bool segurando = InputAtual.sqrMagnitude >= limiarGrid * limiarGrid && direcaoMovimento.sqrMagnitude > 0.0001f;

        if (segurando)
        {
            dir = direcaoMovimento.normalized;
            bufferAte = 0f;
        }
        else if (Time.unscaledTime < bufferAte)
        {
            dir = dirBuffer;
            bufferAte = 0f;
        }

        if (dir.sqrMagnitude > 0.0001f)
        {
            GridBlock vizinho = EscolherVizinho(aqui, dir);
            if (vizinho != null)
            {
                IniciarPasso(vizinho, pos);
                return;
            }
        }

        // Sem passo para dar: se não está no centro de um tile, se acomoda no mais próximo.
        Vector3 centro = aqui.transform.position;
        Vector3 desvio = centro - pos;
        desvio.y = 0f;

        if (desvio.magnitude > 0.02f)
        {
            IniciarPasso(aqui, pos);
            return;
        }

        rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
    }

    // Se o cubo foi empurrado para longe do último tile de destino, esquece ele e procura de novo.
    bool travouAnterior(Vector3 pos)
    {
        Vector3 d = tileDestino.transform.position - pos;
        d.y = 0f;
        return d.magnitude > espacamento * 0.5f;
    }

    void IniciarPasso(GridBlock tile, Vector3 pos)
    {
        tileDestino = tile;
        Vector3 c = tile.transform.position;
        destino = new Vector3(c.x, pos.y, c.z);

        float dist = new Vector3(destino.x - pos.x, 0f, destino.z - pos.z).magnitude;
        passoInicio = Time.time;
        passoTimeout = dist / Mathf.Max(0.01f, passoVel) * 3f + 0.2f;
        emPasso = true;

        Vector3 falta = destino - pos;
        falta.y = 0f;
        Vector3 v = falta.normalized * passoVel;
        v.y = rb.linearVelocity.y;
        rb.linearVelocity = v;
    }

    /// <summary>Entre os vizinhos (até na diagonal), o que melhor combina com a direção pedida.</summary>
    GridBlock EscolherVizinho(GridBlock de, Vector3 dir)
    {
        GridBlock melhor = null;
        float melhorDot = 0.4f;                 // exige pelo menos ~66 graus de alinhamento
        float alcance = espacamento * 1.6f;     // pega diagonais (1,41x), ignora os de 2 tiles
        Vector3 origem = de.transform.position;

        for (int i = 0; i < tiles.Count; i++)
        {
            GridBlock t = tiles[i];
            if (t == de) continue;

            Vector3 d = t.transform.position - origem;
            d.y = 0f;

            float m = d.magnitude;
            if (m < 0.0001f || m > alcance) continue;

            float dot = Vector3.Dot(d / m, dir);
            if (dot > melhorDot)
            {
                melhorDot = dot;
                melhor = t;
            }
        }

        return melhor;
    }

    GridBlock TileMaisPerto(Vector3 pos)
    {
        GridBlock melhor = null;
        float menor = float.MaxValue;

        for (int i = 0; i < tiles.Count; i++)
        {
            Vector3 d = tiles[i].transform.position - pos;
            d.y = 0f;

            float s = d.sqrMagnitude;
            if (s < menor)
            {
                menor = s;
                melhor = tiles[i];
            }
        }

        return melhor;
    }

    // ------------------------------------------------------------------
    // LEITURA DOS DISPOSITIVOS
    // ------------------------------------------------------------------
    static Vector2 MaiorMagnitude(Vector2 a, Vector2 b)
    {
        return b.sqrMagnitude > a.sqrMagnitude ? b : a;
    }

    /// <summary>WASD / setas. Valores "crus" (-1, 0 ou 1), sem deslizar.</summary>
    static Vector2 LerTeclado()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return Vector2.zero;

        float x = ((kb.dKey.isPressed || kb.rightArrowKey.isPressed) ? 1f : 0f)
                - ((kb.aKey.isPressed || kb.leftArrowKey.isPressed) ? 1f : 0f);

        float y = ((kb.wKey.isPressed || kb.upArrowKey.isPressed) ? 1f : 0f)
                - ((kb.sKey.isPressed || kb.downArrowKey.isPressed) ? 1f : 0f);

        return new Vector2(x, y);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#else
        return Vector2.zero;
#endif
    }

    /// <summary>Analógico esquerdo (com zona morta) ou direcional do controle.</summary>
    Vector2 LerControle()
    {
#if ENABLE_INPUT_SYSTEM
        var gp = Gamepad.current;
        if (gp == null) return Vector2.zero;

        Vector2 stick = AplicarZonaMorta(gp.leftStick.ReadValue());
        Vector2 dpad = Vector2.ClampMagnitude(gp.dpad.ReadValue(), 1f);

        return dpad.sqrMagnitude > stick.sqrMagnitude ? dpad : stick;
#else
        return Vector2.zero;
#endif
    }

    /// <summary>Zona morta radial: ignora o tremor do analógico parado e reescala o resto para 0..1.</summary>
    Vector2 AplicarZonaMorta(Vector2 v)
    {
        float m = v.magnitude;
        if (m < zonaMorta) return Vector2.zero;

        float k = Mathf.Clamp01((m - zonaMorta) / Mathf.Max(0.01f, 1f - zonaMorta));
        return v / m * k;
    }
}