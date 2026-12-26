namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O recurso que a pessoa candidata apresentou num prazo. Há um por inscrição e prazo; cada alteração cria uma versão, e vale a
/// última enviada antes do fim do prazo (UNI-REQ-0272). Nada é alterado nem apagado, e não há desistência.
/// </summary>
public sealed class RecursoApresentado : IForensicEntity
{
    private readonly List<DecisaoContestadaNoRecurso> _decisoes = [];
    private readonly List<VersaoDoRecurso> _versoes = [];

    private RecursoApresentado() { }

    public Guid Id { get; private init; }

    public Guid ProcessoSeletivoId { get; private init; }

    public Guid InscricaoId { get; private init; }

    public Guid PrazoDeRecursoId { get; private init; }

    /// <summary>O último comprovante da inscrição na apresentação: guarda os dados da inscrição sem copiá-los (UNI-REQ-0132).</summary>
    public Guid ComprovanteInscricaoId { get; private init; }

    public DateTimeOffset ApresentadoEm { get; private init; }

    public IReadOnlyList<DecisaoContestadaNoRecurso> Decisoes => _decisoes;

    public IReadOnlyList<VersaoDoRecurso> Versoes => _versoes;

    /// <summary>A última versão enviada, que é a que vale.</summary>
    public VersaoDoRecurso VersaoAtual => _versoes.MaxBy(static versao => versao.Numero)!;

    /// <summary>Apresenta o recurso, com a primeira versão. Recusa fora do prazo e sem decisão contestada, ou com decisão repetida.</summary>
    /// <param name="prazo">O prazo em que se recorre.</param>
    /// <param name="inscricao">A inscrição de quem recorre.</param>
    /// <param name="envio">O que a pessoa enviou, completo.</param>
    /// <param name="agora">O instante lido depois da trava do processo.</param>
    /// <param name="idReservado">O identificador que os documentos enviados antes do recurso já guardam; nulo quando não há documento.</param>
    public static Result<RecursoApresentado> Apresentar(
        PrazoDeRecurso prazo, InscricaoDoRecurso inscricao, EnvioDoRecurso envio, DateTimeOffset agora, Guid? idReservado = null)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(envio);

        FieldError[] recusas = [.. RecusasDoRecursoApresentado.DoPrazo(prazo, agora), .. RecusasDoRecursoApresentado.DasDecisoes(envio.Decisoes, [])];
        if (recusas.Length > 0)
        {
            return Result<RecursoApresentado>.ValidationFailure(recusas);
        }

        RecursoApresentado recurso = Novo(idReservado ?? Guid.CreateVersion7(agora), prazo, inscricao, agora);
        recurso.AcrescentarVersao(inscricao.Numero, envio, agora);
        return Result<RecursoApresentado>.Success(recurso);
    }

    /// <summary>O recurso já conferido, com a primeira versão.</summary>
    /// <exception cref="ArgumentException">O recurso seria recusado por <see cref="Apresentar"/>.</exception>
    public static RecursoApresentado Criar(PrazoDeRecurso prazo, InscricaoDoRecurso inscricao, EnvioDoRecurso envio, DateTimeOffset agora)
    {
        Result<RecursoApresentado> recurso = Apresentar(prazo, inscricao, envio, agora);
        return recurso.IsSuccess ? recurso.Value! : throw new ArgumentException("O recurso não pode ser apresentado.", nameof(envio));
    }

    /// <summary>
    /// Responde a uma nova apresentação no mesmo prazo: com o mesmo conteúdo, devolve a versão já gravada, mesmo depois do prazo; com
    /// outro, recusa, para a pessoa não crer que o texto novo foi gravado.
    /// </summary>
    public Result<VersaoDoRecurso> ApresentarDeNovo(EnvioDoRecurso envio) => JaTem(envio)
        ? Result<VersaoDoRecurso>.Success(VersaoAtual)
        : Result<VersaoDoRecurso>.Failure(new DomainError(
            RecursoErrorCodes.JaApresentado,
            "Você já apresentou recurso neste prazo. Para mudar o conteúdo, altere o recurso enquanto o prazo estiver aberto."));

    /// <summary>Se a alteração parte da última versão; a pessoa precisa ter visto o que vai substituir.</summary>
    public DomainError? RecusaDaPrecondicao(PrecondicaoIfMatch precondicao)
    {
        ArgumentNullException.ThrowIfNull(precondicao);
        if (!precondicao.Presente)
        {
            return new DomainError(RecursoErrorCodes.PrecondicaoRequerida, "Recarregue a página e tente de novo.");
        }

        return precondicao.Casa(VersaoAtual.ETag)
            ? null
            : new DomainError(RecursoErrorCodes.PrecondicaoFalhou, "Recarregue a página para ver a última versão antes de alterar.");
    }

    /// <summary>
    /// Altera o recurso com uma versão nova. O mesmo conteúdo devolve a versão atual, sem criar outra, mesmo depois do prazo. A
    /// alteração pode acrescentar decisão contestada, mas não retirar.
    /// </summary>
    /// <param name="prazo">O prazo deste recurso.</param>
    /// <param name="numeroDaInscricao">O número da inscrição, que o código de verificação cobre.</param>
    /// <param name="envio">O que a pessoa enviou, completo.</param>
    /// <param name="agora">O instante lido depois da trava do processo.</param>
    public Result<VersaoDoRecurso> Alterar(PrazoDeRecurso prazo, string numeroDaInscricao, EnvioDoRecurso envio, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        ArgumentException.ThrowIfNullOrWhiteSpace(numeroDaInscricao);
        ArgumentOutOfRangeException.ThrowIfNotEqual(prazo.Id, PrazoDeRecursoId, nameof(prazo));

        if (JaTem(envio))
        {
            return Result<VersaoDoRecurso>.Success(VersaoAtual);
        }

        FieldError[] recusas = [.. RecusasDoRecursoApresentado.DoPrazo(prazo, agora), .. RecusasDoRecursoApresentado.DasDecisoes(envio.Decisoes, DecisoesAtuais())];
        return recusas.Length > 0
            ? Result<VersaoDoRecurso>.ValidationFailure(recusas)
            : Result<VersaoDoRecurso>.Success(AcrescentarVersao(numeroDaInscricao, envio, agora));
    }

    /// <summary>As decisões que a versão que vale contesta.</summary>
    public IReadOnlyList<DecisaoContestada> DecisoesAtuais() => [.. DecisoesNaVersao(VersaoAtual.Numero)];

    /// <summary>Se o envio traz as mesmas decisões e o mesmo conteúdo da versão que vale.</summary>
    public bool JaTem(EnvioDoRecurso envio)
    {
        ArgumentNullException.ThrowIfNull(envio);
        return DecisoesNaVersao(VersaoAtual.Numero).ToHashSet().SetEquals(envio.Decisoes) && VersaoAtual.Conteudo.Equals(envio.Conteudo);
    }

    /// <summary>As decisões que a versão contesta: as que entraram nela ou antes dela, na ordem em que entraram.</summary>
    public IEnumerable<DecisaoContestada> DecisoesNaVersao(int numero) => _decisoes
        .Where(decisao => decisao.VersaoEmQueEntrou <= numero)
        .OrderBy(static decisao => decisao.VersaoEmQueEntrou).ThenBy(static decisao => decisao.Id)
        .Select(static decisao => decisao.Decisao);

    /// <summary>Recalcula o código de verificação da versão, como faria quem audita o comprovante.</summary>
    public bool IntegridadeConfere(VersaoDoRecurso versao, string numeroDaInscricao)
    {
        ArgumentNullException.ThrowIfNull(versao);
        return versao.IntegridadeConfere(this, numeroDaInscricao);
    }

    private static RecursoApresentado Novo(Guid id, PrazoDeRecurso prazo, InscricaoDoRecurso inscricao, DateTimeOffset agora) => new()
    {
        Id = id,
        ProcessoSeletivoId = prazo.ProcessoSeletivoId,
        InscricaoId = inscricao.Id,
        PrazoDeRecursoId = prazo.Id,
        ComprovanteInscricaoId = inscricao.ComprovanteId,
        ApresentadoEm = agora.ToUniversalTime(),
    };

    private VersaoDoRecurso AcrescentarVersao(string numeroDaInscricao, EnvioDoRecurso envio, DateTimeOffset agora)
    {
        int numero = _versoes.Count == 0 ? 1 : VersaoAtual.Numero + 1;
        HashSet<DecisaoContestada> jaContestadas = [.. _decisoes.Select(static decisao => decisao.Decisao)];
        _decisoes.AddRange(envio.Decisoes.Where(decisao => !jaContestadas.Contains(decisao))
            .Select(decisao => DecisaoContestadaNoRecurso.Nova(this, decisao, numero, agora)));
        VersaoDoRecurso versao = VersaoDoRecurso.Nova(this, numeroDaInscricao, numero, envio.Conteudo, agora);
        _versoes.Add(versao);
        return versao;
    }
}
