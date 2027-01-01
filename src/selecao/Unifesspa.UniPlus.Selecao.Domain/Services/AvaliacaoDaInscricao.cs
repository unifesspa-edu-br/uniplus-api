namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Entities;

using Enums;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using ValueObjects;

/// <summary>
/// Avalia o formulário, as regras de comprovação e as modalidades de concorrência do candidato (ADR-0143).
/// A mesma avaliação atende à consulta, ao rascunho e à pré-visualização do processo.
/// </summary>
/// <remarks>Função pura: não lê nem grava nada, e a mesma entrada dá sempre o mesmo resultado.</remarks>
public static class AvaliacaoDaInscricao
{
    /// <summary>O dado que diz em quais modalidades o candidato concorre.</summary>
    public const string DadoDaModalidade = ModalidadeDoCandidato.Dado;

    /// <summary>O dado que diz em quais modalidades o candidato concorre na 2ª opção de curso.</summary>
    public const string DadoDaModalidadeDaSegundaOpcao = ModalidadeDoCandidato.DadoSegundaOpcao;

    /// <summary>Como a modalidade derivada é gravada: os códigos das modalidades, um por linha, na ordem das ofertadas.</summary>
    public static DefinicaoDaResposta DefinicaoDaModalidade { get; } = new(TipoDoValorDeResposta.Opcao, Multivalorado: true, Identificador: false);

    /// <summary>
    /// Só as modalidades em que o candidato concorre, sem avaliar as regras de comprovação nem os documentos: para
    /// quem avalia a mesma entrada diante da distribuição de vagas de cada oferta e precisa só delas.
    /// </summary>
    public static ModalidadesDeConcorrencia AvaliarModalidades(ConfiguracaoAvaliavel configuracao, EntradaDaAvaliacaoDaInscricao entrada)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(entrada);

        return Modalidades(configuracao, AvaliarFormulario(configuracao, entrada));
    }

    public static Result<ResultadoDaAvaliacaoDaInscricao> Avaliar(ConfiguracaoAvaliavel configuracao, EntradaDaAvaliacaoDaInscricao entrada)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(entrada);

        AvaliacaoFormulario formulario = AvaliarFormulario(configuracao, entrada);

        ExigenciasQueAguardamDados deFasePosterior = entrada.NaFaseDaInscricao
            ? ExigenciasDeFasePosterior.Na(configuracao, entrada.DadosConhecidos)
            : ExigenciasQueAguardamDados.Nenhuma;
        Result<ResultadoDaComprovacao> resultadoDaComprovacao = AvaliarComprovacao(configuracao.RegrasAvaliadas, formulario,
            EnvioDasExigencias.ApresentacoesDeCadaExigencia(configuracao.RegrasAvaliadas.Exigencias(), entrada.Apresentacoes), deFasePosterior);
        return ComporSeResolvida(configuracao, formulario, resultadoDaComprovacao, deFasePosterior);
    }

    /// <summary>A situação de cada documento, por pessoa, sobre um formulário já avaliado.</summary>
    /// <param name="deFasePosterior">As exigências que dependem de um dado que só se conhece em fase posterior.</param>
    /// <param name="exigenciasSemVinculo">As exigências avaliadas sem o vínculo ativo de graduação.</param>
    internal static Result<IReadOnlyList<DocumentoAvaliado>> AvaliarDocumentos(
        RegrasDeComprovacaoDaVersao regras, AvaliacaoFormulario formulario,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes, ExigenciasQueAguardamDados deFasePosterior, IReadOnlySet<Guid>? exigenciasSemVinculo = null)
    {
        Result<ResultadoDaComprovacao> comprovacao = AvaliarComprovacao(regras, formulario, apresentacoes, deFasePosterior, exigenciasSemVinculo);
        return comprovacao.IsFailure
            ? Result<IReadOnlyList<DocumentoAvaliado>>.Failure(comprovacao.Error!)
            : Result<IReadOnlyList<DocumentoAvaliado>>.Success(
                ColetarDocumentos(regras, formulario, comprovacao.Value!, deFasePosterior));
    }

    /// <summary>Avalia as regras de comprovação pelos documentos enviados, com os dados e as ocorrências visíveis do formulário já avaliado.</summary>
    internal static Result<ResultadoDaComprovacao> AvaliarComprovacao(
        RegrasDeComprovacaoDaVersao regras, AvaliacaoFormulario formulario,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> apresentacoes, ExigenciasQueAguardamDados? exigenciasDeFasePosterior = null, IReadOnlySet<Guid>? exigenciasSemVinculo = null) =>
        AvaliadorDaComprovacao.Resolver(regras, formulario.Dados, apresentacoes, OcorrenciasVisiveis(formulario), exigenciasDeFasePosterior, exigenciasSemVinculo);

    /// <summary>Avalia as regras de comprovação pelo critério de quem chama, com os dados e as ocorrências visíveis do formulário já avaliado.</summary>
    internal static Result<ResultadoDaComprovacao> AvaliarComprovacao(
        RegrasDeComprovacaoDaVersao regras, AvaliacaoFormulario formulario, ExigenciaCumprida cumprida,
        ExigenciasQueAguardamDados? exigenciasDeFasePosterior = null, IReadOnlySet<Guid>? exigenciasSemVinculo = null) =>
        AvaliadorDaComprovacao.Resolver(regras, formulario.Dados, cumprida, OcorrenciasVisiveis(formulario), exigenciasDeFasePosterior, exigenciasSemVinculo);

    private static Result<ResultadoDaAvaliacaoDaInscricao> ComporSeResolvida(
        ConfiguracaoAvaliavel configuracao, AvaliacaoFormulario formulario,
        Result<ResultadoDaComprovacao> resultadoDaComprovacao, ExigenciasQueAguardamDados deFasePosterior) =>
        resultadoDaComprovacao.IsFailure
            ? Result<ResultadoDaAvaliacaoDaInscricao>.Failure(resultadoDaComprovacao.Error!)
            : Result<ResultadoDaAvaliacaoDaInscricao>.Success(ComporResultado(configuracao, formulario, resultadoDaComprovacao.Value!, deFasePosterior));

    /// <summary>As ocorrências dos grupos que aparecem para o candidato, com os dados resolvidos de cada uma.</summary>
    internal static Dictionary<string, IReadOnlyList<OcorrenciaDoGrupo>> OcorrenciasVisiveis(AvaliacaoFormulario formulario) =>
        formulario.Grupos.Where(static g => g.Visivel == Ternario.Verdadeiro).ToDictionary(
            static g => g.Codigo,
            static g => (IReadOnlyList<OcorrenciaDoGrupo>)[.. g.Ocorrencias.Select(static o => new OcorrenciaDoGrupo(o.Id, o.Dados))],
            StringComparer.Ordinal);

    private static ResultadoDaAvaliacaoDaInscricao ComporResultado(
        ConfiguracaoAvaliavel configuracao, AvaliacaoFormulario formulario, ResultadoDaComprovacao resultadoDaComprovacao, ExigenciasQueAguardamDados deFasePosterior)
    {
        List<DocumentoAvaliado> documentos = ColetarDocumentos(configuracao.RegrasAvaliadas, formulario, resultadoDaComprovacao, deFasePosterior);
        return new ResultadoDaAvaliacaoDaInscricao(
            formulario,
            Modalidades(configuracao, formulario),
            DocumentosAvaliados(configuracao, formulario, documentos, resultadoDaComprovacao));
    }

    private static List<DocumentoAvaliado> ColetarDocumentos(
        RegrasDeComprovacaoDaVersao regras, AvaliacaoFormulario formulario, ResultadoDaComprovacao comprovacao, ExigenciasQueAguardamDados deFasePosterior) =>
        new ColetorDeDocumentosAvaliados(comprovacao, formulario.Grupos.ToDictionary(static g => g.Codigo, StringComparer.Ordinal), deFasePosterior)
            .Coletar(regras);

    private static DocumentosDaInscricao DocumentosAvaliados(
        ConfiguracaoAvaliavel configuracao, AvaliacaoFormulario formulario, List<DocumentoAvaliado> documentos, ResultadoDaComprovacao resultadoDaComprovacao)
    {
        IReadOnlyList<CodigoDoFormulario> avaliados = CodigosDosFormulariosAvaliados(configuracao);
        return new DocumentosDaInscricao(
            documentos,
            DocumentosAvaliadosDaInscricao.PendenciasDosDocumentos(configuracao, formulario, documentos),
            DocumentosAusentesDaInscricao.Apurar(configuracao.RegrasAvaliadas, resultadoDaComprovacao, avaliados))
        {
            CodigosDosFormulariosAvaliados = avaliados,
        };
    }

    /// <summary>
    /// Só o formulário, sem as regras de comprovação nem os documentos: os dados resolvidos, as páginas, os itens e os grupos.
    /// Para quem avalia uma condição sobre os dados da inscrição e não precisa do resto.
    /// </summary>
    public static AvaliacaoFormulario AvaliarFormulario(ConfiguracaoAvaliavel configuracao, EntradaDaAvaliacaoDaInscricao entrada)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(entrada);

        return AvaliadorFormulario.Avaliar(configuracao.Definicao, DentroDaOferta(configuracao, entrada));
    }

    /// <summary>A entrada do formulário só com as respostas dentro da oferta de valores de cada campo, na raiz e nos grupos.</summary>
    private static EntradaAvaliacaoFormulario DentroDaOferta(ConfiguracaoAvaliavel configuracao, EntradaDaAvaliacaoDaInscricao entrada) =>
        new EntradaAvaliacaoFormulario(
            RespostaDeCampo.DentroDaOferta(entrada.Respostas, configuracao.Ofertas),
            entrada.PaginasConcluidas,
            entrada.DadosConhecidos,
            entrada.Envio,
            entrada.Grupos.ToDictionary(
                static g => g.Key,
                g => (IReadOnlyList<OcorrenciaRespondida>)[.. g.Value.Select(o => o with { Respostas = RespostaDeCampo.DentroDaOferta(o.Respostas, configuracao.Ofertas) })],
                StringComparer.Ordinal))
        { Referencias = entrada.Referencias };

    /// <summary>
    /// O que os formulários avaliados perguntam e de que a avaliação depende, para quem consulta saber
    /// quando a resposta muda a avaliação: os campos alcançados pelas derivações e pelos gatilhos das
    /// exigências — o derivado do sistema, pelos campos de que ele é calculado —, os grupos que os
    /// agregados alcançados somam, os grupos pelos quais as regras de comprovação se repetem, porque incluir
    /// ou tirar um membro muda o que se exige, e o que decide se esses grupos aparecem.
    /// </summary>
    public static DependenciasDaAvaliacao Dependencias(ConfiguracaoAvaliavel configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        DependenciasDaAvaliacao daModalidade = DependenciasDaModalidade(configuracao);
        DependenciasDaAvaliacao dosDocumentos = DependenciasDaInscricao.DependenciasDe(configuracao, new ColetorDeCitacoes(configuracao.Definicao, null).Coletar(configuracao.RegrasAvaliadas.RegrasSemGrupo));
        return new DependenciasDaAvaliacao(
            [.. daModalidade.Dados.Union(dosDocumentos.Dados, StringComparer.Ordinal).Order(StringComparer.Ordinal)],
            [.. daModalidade.Grupos.Union(dosDocumentos.Grupos, StringComparer.Ordinal).Order(StringComparer.Ordinal)]);
    }

    /// <summary>
    /// De que campos e grupos dos formulários avaliados depende o Fator de Atenuação (ADR-0142), só pelo
    /// código: o dado de elegibilidade que o FADA cita — ou, sendo derivado, os campos de que a
    /// derivação depende — e os campos cujos valores são os municípios do FADA, com o que decide se eles
    /// aparecem e são exigidos. O dado é do administrador: nada aqui nomeia código. Sem FADA,
    /// o processo não tem Fator e a lista é vazia.
    /// </summary>
    public static DependenciasDaAvaliacao DependenciasDoFator(ConfiguracaoAvaliavel configuracao, ConfiguracaoDoFada? fada)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        if (fada is null)
        {
            return new DependenciasDaAvaliacao([], []);
        }

        string[] doCandidato = DadosDoFator(configuracao, fada);
        (string Grupo, string Dado)[] deMembro = DadosDeMembroDoFator(configuracao);
        return DependenciasDaInscricao.DependenciasDe(
            configuracao,
            new DependenciasDaInscricao.CitacoesDosGatilhos(doCandidato, deMembro, [.. deMembro.Select(static m => m.Grupo).Distinct(StringComparer.Ordinal)]));
    }

    private static string[] DadosDoFator(ConfiguracaoAvaliavel configuracao, ConfiguracaoDoFada fada) =>
    [
        .. fada.DadoElegibilidadeCodigo is { } elegibilidade ? [elegibilidade] : Array.Empty<string>(),
        .. configuracao.Campos.Where(static c => c.OrigemValores == OrigemValoresColeta.MunicipiosDoFada).Select(static c => c.DadoCodigo),
    ];

    private static (string Grupo, string Dado)[] DadosDeMembroDoFator(ConfiguracaoAvaliavel configuracao) =>
    [
        .. configuracao.Grupos.SelectMany(static g => g.Subitens
            .Where(static s => s.OrigemValores == OrigemValoresColeta.MunicipiosDoFada)
            .Select(s => (Grupo: g.Codigo, Dado: s.DadoCodigo))),
    ];

    /// <summary>
    /// Os derivados do sistema de que a avaliação depende — os únicos que vale apurar antes dela,
    /// porque apurar o resto não muda a conta e pode depender de consulta externa.
    /// </summary>
    public static IReadOnlySet<string> DerivadosDoSistemaCitados(ConfiguracaoAvaliavel configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        IEnumerable<string> alvos = DependenciasDaInscricao.AlvosDoFechamento(configuracao.Definicao, new ColetorDeCitacoes(configuracao.Definicao, null).Coletar(configuracao.RegrasAvaliadas.RegrasSemGrupo));
        if (DerivaAModalidade(configuracao.Definicao))
        {
            alvos = alvos.Append(DadoDaModalidade);
        }

        return DerivadosDoSistemaAlcancados(configuracao, alvos);
    }

    /// <summary>
    /// Os derivados do sistema que os dados citados alcançam, direto ou pelas derivações e pelas condições de exibição do
    /// formulário. A modalidade da 2ª opção fica de fora, porque quem a calcula é a avaliação por opção de curso; entram,
    /// no lugar dela, os derivados de que a modalidade depende, como a UF de residência.
    /// </summary>
    public static IReadOnlySet<string> DerivadosDoSistemaAlcancados(ConfiguracaoAvaliavel configuracao, IEnumerable<string> citados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(citados);

        return DependenciasDaInscricao.PressupostosComAsOpcoesDeCurso(configuracao.Definicao, citados).Where(DerivadosDoSistema.Dependencias.ContainsKey)
            .Except(DerivadosDoSistema.CalculadosPorOpcaoDeCurso, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Os campos e os grupos da inscrição de que dependem os dados citados por uma condição sobre a inscrição, como o
    /// enquadramento da homologação: só eles precisam ser lidos para avaliá-la.
    /// </summary>
    public static DependenciasDaAvaliacao DependenciasDosDadosCitados(ConfiguracaoAvaliavel configuracao, IReadOnlyCollection<string> citados)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(citados);

        return DependenciasDosDadosCitados(configuracao, new DependenciasDaInscricao.CitacoesDosGatilhos(citados, [], []));
    }

    /// <summary>
    /// O mesmo para as citações que incluem dados de membro: também se leem os subitens citados e o que decide se os grupos aparecem.
    /// </summary>
    internal static DependenciasDaAvaliacao DependenciasDosDadosCitados(
        ConfiguracaoAvaliavel configuracao, DependenciasDaInscricao.CitacoesDosGatilhos citacoes)
    {
        IReadOnlySet<string> alvos = DependenciasDaInscricao.AlvosComAsOpcoesDeCurso(
            configuracao.Definicao, DependenciasDaInscricao.AlvosDoFechamento(configuracao.Definicao, citacoes));
        return DependenciasDaInscricao.DependenciasDe(configuracao, citacoes with { DoCandidato = alvos });
    }

    /// <summary>
    /// Os derivados do sistema de que a modalidade deriva — só a modalidade, e não o resto da avaliação —, como a UF e o município
    /// de residência. Vazio quando a configuração não deriva a modalidade.
    /// </summary>
    public static IReadOnlySet<string> DerivadosDoSistemaDaModalidade(ConfiguracaoAvaliavel configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return DerivaAModalidade(configuracao.Definicao)
            ? DependenciasDaInscricao.Fechamento(configuracao.Definicao, [DadoDaModalidade]).Pressupostos.Where(DerivadosDoSistema.Dependencias.ContainsKey).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    private static bool DerivaAModalidade(DefinicaoFormulario definicao) =>
        definicao.Derivacoes.Any(static d => d.CodigoDado == DadoDaModalidade);

    /// <summary>Os campos e os grupos da inscrição de que a modalidade depende.</summary>
    private static DependenciasDaAvaliacao DependenciasDaModalidade(ConfiguracaoAvaliavel configuracao) =>
        DerivaAModalidade(configuracao.Definicao)
            ? DependenciasDaInscricao.DependenciasDe(configuracao, new DependenciasDaInscricao.CitacoesDosGatilhos([DadoDaModalidade], [], []))
            : new DependenciasDaAvaliacao([], []);

    /// <summary>
    /// A avaliação só com o que os formulários avaliados perguntam: as páginas, os itens, os grupos e os
    /// termos deles. Os dados ficam todos, porque a derivação pode citar um dado que outro formulário
    /// coleta. É sobre ela que se decide o veredito: o item obrigatório de outro formulário, como o do
    /// pedido de isenção diante da inscrição, não é pendência.
    /// </summary>
    public static AvaliacaoFormulario DosFormulariosAvaliados(ConfiguracaoAvaliavel configuracao, AvaliacaoFormulario formulario)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(formulario);

        IReadOnlyList<CodigoDoFormulario> formularios = CodigosDosFormulariosAvaliados(configuracao);
        return formulario with
        {
            Paginas = [.. formulario.Paginas.Where(e => DeAlgumFormulario(e.Codigo, formularios))],
            Itens = [.. formulario.Itens.Where(i => DeAlgumFormulario(i.PaginaCodigo, formularios))],
            Grupos = [.. formulario.Grupos.Where(g => DeAlgumFormulario(g.PaginaCodigo, formularios))],
            Termos = [.. formulario.Termos.Where(t => DeAlgumFormulario(t.Codigo, formularios))],
        };
    }

    public static IReadOnlySet<string> CodigosDasPaginasAvaliadas(ConfiguracaoAvaliavel configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return PaginasAvaliadas(configuracao).Select(static e => e.Codigo).ToHashSet(StringComparer.Ordinal);
    }

    internal static IEnumerable<DefinicaoPagina> PaginasAvaliadas(ConfiguracaoAvaliavel configuracao)
    {
        IReadOnlyList<CodigoDoFormulario> formularios = CodigosDosFormulariosAvaliados(configuracao);
        return configuracao.Definicao.Paginas.Where(e => DeAlgumFormulario(e.Codigo, formularios));
    }

    private static IReadOnlyList<CodigoDoFormulario> CodigosDosFormulariosAvaliados(ConfiguracaoAvaliavel configuracao) =>
        [.. configuracao.FormulariosAvaliados.Select(static f => f.Codigo)];

    private static bool DeAlgumFormulario(string codigo, IReadOnlyList<CodigoDoFormulario> formularios) =>
        formularios.Any(formulario => DefinicaoDoProcesso.EhDoFormulario(codigo, formulario));

    private static ModalidadesDeConcorrencia Modalidades(ConfiguracaoAvaliavel configuracao, AvaliacaoFormulario formulario)
    {
        if (!DerivaAModalidade(configuracao.Definicao))
        {
            return ModalidadesDeConcorrencia.SemDerivacao;
        }

        DependenciasDaAvaliacao dependencias = DependenciasDaModalidade(configuracao);
        DadoResolvido modalidade = formulario.Dados.GetValueOrDefault(DadoDaModalidade) ?? DadoResolvido.Indeterminado();
        if (modalidade is not { Estado: EstadoDado.Resolvido, Valor: { } valor })
        {
            return new ModalidadesDeConcorrencia(
                SituacaoDasModalidades.FaltaResponder, [], new PendenciasDaInscricao(configuracao, formulario, dependencias).Apurar(), dependencias);
        }

        return ModalidadesResolvidas(configuracao, dependencias, valor);
    }

    private static ModalidadesDeConcorrencia ModalidadesResolvidas(
        ConfiguracaoAvaliavel configuracao, DependenciasDaAvaliacao dependencias, JsonElement valor)
    {
        Dictionary<string, ModalidadeDeConcorrencia> ofertadas = Ofertadas(configuracao.ModalidadesOfertadas);
        ModalidadeDeConcorrencia[] itens = [.. (RespostaDeCampo.Codigos(valor) ?? [])
            .Where(ofertadas.ContainsKey)
            .Select(c => ofertadas[c])
            .OrderBy(static m => m.Ordem)];

        return new ModalidadesDeConcorrencia(
            itens.Length > 0 ? SituacaoDasModalidades.Concorre : SituacaoDasModalidades.NaoConcorre, itens, [], dependencias);
    }

    /// <summary>
    /// As modalidades ofertadas, pelo código — a mesma modalidade se repete em cada oferta de curso —,
    /// com o nome congelado e a posição na ordem ordinal dos códigos, a mesma em que a publicação
    /// congela o domínio da modalidade.
    /// </summary>
    private static Dictionary<string, ModalidadeDeConcorrencia> Ofertadas(IEnumerable<ModalidadeSelecionada> modalidades) =>
        modalidades
            .GroupBy(static m => m.Codigo, StringComparer.Ordinal)
            .OrderBy(static g => g.Key, StringComparer.Ordinal)
            .Select(static (g, ordem) => new ModalidadeDeConcorrencia(
                g.Key, g.Select(static m => m.Descricao).FirstOrDefault(static d => !string.IsNullOrWhiteSpace(d)) ?? g.Key, ordem))
            .ToDictionary(static m => m.Codigo, StringComparer.Ordinal);

}
