namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a pessoa preenche de um formulário para uma convocação, separado do que respondeu na inscrição (ADR-0187): a versão
/// do edital é a da chamada, e não a da inscrição. As respostas e as pessoas valem para a inscrição, e por isso abrem com o
/// que outra convocação já tenha guardado do mesmo formulário; os aceites são só desta convocação.
/// </summary>
public sealed class PreenchimentoDaConvocacao
{
    private const string OQueSeEnvia = "o formulário";

    private readonly Inscricao _inscricao;
    private readonly bool _enviadoEmAlgumaConvocacao;
    private readonly DomainError? _enviadoEmOutraConvocacao;

    private PreenchimentoDaConvocacao(Inscricao inscricao, ConvocacaoDoPreenchimento convocacao, string formularioCodigo,
        FormularioDaInscricao conteudo, IReadOnlyCollection<SituacaoDoPreenchimentoDaConvocacao> situacoes)
    {
        _inscricao = inscricao;
        Convocacao = convocacao;
        FormularioCodigo = formularioCodigo;
        Conteudo = conteudo;
        _enviadoEmAlgumaConvocacao = situacoes.Any(s => s.EnvioDe(formularioCodigo));
        _enviadoEmOutraConvocacao = FormularioEnviadoEmOutraConvocacao.RecusaDoEnvio(convocacao.Id, formularioCodigo, situacoes);
        EnviadoNestaConvocacao = situacoes.Any(s => s.ConvocacaoId == convocacao.Id && s.FormularioCodigo == formularioCodigo
            && s.Situacao == SituacaoDoPreenchimento.Enviado);
    }

    /// <summary>Se esta convocação já enviou o formulário: o que se tentar enviar agora é um novo envio.</summary>
    public bool EnviadoNestaConvocacao { get; }

    public Guid InscricaoId => _inscricao.Id;

    /// <summary>A conta de quem preenche, que é a dona da inscrição.</summary>
    public string ContaId => _inscricao.Titular.ContaId;

    public ConvocacaoDoPreenchimento Convocacao { get; }

    public string FormularioCodigo { get; }

    public FormularioDaInscricao Conteudo { get; private set; }

    /// <summary>O instante do envio aceito nesta chamada; nulo enquanto só se preenche.</summary>
    public DateTimeOffset? EnviadoEm { get; private set; }

    /// <summary>Quem enviou e quando, para o histórico; só existe depois do envio aceito.</summary>
    public AutoriaDoEnvio Autoria => new(InscricaoId, ContaId,
        EnviadoEm ?? throw new InvalidOperationException("O formulário da convocação ainda não foi enviado."));

    /// <param name="inscricao">A inscrição convocada.</param>
    /// <param name="convocacao">A convocação que pede o formulário.</param>
    /// <param name="formularioCodigo">O formulário.</param>
    /// <param name="guardado">O que já está guardado dele. O que a versão da chamada não pergunta fica de fora, sem se apagar.</param>
    /// <param name="situacoes">Em que ponto está cada formulário que a inscrição já preencheu para alguma convocação.</param>
    /// <param name="admitidas">O que o formulário admite como resposta na versão da chamada.</param>
    public static PreenchimentoDaConvocacao Abrir(Inscricao inscricao, ConvocacaoDoPreenchimento convocacao, string formularioCodigo,
        PreenchimentoDoCandidato guardado, IReadOnlyCollection<SituacaoDoPreenchimentoDaConvocacao> situacoes, RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(inscricao);
        ArgumentNullException.ThrowIfNull(convocacao);
        ArgumentException.ThrowIfNullOrWhiteSpace(formularioCodigo);
        ArgumentNullException.ThrowIfNull(guardado);
        ArgumentNullException.ThrowIfNull(situacoes);
        ArgumentNullException.ThrowIfNull(admitidas);

        return new(inscricao, convocacao, formularioCodigo, ConteudoAdmitido(convocacao, guardado, admitidas), situacoes);
    }

    /// <summary>As recusas do rascunho que não dependem das respostas: o prazo e o formulário já enviado.</summary>
    public IReadOnlyList<FieldError> RecusasDoMomento(MomentoDoPreenchimento momento)
    {
        ArgumentNullException.ThrowIfNull(momento);

        return RascunhoDaConvocacao.Recusas(momento.Prazo, _enviadoEmAlgumaConvocacao, momento.Agora, momento.Fuso);
    }

    /// <summary>As recusas do envio que não dependem das respostas: o prazo e o formulário que outra convocação enviou.</summary>
    public IReadOnlyList<FieldError> RecusasDoMomentoDoEnvio(MomentoDoPreenchimento momento)
    {
        return RecusasDoEnvio(momento, _enviadoEmOutraConvocacao);
    }

    /// <summary>A mesma regra para quem só mostra se o envio é aceito, sem abrir o preenchimento.</summary>
    public static IReadOnlyList<FieldError> RecusasDoEnvio(MomentoDoPreenchimento momento, DomainError? enviadoEmOutraConvocacao)
    {
        ArgumentNullException.ThrowIfNull(momento);

        DomainError?[] recusas = [enviadoEmOutraConvocacao, momento.CadastroEmAnalise ? NovoEnvioDuranteAAnalise() : null];
        return [.. momento.RecusasDoPrazo(), .. recusas.OfType<DomainError>().Select(static recusa => new FieldError(null, recusa))];
    }

    // A mensagem chega à própria pessoa e não diz quem está com o cadastro.
    private static DomainError NovoEnvioDuranteAAnalise() => new(
        PreenchimentoDaConvocacaoErrorCodes.CadastroEmAnalise,
        "Seu cadastro está em análise. Não é possível enviar o formulário de novo neste momento.");

    /// <summary>
    /// Guarda as respostas sem enviar. A resposta ausente fica como estava, a nula é retirada, o grupo recebido substitui a
    /// lista de pessoas e os aceites são substituídos. Não cobra obrigatórios, o que é do envio. As recusas do momento e as
    /// das respostas são independentes e saem juntas.
    /// </summary>
    public Result SalvarRascunho(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, MomentoDoPreenchimento momento)
    {
        Result<FormularioDaInscricao> salvo = Conteudo.Salvar(recebido, admitidas, _inscricao.Titular);
        FieldError[] recusas = [.. RecusasDoMomento(momento), .. salvo.Errors];
        if (recusas.Length > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Conteudo = salvo.Value!;
        return Result.Success();
    }

    /// <summary>
    /// Envia o formulário, na primeira vez ou de novo, e emite o comprovante. Só o que a avaliação mostra fica guardado, como no
    /// envio da inscrição. O formulário já enviado se envia de novo, pela mesma convocação, enquanto durar o prazo.
    /// </summary>
    public Result<ComprovanteInscricao> Enviar(
        PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, ApuracaoDoEnvio apuracao, MomentoDoPreenchimento momento)
    {
        ArgumentNullException.ThrowIfNull(recebido);
        ArgumentNullException.ThrowIfNull(admitidas);
        ArgumentNullException.ThrowIfNull(apuracao);
        ArgumentNullException.ThrowIfNull(momento);
        IReadOnlyList<FieldError> recusas = RecusasDoEnvioCompleto(recebido, admitidas, apuracao, momento);
        if (recusas.Count > 0)
        {
            return Result<ComprovanteInscricao>.ValidationFailure(recusas);
        }

        Conteudo = ConteudoEnviado(recebido, admitidas, apuracao);
        EnviadoEm = momento.Agora;
        return Result<ComprovanteInscricao>.Success(EmitirComprovante(apuracao, momento.Agora));
    }

    /// <summary>
    /// As recusas próprias de quem envia, na ordem do envio da inscrição: o CPF, o nome, os documentos e os
    /// aceites. O momento, a forma e o endereço quem chama confere antes.
    /// </summary>
    public IReadOnlyList<FieldError> RecusasDoEnvio(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas,
        ApuracaoDoEnvio apuracao, IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)>? documentosEmVerificacao = null)
    {
        ArgumentNullException.ThrowIfNull(recebido);
        ArgumentNullException.ThrowIfNull(admitidas);
        ArgumentNullException.ThrowIfNull(apuracao);
        IReadOnlyDictionary<string, JsonElement> mescladas = Conteudo.Preenchimento.RespostasAposMesclar(recebido.Respostas);
        return
        [
            .. _inscricao.Titular.RecusasDoCpf(recebido.Respostas),
            .. ConferenciaDosNomesDoTitular.RecusasDoNome(mescladas, admitidas),
            .. ConferenciaDosNomesDoTitular.RecusasDoNomeSocialAoEnviar(mescladas, admitidas),
            .. apuracao.Avaliacao.Documentos.RecusasDosAusentes(documentosEmVerificacao, OQueSeEnvia),
            .. recebido.RecusasDosAceites(admitidas.Termos),
        ];
    }

    // O momento, a forma e o endereço são conferidos aqui para o domínio se proteger de um envio que não passou pela conferência;
    // num envio válido não há recusa.
    private IReadOnlyList<FieldError> RecusasDoEnvioCompleto(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas,
        ApuracaoDoEnvio apuracao, MomentoDoPreenchimento momento) =>
    [
        .. RecusasDoMomentoDoEnvio(momento),
        .. recebido.RecusasDeForma(admitidas),
        .. PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(
            Conteudo.Preenchimento.RecusasDoEnderecoEnviado(recebido.Respostas, admitidas), apuracao.Avaliacao.Formulario),
        .. RecusasDoEnvio(recebido, admitidas, apuracao),
    ];

    // As opções de curso, a idade, a faixa etária e a residência são da inscrição: o formulário da convocação não as leva. Dos
    // dados calculados, só ficam os de cada membro da família, com a própria pessoa.
    private FormularioDaInscricao ConteudoEnviado(PreenchimentoDoCandidato recebido, RespostasAdmitidas admitidas, ApuracaoDoEnvio apuracao)
    {
        MunicipiosConferidos conferidos = apuracao.Municipios ?? MunicipiosConferidos.Nenhum;
        return Conteudo.ComOpcoes(OpcoesDeCursoDaInscricao.Reidratar(null, null))
            .EnviadoComRespostas(recebido.Respostas, admitidas, apuracao.Avaliacao, conferidos)
            .EnviadoComGrupos(recebido.Grupos, admitidas, apuracao.Avaliacao, conferidos)
            .ComAceites(recebido.Aceites)
            .ComDefinicoes(ComAsDosDerivados(admitidas.Definicoes, apuracao.DefinicoesDosDerivados))
            .ComFormulariosDasRespostas(admitidas.Formularios);
    }

    private static Dictionary<string, DefinicaoDaResposta> ComAsDosDerivados(
        IReadOnlyDictionary<string, DefinicaoDaResposta> admitidas, IReadOnlyDictionary<string, DefinicaoDaResposta> dosDerivados)
    {
        Dictionary<string, DefinicaoDaResposta> definicoes = new(admitidas, StringComparer.Ordinal);
        foreach ((string codigo, DefinicaoDaResposta definicao) in dosDerivados)
        {
            definicoes[codigo] = definicao;
        }

        return definicoes;
    }

    private ComprovanteInscricao EmitirComprovante(ApuracaoDoEnvio apuracao, DateTimeOffset instante) =>
        ComprovanteInscricao.EmitirDaConvocacao(InscricaoId,
            _inscricao.Estado.NumeroInscricao ?? throw new InvalidOperationException($"A inscrição convocada {InscricaoId} não tem número."),
            instante, ConteudoDoComprovanteDaConvocacao.Compor(Conteudo, _inscricao.Formulario, apuracao.Avaliacao),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal), apuracao.DocumentosDoComprovante(),
            new ConvocacaoDoComprovante(
                Convocacao.Id, FormularioCodigo, Convocacao.VersaoConfiguracaoId, Convocacao.Modalidade, apuracao.Vinculo));

    private static FormularioDaInscricao ConteudoAdmitido(
        ConvocacaoDoPreenchimento convocacao, PreenchimentoDoCandidato guardado, RespostasAdmitidas admitidas) =>
        FormularioDaInscricao.Reidratar(convocacao.VersaoConfiguracaoId,
            guardado.ComRespostasAdmitidas(admitidas).ComGruposAdmitidos(admitidas),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal), admitidas.Definicoes, admitidas.Formularios);
}
