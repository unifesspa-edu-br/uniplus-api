namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Cópia por valor do tipo de etapa resolvido em Configuração no momento da
/// definição: a identidade (origem, código, nome, origem da nota no ENEM) e o que o tipo
/// admite como caráter da etapa (pontuação, eliminação). A etapa nunca relê a configuração
/// de tipos para mudar a própria identidade; os sinalizadores são regravados só quando o
/// caráter ou o vínculo desta etapa muda — que é quando a gravação já confere o tipo no
/// cadastro.
/// </summary>
/// <remarks>
/// Duas etapas do mesmo tipo, definidas em momentos diferentes, podem congelar
/// sinalizadores distintos. Nada compara os sinalizadores entre etapas.
/// </remarks>
public sealed record TipoEtapaSnapshot
{
    private TipoEtapaSnapshot() { }

    private TipoEtapaSnapshot(
        Guid origemId, string codigo, string nome, CaracteristicasDoTipoDeEtapa caracteristicas)
    {
        OrigemId = origemId;
        Codigo = codigo;
        Nome = nome;
        AdmitePontuacao = caracteristicas.AdmitePontuacao;
        AdmiteEliminacao = caracteristicas.AdmiteEliminacao;
        NotaDeOrigemNoEnem = caracteristicas.NotaDeOrigemNoEnem;
        ExigeCorrecaoIndependente = caracteristicas.ExigeCorrecaoIndependente;
        AdmiteConferencia = caracteristicas.AdmiteConferencia;
    }

    internal TipoEtapaSnapshot NovaCopia() => new(
        OrigemId, Codigo, Nome, Caracteristicas());

    /// <remarks>Usado apenas na construção; a identidade é persistida no próprio snapshot.</remarks>
    public Guid OrigemId { get; private set; }
    public string Codigo { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;

    /// <summary>Se o tipo admitia etapa classificatória (que compõe a nota) quando foi congelado.</summary>
    public bool AdmitePontuacao { get; private set; }

    /// <summary>Se o tipo admitia etapa eliminatória quando foi congelado.</summary>
    public bool AdmiteEliminacao { get; private set; }

    /// <summary>Se o tipo admitia etapa de conferência quando foi congelado.</summary>
    public bool AdmiteConferencia { get; private set; }

    private CaracteristicasDoTipoDeEtapa Caracteristicas() => new(
        AdmitePontuacao, AdmiteEliminacao, NotaDeOrigemNoEnem, ExigeCorrecaoIndependente, AdmiteConferencia);

    /// <summary>
    /// Se a nota das etapas do tipo vem do ENEM. Faz parte da identidade: muda só quando o
    /// vínculo da etapa muda, nunca na regravação dos sinalizadores.
    /// </summary>
    public bool NotaDeOrigemNoEnem { get; private set; }

    /// <summary>
    /// Se as etapas do tipo são corrigidas por mais de um corretor, cada um independente dos outros, quando o tipo foi
    /// congelado. Regravado com os demais sinalizadores quando o caráter da etapa muda.
    /// </summary>
    public bool ExigeCorrecaoIndependente { get; private set; }

    public static Result<TipoEtapaSnapshot> Criar(
        Guid origemId,
        string codigo,
        string nome,
        bool admitePontuacao,
        bool admiteEliminacao,
        bool notaDeOrigemNoEnem,
        bool exigeCorrecaoIndependente)
        => CriarComCaracteristicas(origemId, codigo, nome, new(
            admitePontuacao, admiteEliminacao, notaDeOrigemNoEnem, exigeCorrecaoIndependente, false));

    public static Result<TipoEtapaSnapshot> CriarComCaracteristicas(
        Guid origemId, string codigo, string nome, CaracteristicasDoTipoDeEtapa caracteristicas)
    {
        ArgumentNullException.ThrowIfNull(caracteristicas);
        DomainError? recusa = RecusaDaIdentidade(origemId, codigo, nome)
            ?? RecusaDoCaraterAdmitido(caracteristicas);
        return recusa is not null
            ? Result<TipoEtapaSnapshot>.Failure(recusa)
            : CriarComTextoCongelado(origemId, codigo, nome, caracteristicas);
    }

    private static DomainError? RecusaDaIdentidade(Guid origemId, string codigo, string nome)
    {
        if (origemId == Guid.Empty)
        {
            return new("TipoEtapaSnapshot.OrigemIdObrigatorio", "Origem do tipo de etapa é obrigatória.");
        }

        if (string.IsNullOrWhiteSpace(codigo))
        {
            return new("TipoEtapaSnapshot.CodigoObrigatorio", "Código do tipo de etapa é obrigatório.");
        }

        return string.IsNullOrWhiteSpace(nome) ? new("TipoEtapaSnapshot.NomeObrigatorio", "Nome do tipo de etapa é obrigatório.") : null;
    }

    /// <summary>
    /// O cadastro de tipos não admite tipo que não pontua nem elimina (nenhum caráter de etapa sobraria para ele), nem
    /// tipo com nota do ENEM que não pontue, nem o que reúna nota do ENEM e correção independente (a nota vem do INEP e
    /// ninguém a corrige). A cópia congelada carrega as mesmas garantias: sem elas, um envelope adulterado reporia uma
    /// etapa que nenhum tipo real admitiria.
    /// </summary>
    private static DomainError? RecusaDoCaraterAdmitido(CaracteristicasDoTipoDeEtapa caracteristicas) =>
        RecusaDoTipoSemCaraterAdmitido(caracteristicas)
        ?? RecusaDaNotaDeOrigemNoEnem(caracteristicas.NotaDeOrigemNoEnem, caracteristicas.AdmitePontuacao, caracteristicas.ExigeCorrecaoIndependente);

    private static DomainError? RecusaDoTipoSemCaraterAdmitido(CaracteristicasDoTipoDeEtapa caracteristicas) =>
        caracteristicas.AdmitePontuacao || caracteristicas.AdmiteEliminacao || caracteristicas.AdmiteConferencia
            ? null
            : new("TipoEtapaSnapshot.SemCaraterAdmitido", "O tipo de etapa precisa permitir pontuação, eliminação ou conferência. Escolha um tipo adequado.");

    private static DomainError? RecusaDaNotaDeOrigemNoEnem(bool notaDeOrigemNoEnem, bool admitePontuacao, bool exigeCorrecaoIndependente)
    {
        if (!notaDeOrigemNoEnem)
        {
            return null;
        }

        return RecusaDaNotaDeOrigemNoEnemSemPontuacao(admitePontuacao)
            ?? RecusaDaCorrecaoIndependenteComNotaDeOrigemNoEnem(exigeCorrecaoIndependente);
    }

    private static DomainError? RecusaDaNotaDeOrigemNoEnemSemPontuacao(bool admitePontuacao)
    {
        if (admitePontuacao)
        {
            return null;
        }

        return new(
            "TipoEtapaSnapshot.NotaDeOrigemNoEnemSemPontuacao",
            "A cópia congelada do tipo de etapa com nota de origem no ENEM deve admitir compor a nota final.");
    }

    private static DomainError? RecusaDaCorrecaoIndependenteComNotaDeOrigemNoEnem(bool exigeCorrecaoIndependente)
    {
        if (!exigeCorrecaoIndependente)
        {
            return null;
        }

        return new(
            "TipoEtapaSnapshot.CorrecaoIndependenteComNotaDeOrigemNoEnem",
            "A cópia congelada do tipo de etapa com nota de origem no ENEM não pode exigir correção independente: a nota vem do INEP.");
    }

    /// <summary>
    /// NFC na fronteira de congelamento (mesma normalização do payload canônico, HashCanonicalComputer.NormalizeNfc): sem
    /// isso, o mesmo código digitado em forma decomposta aqui e recomposta (NFC) ao serializar no envelope vira dois valores
    /// ordinalmente diferentes depois de um ciclo de retificação descartada — o código congelado muda de representação sem
    /// que o dado mude de significado, e AvaliadorConformidadeLegal, que compara por igualdade ordinal, passa a reportar a
    /// etapa como ausente mesmo com a regra e a etapa usando o "mesmo" código.
    /// </summary>
    private static Result<TipoEtapaSnapshot> CriarComTextoCongelado(
        Guid origemId, string codigo, string nome, CaracteristicasDoTipoDeEtapa caracteristicas)
    {
        string? codigoCongelado = TextoCongelado.Normalizar(codigo);
        string? nomeCongelado = TextoCongelado.Normalizar(nome);
        DomainError? recusa = RecusaDoTextoCongelado(codigoCongelado, nomeCongelado);
        return recusa is not null
            ? Result<TipoEtapaSnapshot>.Failure(recusa)
            : Result<TipoEtapaSnapshot>.Success(new TipoEtapaSnapshot(origemId, codigoCongelado!, nomeCongelado!, caracteristicas));
    }

    /// <summary>
    /// Defesa de decode: um envelope adulterado não pode injetar nulo, controle ou formatação e só falhar depois, na
    /// constraint do Postgres — o VO recusa aqui, na fronteira do domínio.
    /// </summary>
    private static DomainError? RecusaDoTextoCongelado(string? codigo, string? nome)
    {
        if (codigo is null || nome is null || TextoCongelado.TemCaractereInvalido(codigo) || TextoCongelado.TemCaractereInvalido(nome))
        {
            return new(
                "TipoEtapaSnapshot.CaractereInvalido",
                "A cópia congelada do tipo de etapa não pode conter o caractere nulo, de controle ou de formatação, nem caractere que não seja texto.");
        }

        return codigo.Length > FormatoDoCodigo.ComprimentoMaximo || nome.Length > 200
            ? new("TipoEtapaSnapshot.TamanhoInvalido", "A cópia congelada do tipo de etapa excede o tamanho permitido.")
            : null;
    }

    /// <summary>
    /// O mesmo tipo com os sinalizadores relidos do cadastro. Identidade (origem, código,
    /// nome, origem da nota no ENEM) vem deste snapshot, nunca do cadastro: mudar o caráter
    /// da etapa refresca o que o tipo admite, não renomeia o que foi congelado.
    /// </summary>
    /// <remarks>
    /// Passa pelas mesmas regras de <see cref="Criar"/>. Os sinalizadores vêm de uma vista do
    /// cadastro, que já as cumpre; uma recusa aqui é erro de programação, não dado de entrada,
    /// e por isso lança em vez de devolver <c>Result</c>.
    /// </remarks>
    public TipoEtapaSnapshot ComSinalizadores(bool admitePontuacao, bool admiteEliminacao, bool exigeCorrecaoIndependente, bool admiteConferencia)
    {
        Result<TipoEtapaSnapshot> relido = CriarComCaracteristicas(
            OrigemId, Codigo, Nome, new(admitePontuacao, admiteEliminacao, NotaDeOrigemNoEnem, exigeCorrecaoIndependente, admiteConferencia));
        return relido.IsSuccess
            ? relido.Value!
            : throw new ArgumentException(relido.Error!.Message, nameof(admitePontuacao));
    }

    public override string ToString() => Codigo;
}
