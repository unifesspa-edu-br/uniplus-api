namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text.Json;

using Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// A configuração do processo que a avaliação da inscrição lê — a congelada na versão que a inscrição
/// fixou (UNI-REQ-0084) ou, na pré-visualização, a viva do rascunho: a definição avaliável inteira, a
/// oferta de valores de cada campo, as regras de comprovação, os campos e os grupos que dão o rótulo e a
/// seção do que falta responder, as modalidades que a distribuição de vagas oferta, com o nome
/// congelado de cada uma, e as fases e os formulários, que dizem em que fase cada formulário pergunta.
/// </summary>
public sealed record ConfiguracaoAvaliavel(
    DefinicaoFormulario Definicao,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Ofertas,
    RegrasDeComprovacaoDaVersao RegrasDeComprovacao,
    IReadOnlyCollection<DadoColetado> Campos,
    IReadOnlyCollection<GrupoColetado> Grupos,
    IReadOnlyCollection<ModalidadeSelecionada> ModalidadesOfertadas,
    IReadOnlyCollection<FaseCronograma> Fases,
    IReadOnlyCollection<FormularioProcesso> Formularios)
{
    /// <summary>
    /// Os códigos dos formulários de recurso do processo. Obrigatória: sem ela, o documento do recurso seria pedido a quem não recorre.
    /// </summary>
    public required IReadOnlySet<CodigoDoFormulario> FormulariosDeRecurso { get; init; }

    /// <summary>
    /// As regras de comprovação que a avaliação do candidato considera: saem as dos formulários de recurso.
    /// O grupo sai ou fica com todos os itens.
    /// </summary>
    public RegrasDeComprovacaoDaVersao RegrasAvaliadas => RegrasDeComprovacao.Somente(EhAvaliada);

    /// <summary>
    /// Os formulários que esta avaliação responde: as páginas, as pendências, as dependências e os documentos ausentes são só os
    /// deles. Obrigatória: quem monta a configuração diz o que avalia, porque o esquecimento avaliaria outra fase sem recusa.
    /// </summary>
    public required IReadOnlyList<FormularioProcesso> FormulariosAvaliados { get; init; }

    /// <summary>
    /// Os formulários que o candidato responde para se inscrever, na ordem dos códigos: os obrigatórios ligados a uma fase que
    /// coleta inscrição, pelas fases que a versão congelou.
    /// </summary>
    public IReadOnlyList<FormularioProcesso> FormulariosQueServemAInscricao => FormulariosDaInscricao.Selecionar(Formularios, Fases);

    // O grupo se decide pelo formulário comum dos itens, que a declaração dele exige; sem formulário comum, continua na avaliação.
    private bool EhAvaliada(RegraDeComprovacao regra) =>
        !regra.TentarFormularioComum(out CodigoDoFormulario? formulario)
        || formulario is null
        || !FormulariosDeRecurso.Contains(formulario);
}

/// <summary>
/// O que o candidato respondeu e o que se sabe dele de fora do formulário: as respostas e os grupos;
/// os dados já conhecidos — os pressupostos e os derivados do sistema que se conseguiu apurar —; e as
/// páginas dadas como concluídas, que decidem se o opcional em branco é não informado; e o instante
/// em que as respostas são gravadas, de que dependem os limites de data relativos a ele — nulo na
/// pré-visualização, que não grava. <see cref="NaFaseDaInscricao"/> diz que quem avalia é o candidato,
/// na fase da inscrição: o que só se conhece numa fase posterior não decide documento nenhum. A
/// pré-visualização simula o perfil inteiro, e por isso não o diz. <see cref="Apresentacoes"/> são os
/// documentos que o candidato enviou e foram confirmados, por exigência (<c>DocumentoExigido.Id</c>).
/// </summary>
public sealed record EntradaDaAvaliacaoDaInscricao(
    IReadOnlyDictionary<string, JsonElement> Respostas,
    IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaRespondida>> Grupos,
    IReadOnlyDictionary<string, DadoResolvido> DadosConhecidos,
    IReadOnlySet<string> PaginasConcluidas,
    EnvioDasRespostas? Envio,
    IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Apresentacoes,
    bool NaFaseDaInscricao = false)
{
    public IReadOnlyDictionary<string, DateOnly> Referencias { get; init; } = System.Collections.Frozen.FrozenDictionary<string, DateOnly>.Empty;

    /// <summary>Sem documento enviado: o rascunho que ainda não tem arquivo, a pré-visualização e o salvamento.</summary>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> SemApresentacoes { get; } =
        new Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>();

    /// <summary>
    /// Monta a entrada entregando às regras o município sempre pelo código. A inscrição enviada guarda o município com o
    /// nome conferido, e as regras comparam o código como texto: por aqui o objeto gravado nunca chega a elas, nas
    /// respostas, nos subitens de grupo nem nos dados já conhecidos.
    /// </summary>
    /// <param name="definicoes">A definição de cada resposta e de cada dado conhecido, pelo código do dado; diz quais são município.</param>
    public static EntradaDaAvaliacaoDaInscricao Montar(
        IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, EntradaDaAvaliacaoDaInscricao entrada)
    {
        ArgumentNullException.ThrowIfNull(definicoes);
        ArgumentNullException.ThrowIfNull(entrada);
        ArgumentNullException.ThrowIfNull(entrada.Respostas, nameof(entrada));
        ArgumentNullException.ThrowIfNull(entrada.Grupos, nameof(entrada));
        ArgumentNullException.ThrowIfNull(entrada.DadosConhecidos, nameof(entrada));
        return entrada with
        {
            Respostas = ComoCodigos(definicoes, entrada.Respostas),
            Grupos = entrada.Grupos.ToDictionary(static g => g.Key,
                g => (IReadOnlyList<OcorrenciaRespondida>)[.. g.Value.Select(o => o with { Respostas = ComoCodigos(definicoes, o.Respostas) })], StringComparer.Ordinal),
            DadosConhecidos = entrada.DadosConhecidos.ToDictionary(static f => f.Key,
                f => ComoCodigo(definicoes, f.Key, f.Value), StringComparer.Ordinal),
        };
    }

    private static Dictionary<string, JsonElement> ComoCodigos(
        IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, IReadOnlyDictionary<string, JsonElement> valores) =>
        valores.ToDictionary(static v => v.Key,
            v => EhMunicipio(definicoes, v.Key) ? ValorDeMunicipio.ComoCodigo(v.Value) : v.Value, StringComparer.Ordinal);

    private static DadoResolvido ComoCodigo(IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, string codigo, DadoResolvido dado) =>
        EhMunicipio(definicoes, codigo) && dado is { Estado: EstadoDado.Resolvido, Valor: { } valor }
            ? DadoResolvido.Resolvido(ValorDeMunicipio.ComoCodigo(valor)) : dado;

    private static bool EhMunicipio(IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes, string codigo) =>
        definicoes.TryGetValue(codigo, out DefinicaoDaResposta? definicao) && definicao.EhMunicipio;

}

/// <summary>
/// O resultado de uma avaliação só: a do formulário, a de cada exigência diante do candidato
/// e as modalidades em que ele concorre.
/// </summary>
/// <remarks>
/// Com duas opções de curso, o formulário e os documentos são avaliados sobre a união das distribuições
/// das duas ofertas, e as modalidades, por opção: <see cref="Modalidades"/> é a da 1ª e
/// <see cref="ModalidadesSegundaOpcao"/> a da 2ª — nula quando a inscrição não declara a 2ª.
/// </remarks>
public sealed record ResultadoDaAvaliacaoDaInscricao(
    AvaliacaoFormulario Formulario,
    ModalidadesDeConcorrencia Modalidades,
    DocumentosDaInscricao Documentos,
    ModalidadesDeConcorrencia? ModalidadesSegundaOpcao = null);

/// <summary>
/// Os documentos que o edital exige do candidato (UNI-REQ-0069, UNI-REQ-0077): cada regra de documento com
/// a situação dela diante das respostas e dos documentos enviados, e, por fase, o que falta responder
/// para saber se as exigências daquela fase que podem ser exigidas se aplicam. A fase sem pendência não
/// tem entrada. <see cref="Ausentes"/> são os documentos obrigatórios dos formulários avaliados que ainda faltam,
/// decididos pela situação da regra de comprovação (UNI-REQ-0028).
/// </summary>
public sealed record DocumentosDaInscricao(
    IReadOnlyList<DocumentoAvaliado> Itens,
    IReadOnlyDictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>> PendenciasPorFase,
    IReadOnlyList<DocumentoAusente> Ausentes)
{
    /// <summary>Os códigos dos formulários avaliados; só as exigências ligadas a eles entram nas ausências.</summary>
    public IReadOnlyList<CodigoDoFormulario> CodigosDosFormulariosAvaliados { get; init; } = [];

    /// <summary>Os documentos que as exigências dos formulários avaliados pedem.</summary>
    public IEnumerable<DocumentoAvaliado> DosFormulariosAvaliados =>
        Itens.Where(d => CodigosDosFormulariosAvaliados.Contains(d.Documento.FormularioCodigo));

    /// <summary>Cada ausência obrigatória recusa o envio; arquivo ainda em verificação pede espera (UNI-REQ-0028).</summary>
    /// <param name="oQueSeEnvia">Completa o pedido de espera: o que a pessoa está tentando enviar.</param>
    public IEnumerable<FieldError> RecusasDosAusentes(
        IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)>? emVerificacao = null, string oQueSeEnvia = "a inscrição") =>
        Ausentes.Select(ausente => RecusaDoAusente(ausente, emVerificacao, oQueSeEnvia));

    private static FieldError RecusaDoAusente(
        DocumentoAusente ausente, IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)>? emVerificacao, string oQueSeEnvia)
    {
        string campo = CampoDoDocumento(ausente.Alternativas[0].Id, ausente.OcorrenciaId);
        return new FieldError(campo, emVerificacao is not null && ausente.Alternativas.Any(d => emVerificacao.Contains((d.Id, ausente.OcorrenciaId)))
            ? new DomainError(InscricaoErrorCodes.DocumentoObrigatorioEmVerificacao,
                $"Aguarde a verificação completa dos documentos obrigatórios para enviar {oQueSeEnvia}.")
            : RecusaDaFalta(ausente));
    }

    /// <summary>O campo com que uma recusa aponta o documento de uma exigência e, quando ela é por pessoa, a pessoa.</summary>
    internal static string CampoDoDocumento(Guid exigenciaId, string? ocorrenciaId) =>
        $"documentos.{exigenciaId}" + (ocorrenciaId is null ? string.Empty : $".{ocorrenciaId}");

    private static DomainError RecusaDaFalta(DocumentoAusente ausente)
    {
        string nomes = string.Join(" ou ", ausente.Alternativas.Select(static d => d.TipoDocumentoNome));
        return new DomainError(InscricaoErrorCodes.DocumentoObrigatorioAusente, ausente.Alternativas.Count == 1
            ? $"Envie o documento obrigatório: {nomes}."
            : $"Envie os documentos obrigatórios conforme o edital: {nomes}.");
    }
}

/// <summary>
/// Um documento obrigatório que falta: a exigência, ou as alternativas de um grupo "um ou outro" de que
/// nenhuma foi atendida, e a ocorrência do grupo repetível a que a falta se refere.
/// </summary>
public sealed record DocumentoAusente(IReadOnlyList<DocumentoExigido> Alternativas, string? OcorrenciaId)
{
    /// <summary>Se anexar uma só das alternativas atende o que falta.</summary>
    public bool UmaBasta { get; init; }
}

/// <summary>
/// As modalidades em que o candidato concorre (UNI-REQ-0076). <see cref="Derivada"/> diz se a
/// configuração deriva a modalidade; sem derivação não há situação, item, pendência nem dependência.
/// <see cref="Dependencias"/> são os campos e os grupos dos formulários avaliados de que a modalidade depende: é
/// neles que o candidato confere as respostas quando não concorre a nenhuma.
/// </summary>
public sealed record ModalidadesDeConcorrencia(
    SituacaoDasModalidades? Situacao,
    IReadOnlyList<ModalidadeDeConcorrencia> Itens,
    IReadOnlyList<PendenciaDaAvaliacao> Pendencias,
    DependenciasDaAvaliacao Dependencias)
{
    public bool Derivada => Situacao.HasValue;

    public static ModalidadesDeConcorrencia SemDerivacao { get; } = new(null, [], [], new DependenciasDaAvaliacao([], []));

    public DadoResolvido ComoDadoDasRegras() => Situacao switch
    {
        null => DadoResolvido.NaoInformado(),
        SituacaoDasModalidades.FaltaResponder => DadoResolvido.Indeterminado(),
        _ => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(Itens.Select(static m => m.Codigo))),
    };
}

/// <summary>Uma modalidade em que o candidato concorre: o código, o nome congelado e a posição na ordem das ofertadas.</summary>
public sealed record ModalidadeDeConcorrencia(string Codigo, string Nome, int Ordem);

/// <summary>
/// Uma resposta que falta para fechar a avaliação: o campo — ou o grupo — que o formulário pergunta,
/// com o rótulo e a seção em que ele está.
/// </summary>
public sealed record PendenciaDaAvaliacao(string DadoCodigo, string Rotulo, string? SecaoCodigo);

/// <summary>
/// O documento diante do candidato, sua situação e os grupos de comprovação que o contêm.
/// A dispensa indica que um grupo atendido não precisa desse documento para ser cumprido.
/// </summary>
public sealed record DocumentoAvaliado(
    DocumentoExigido Documento,
    SituacaoDoDocumento Situacao,
    string? GrupoCodigo,
    string? OcorrenciaId,
    IReadOnlyList<GrupoDeComprovacao> Grupos,
    string? GrupoDoFormularioParaRepeticao,
    int QuantidadeMinima = RegraDeComprovacao.QuantidadeMinimaPadrao,
    bool DispensadoPeloGrupo = false)
{
    /// <summary>A exigência cujo arquivo esta usa; nula quando ela recebe o próprio envio.</summary>
    public DocumentoExigido? ExigenciaDeEnvio { get; init; }

    public DocumentoExigido QueRecebeOArquivo => ExigenciaDeEnvio ?? Documento;

    /// <summary>
    /// A dispensa só vale enquanto não se sabe quem são as pessoas de um grupo do formulário: informadas, o conjunto pode
    /// deixar de estar atendido. Quem pergunta durante o preenchimento trata o documento como ainda pendente.
    /// </summary>
    public bool DispensaAguardaPessoas { get; init; }
}

/// <summary>
/// Grupo que exige todos os itens ou uma quantidade mínima, com repetição e consequência quando declaradas.
/// </summary>
public sealed record GrupoDeComprovacao(Guid GrupoId, FormaDeComprovacao Forma, int? Minimo, string? GrupoDoFormularioParaRepeticao, string? ConsequenciaDoDescumprimento = null);

/// <summary>
/// Os códigos que o formulário pergunta e de que a avaliação depende: os campos — os subitens de grupo
/// como <c>GRUPO.DADO</c> — e os grupos cujas ocorrências mudam a avaliação. Só códigos, nunca regra.
/// </summary>
public sealed record DependenciasDaAvaliacao(IReadOnlyList<string> Dados, IReadOnlyList<string> Grupos);
