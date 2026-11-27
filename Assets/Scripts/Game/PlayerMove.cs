using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Movimento do cubo. Aceita, ao mesmo tempo:
///  - TECLADO: WASD / setas;
///  - CONTROLE: analogico esquerdo e direcional (PS4/DualShock, Xbox, etc.).
///
/// Funciona em Windows/Mac/Linux e em WebGL.
///  - Com o Input System novo (Active Input Handling = Both ou Input System Package):
///    teclado + controle. E o unico jeito do controle funcionar no WebGL.
///  - Com so o Input Manager antigo: teclado (e o controle que o Input Manager enxergar).
///
/// O que o jogo "pede" fica em InputAtual (x = direita, y = frente), para outros scripts
/// (como o PlayerJuice) usarem exatamente a mesma leitura.
///
/// MODO 2 JOGADORES: o campo "Esquema" separa os controles.
///  - Ambos (padrao, modo 1 jogador): WASD + setas + qualquer controle. Nada muda.
///  - Jogador1: so WASD e o 1o controle conectado.
///  - Jogador2: so as SETAS e o 2o controle conectado.
/// O VersusManager ajusta o Esquema sozinho ao iniciar a partida.
///
/// CORRECAO DE COLISAO: o movimento e feito por VELOCIDADE (rb.linearVelocity) e nao por
/// MovePosition. MovePosition num Rigidbody nao-kinematic funciona como teleporte e atravessa
/// paredes finas quando o jogador empurra com forca. Com velocidade, a fisica bloqueia o cubo
/// nas paredes e ele desliza ao longo delas.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerMove : MonoBehaviour
{
    public enum Esquema { Ambos, Jogador1, Jogador2 }

    [Header("Movimento")]
    public float velocidade = 6f;

    [Header("Câmera isométrica")]
    [Tooltip("Câmera usada como referência de direção. Se vazio, usa Camera.main")]
    public Transform referenciaCamera;

    [Header("Entradas aceitas")]
    public bool usarTeclado = true;
    public bool usarControle = true;

    [Header("Modo 2 jogadores")]
    [Tooltip("Ambos = modo 1 jogador (WASD + setas + qualquer controle). " +
             "Jogador1 = WASD + 1o controle. Jogador2 = SETAS + 2o controle.")]
    public Esquema esquema = Esquema.Ambos;

    [Header("Sensação")]
    [Tooltip("LIGADO: o cubo para na hora ao soltar (preciso, recomendado). " +
             "DESLIGADO: acelera e freia suave (pode escorregar para o tile ao lado).")]
    public bool entradaCrua = true;

    [Tooltip("Velocidade da suavização (só vale com Entrada Crua desligada).")]
    public float suavizacao = 14f;

    [Tooltip("Zona morta do analógico do controle (0 a 1).")]
    [Range(0f, 0.9f)] public float zonaMorta = 0.2f;

    /// <summary>Direção pedida pelo jogador agora: x = direita, y = frente (tamanho 0 a 1).</summary>
    public Vector2 InputAtual { get; private set; }

    public bool Movendo => InputAtual.sqrMagnitude > 0.01f;

    private Rigidbody rb;
    private Vector3 direcaoMovimento;
    private Vector2 suave;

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

    void Update()
    {
        // Lê o input em Update (mais responsivo), aplica o movimento em FixedUpdate
        Vector2 alvo = Vector2.zero;

        if (usarTeclado) alvo = MaiorMagnitude(alvo, LerTeclado());
        if (usarControle) alvo = MaiorMagnitude(alvo, LerControle());

        alvo = Vector2.ClampMagnitude(alvo, 1f);

        if (entradaCrua)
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
    }

    void FixedUpdate()
    {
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

        if (rb != null)
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
    }

    // ------------------------------------------------------------------
    // LEITURA DOS DISPOSITIVOS
    // ------------------------------------------------------------------
    static Vector2 MaiorMagnitude(Vector2 a, Vector2 b)
    {
        return b.sqrMagnitude > a.sqrMagnitude ? b : a;
    }

    /// <summary>WASD e/ou setas, conforme o Esquema. Valores "crus" (-1, 0 ou 1), sem deslizar.</summary>
    Vector2 LerTeclado()
    {
        bool wasd = esquema != Esquema.Jogador2;
        bool setas = esquema != Esquema.Jogador1;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return Vector2.zero;

        bool direita = (wasd && kb.dKey.isPressed) || (setas && kb.rightArrowKey.isPressed);
        bool esquerda = (wasd && kb.aKey.isPressed) || (setas && kb.leftArrowKey.isPressed);
        bool frente = (wasd && kb.wKey.isPressed) || (setas && kb.upArrowKey.isPressed);
        bool tras = (wasd && kb.sKey.isPressed) || (setas && kb.downArrowKey.isPressed);

        return new Vector2((direita ? 1f : 0f) - (esquerda ? 1f : 0f),
                           (frente ? 1f : 0f) - (tras ? 1f : 0f));
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (esquema == Esquema.Ambos)
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        bool direita = (wasd && Input.GetKey(KeyCode.D)) || (setas && Input.GetKey(KeyCode.RightArrow));
        bool esquerda = (wasd && Input.GetKey(KeyCode.A)) || (setas && Input.GetKey(KeyCode.LeftArrow));
        bool frente = (wasd && Input.GetKey(KeyCode.W)) || (setas && Input.GetKey(KeyCode.UpArrow));
        bool tras = (wasd && Input.GetKey(KeyCode.S)) || (setas && Input.GetKey(KeyCode.DownArrow));

        return new Vector2((direita ? 1f : 0f) - (esquerda ? 1f : 0f),
                           (frente ? 1f : 0f) - (tras ? 1f : 0f));
#else
        return Vector2.zero;
#endif
    }

    /// <summary>Analógico esquerdo (com zona morta) ou direcional do controle do jogador.</summary>
    Vector2 LerControle()
    {
#if ENABLE_INPUT_SYSTEM
        var gp = ControleDoJogador();
        if (gp == null) return Vector2.zero;

        Vector2 stick = AplicarZonaMorta(gp.leftStick.ReadValue());
        Vector2 dpad = Vector2.ClampMagnitude(gp.dpad.ReadValue(), 1f);

        return dpad.sqrMagnitude > stick.sqrMagnitude ? dpad : stick;
#else
        return Vector2.zero;
#endif
    }

#if ENABLE_INPUT_SYSTEM
    /// <summary>Ambos: o controle em uso. Jogador1: o 1o conectado. Jogador2: o 2o conectado.</summary>
    Gamepad ControleDoJogador()
    {
        switch (esquema)
        {
            case Esquema.Jogador1: return Gamepad.all.Count > 0 ? Gamepad.all[0] : null;
            case Esquema.Jogador2: return Gamepad.all.Count > 1 ? Gamepad.all[1] : null;
            default: return Gamepad.current;
        }
    }
#endif

    /// <summary>Zona morta radial: ignora o tremor do analógico parado e reescala o resto para 0..1.</summary>
    Vector2 AplicarZonaMorta(Vector2 v)
    {
        float m = v.magnitude;
        if (m < zonaMorta) return Vector2.zero;

        float k = Mathf.Clamp01((m - zonaMorta) / Mathf.Max(0.01f, 1f - zonaMorta));
        return v / m * k;
    }
}