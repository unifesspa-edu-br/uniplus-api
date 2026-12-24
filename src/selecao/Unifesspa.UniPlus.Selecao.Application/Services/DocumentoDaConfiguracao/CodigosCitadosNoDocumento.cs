namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os códigos que o documento cita em cada cadastro, sem repetição e na ordem em que aparecem: o que a leitura dos cadastros precisa
/// consultar, uma vez por código. O tipo de processo e a localidade são um só código no documento. A regra do catálogo é citada por código e versão, e a citação sem um dos dois não consulta nada.
/// </summary>
internal sealed record CodigosCitadosPorCadastro(
    IReadOnlyList<string> Unidades,
    string? TipoDeProcesso,
    IReadOnlyList<string> TiposFase,
    IReadOnlyList<string> TiposDeBanca,
    IReadOnlyList<string> CategoriasDeDocumento,
    string? Localidade,
    IReadOnlyList<(string Codigo, string Versao)> Regras,
    IReadOnlyList<string> TiposDeAto)
{
    /// <summary>Os códigos dos tipos de etapa que as etapas citam.</summary>
    public IReadOnlyList<string> TiposDeEtapa { get; init; } = [];

    /// <summary>A resolução dos pesos por área do ENEM que a classificação cita; ausente é nulo.</summary>
    public string? ResolucaoDePesos { get; init; }

    /// <summary>Os códigos das ofertas de curso que a distribuição de vagas cita.</summary>
    public IReadOnlyList<string> OfertasDeCurso { get; init; } = [];

    /// <summary>Os códigos das modalidades que a distribuição, o ajuste do quadro e a cascata de remanejamento citam.</summary>
    public IReadOnlyList<string> Modalidades { get; init; } = [];

    /// <summary>Os códigos das referências demográficas que a distribuição cita.</summary>
    public IReadOnlyList<string> ReferenciasDemograficas { get; init; } = [];

    /// <summary>Os códigos das condições de atendimento que o atendimento especializado cita.</summary>
    public IReadOnlyList<string> CondicoesDeAtendimento { get; init; } = [];

    /// <summary>Os códigos dos recursos de acessibilidade que o atendimento especializado cita.</summary>
    public IReadOnlyList<string> RecursosDeAcessibilidade { get; init; } = [];

    /// <summary>Os códigos dos tipos de deficiência que o atendimento especializado cita.</summary>
    public IReadOnlyList<string> TiposDeDeficiencia { get; init; } = [];

    /// <summary>Os códigos dos tipos de documento que as exigências citam.</summary>
    public IReadOnlyList<string> TiposDeDocumento { get; init; } = [];

    /// <summary>O código da base legal do FADA que a declaração cita; ausente é nulo.</summary>
    public string? BaseLegalDoFada { get; init; }

    /// <summary>Os motivos de decisão que o documento cita, cada um pelo código e pelo código do tipo de decisão; o motivo sem um dos dois não consulta nada.</summary>
    public IReadOnlyList<(string Codigo, string TipoDeDecisao)> Motivos { get; init; } = [];

    /// <summary>Os códigos dos dados do candidato que a coleta cita, nos itens, nos cálculos e nas condições.</summary>
    public IReadOnlyList<string> DadosDoCandidato { get; init; } = [];

    /// <summary>As versões de termo que os formulários citam, cada uma pelo código do termo e pelo número da versão; o número ilegível não é citado.</summary>
    public IReadOnlyList<(string Codigo, int Numero)> VersoesDeTermo { get; init; } = [];
}

/// <summary>
/// Junta, nas declarações da identificação, do cronograma e da avaliação, os códigos distintos que o documento cita em cada cadastro: a unidade
/// administradora, as responsáveis pelas fases e as que cuidam das bancas das etapas compartilham o cadastro de unidades, e a
/// regra vem do algoritmo de contagem, da regra de recurso e dos procedimentos. As etapas e a classificação entram pela união com o que elas citam
/// (<see cref="CodigosCitadosNaAvaliacao"/>), e a coleta, pelo que os formulários e os cálculos citam (<see cref="CodigosCitadosNaColeta"/>). Não confere o que cada código é.
/// </summary>
internal static class CodigosCitadosNoDocumento
{
    internal static CodigosCitadosPorCadastro Em(DeclaracoesDoDocumento declaracoes)
    {
        CodigosDaColetaCitados coleta = CodigosCitadosNaColeta.Em(declaracoes);
        BancaNoDocumento[] bancas = [.. Bancas(declaracoes.Fases, declaracoes.Etapas)];

        CodigosDaAvaliacaoCitados avaliacao = CodigosCitadosNaAvaliacao.Em(declaracoes);
        CodigosCitadosPorCadastro unidos = Unir(DaIdentificacaoEDasFases(declaracoes), avaliacao, CodigosCitadosNasVagasENasExigencias.Em(declaracoes));

        return unidos with
        {
            Modalidades = CodigosDistintos.De([.. unidos.Modalidades, .. ModalidadesDasBancas(bancas)]),
            Motivos = MotivosEm(declaracoes),
            DadosDoCandidato = CodigosDistintos.De([.. coleta.DadosDoCandidato, .. DadosDasBancas(bancas), .. avaliacao.DadosDoCandidato]),
            VersoesDeTermo = coleta.VersoesDeTermo,
        };
    }

    // As bancas das fases e das etapas citam modalidades da convocação no mesmo cadastro das vagas, e cada código vale uma vez.
    private static IEnumerable<string> ModalidadesDasBancas(IEnumerable<BancaNoDocumento> bancas) =>
        bancas.SelectMany(static banca => banca.ModalidadesDaConvocacao ?? []);

    private static IEnumerable<BancaNoDocumento> Bancas(IEnumerable<FaseNoDocumento> fases, IEnumerable<EtapaNoDocumento> etapas) =>
        fases.SelectMany(static fase => fase.Bancas).Concat(etapas.SelectMany(static etapa => etapa.Bancas));

    private static IEnumerable<string?> DadosDasBancas(IEnumerable<BancaNoDocumento> bancas) =>
        bancas.SelectMany(static banca => banca.ItensDeConferencia ?? [])
            .SelectMany(static item => CodigosCitadosNaColeta.DasCondicoes(item.Condicoes));

    internal static CodigosCitadosPorCadastro NasExigencias(DeclaracoesDoDocumento declaracoes) =>
        new([], null, [], [], [], null, [], [])
        {
            TiposDeDocumento = CodigosCitadosNasVagasENasExigencias.Em(declaracoes).TiposDeDocumento,
            DadosDoCandidato = CodigosDistintos.De((declaracoes.Exigencias?.Exigencias ?? [])
                .SelectMany(static exigencia => CodigosCitadosNaColeta.DasCondicoes(exigencia.Condicoes))),
        };

    internal static CodigosCitadosPorCadastro NasInclusoes(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, bool mudamAsExigencias = true, IReadOnlyList<MotivoNoDocumento>? publicados = null)
    {
        PartesNovasDaRetificacao novas = PartesNovasDaRetificacao.De(declaracoes, configuracao);
        DeclaracoesDoDocumento partes = new(new(null, null, null, null, null, null, null), novas.Fases) { Etapas = novas.Etapas, Classificacao = SoAOrdemDeAlocacao(declaracoes.Classificacao) };
        CodigosDaAvaliacaoCitados avaliacao = CodigosCitadosNaAvaliacao.Em(partes);
        CodigosCitadosPorCadastro citados = Unir(DaIdentificacaoEDasFases(partes), avaliacao, CodigosCitadosNasVagasENasExigencias.Em(partes with { Vagas = new(null, []) { Preenchimento = declaracoes.Vagas?.Preenchimento } }));
        citados = CitadosPelasBancasDasInclusoes(novas, citados);
        citados = mudamAsExigencias ? Unir(citados, NasExigencias(declaracoes)) : citados;
        CodigosDaColetaCitados coleta = CodigosCitadosNaColeta.Em(partes with { Formularios = novas.FormulariosNovos });
        return ComAsUnidadesDasBancas(citados, declaracoes.Etapas) with
        {
            DadosDoCandidato = CodigosDistintos.De([.. citados.DadosDoCandidato, .. avaliacao.DadosDoCandidato, .. coleta.DadosDoCandidato]),
            VersoesDeTermo = coleta.VersoesDeTermo,
            Modalidades = CodigosDistintos.De([.. citados.Modalidades, .. ModalidadesDasBancas(Bancas(declaracoes.Fases, declaracoes.Etapas))]),
            Motivos = MotivosEm(declaracoes with { MotivosDeDecisao = MudancaNosMotivos.Separar(publicados ?? [], declaracoes.MotivosDeDecisao).Incluidos }),
        };
    }

    // Da classificação, a retificação só troca a versão da ordem de alocação.
    private static ClassificacaoNoDocumento? SoAOrdemDeAlocacao(ClassificacaoNoDocumento? classificacao) =>
        classificacao is null ? null : new(null, null, null, null, classificacao.RegraOrdemAlocacao, null, null);

    private static CodigosCitadosPorCadastro CitadosPelasBancasDasInclusoes(PartesNovasDaRetificacao novas, CodigosCitadosPorCadastro citados)
    {
        BancaNoDocumento[] todas = [.. Bancas([.. novas.Fases, .. novas.FasesComBancasNovas], [.. novas.Etapas, .. novas.EtapasComBancasNovas])];
        BancaNoDocumento[] acrescentadas = [.. Bancas(novas.FasesComBancasNovas, novas.EtapasComBancasNovas)];
        return citados with
        {
            TiposDeBanca = CodigosDistintos.De([.. citados.TiposDeBanca, .. acrescentadas.Select(static banca => banca.TipoBancaCodigo)]),
            CategoriasDeDocumento = CodigosDistintos.De([.. citados.CategoriasDeDocumento, .. acrescentadas.SelectMany(static banca => banca.CategoriasDocumentoCodigos)]),
            DadosDoCandidato = CodigosDistintos.De([.. citados.DadosDoCandidato, .. DadosDasBancas(todas)]),
            Modalidades = CodigosDistintos.De([.. citados.Modalidades, .. ModalidadesDasBancas(todas)]),
        };
    }

    private static CodigosCitadosPorCadastro Unir(CodigosCitadosPorCadastro partes, CodigosCitadosPorCadastro exigencias) => partes with
    {
        TiposDeDocumento = CodigosDistintos.De([.. partes.TiposDeDocumento, .. exigencias.TiposDeDocumento]),
        DadosDoCandidato = CodigosDistintos.De([.. partes.DadosDoCandidato, .. exigencias.DadosDoCandidato]),
    };

    /// <summary>Os pares de código e tipo de decisão dos motivos do documento, sem repetição e na ordem em que aparecem; o motivo com um dos dois ausente não entra.</summary>
    internal static IReadOnlyList<(string Codigo, string TipoDeDecisao)> MotivosEm(DeclaracoesDoDocumento declaracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);

        return
        [
            .. declaracoes.MotivosDeDecisao
                .Where(static motivo => motivo is { Codigo: not null, TipoDeDecisaoCodigo: not null })
                .Select(static motivo => (motivo.Codigo!, motivo.TipoDeDecisaoCodigo!))
                .Distinct(),
        ];
    }

    // A avaliação, as vagas e as exigências citam regras e outros códigos dos mesmos cadastros que as fases, e cada código vale uma vez.
    private static CodigosCitadosPorCadastro Unir(
        CodigosCitadosPorCadastro dasFases, CodigosDaAvaliacaoCitados avaliacao, CodigosDasVagasEDasExigenciasCitados dasVagas) => dasFases with
        {
            TiposDeBanca = CodigosDistintos.De([.. dasFases.TiposDeBanca, .. avaliacao.TiposDeBanca]),
            Regras = [.. dasFases.Regras.Concat(avaliacao.Regras).Concat(dasVagas.Regras).Distinct()],
            TiposDeAto = CodigosDistintos.De([.. dasFases.TiposDeAto, .. avaliacao.TiposDeAto]),
            TiposDeEtapa = avaliacao.TiposDeEtapa,
            ResolucaoDePesos = avaliacao.ResolucaoDePesos,
            OfertasDeCurso = dasVagas.OfertasDeCurso,
            Modalidades = dasVagas.Modalidades,
            ReferenciasDemograficas = dasVagas.ReferenciasDemograficas,
            CondicoesDeAtendimento = dasVagas.CondicoesDeAtendimento,
            RecursosDeAcessibilidade = dasVagas.RecursosDeAcessibilidade,
            TiposDeDeficiencia = dasVagas.TiposDeDeficiencia,
            TiposDeDocumento = dasVagas.TiposDeDocumento,
            BaseLegalDoFada = dasVagas.BaseLegalDoFada,
        };

    private static CodigosCitadosPorCadastro DaIdentificacaoEDasFases(DeclaracoesDoDocumento declaracoes)
    {
        IdentificacaoNoDocumento identificacao = declaracoes.Identificacao;
        FaseNoDocumento[] fases = [.. declaracoes.Fases];
        BancaNoDocumento[] bancas = [.. fases.SelectMany(static fase => fase.Bancas)];

        return new(
            CodigosDistintos.De([identificacao.UnidadeAdministradoraCodigo, .. fases.Select(static fase => fase.Referencias.UnidadeResponsavelCodigo), .. UnidadesDasBancas(declaracoes.Etapas)]),
            identificacao.TipoProcessoCodigo,
            CodigosDistintos.De(fases.Select(static fase => fase.Referencias.TipoFaseCodigo)),
            CodigosDistintos.De(bancas.Select(static banca => banca.TipoBancaCodigo)),
            CodigosDistintos.De(bancas.SelectMany(static banca => banca.CategoriasDocumentoCodigos)),
            identificacao.LocalidadeCodigoIbge,
            CodigosDistintos.DasRegras(ReferenciasDeRegra(identificacao, fases)),
            CodigosDistintos.De(fases.SelectMany(static fase => fase.Publicacoes.Produtos).Select(static produto => produto.AtoCodigo)));
    }

    private static CodigosCitadosPorCadastro ComAsUnidadesDasBancas(CodigosCitadosPorCadastro citados, IEnumerable<EtapaNoDocumento> etapas) =>
        citados with { Unidades = CodigosDistintos.De([.. citados.Unidades, .. UnidadesDasBancas(etapas)]) };

    private static IEnumerable<string?> UnidadesDasBancas(IEnumerable<EtapaNoDocumento> etapas) =>
        etapas.Select(static etapa => etapa.UnidadeDasBancasCodigo);

    private static IEnumerable<ReferenciaDeRegraNoDocumento> ReferenciasDeRegra(IdentificacaoNoDocumento identificacao, FaseNoDocumento[] fases)
    {
        RegraDeRecursoNoDocumento[] regrasDeRecurso = [.. fases.Select(static fase => fase.RegraDeRecurso).OfType<RegraDeRecursoNoDocumento>()];

        return
        [
            .. new[] { identificacao.AlgoritmoContagemPrazo }.OfType<ReferenciaDeRegraNoDocumento>(),
            .. regrasDeRecurso.Select(static regra => regra.Regra),
            .. regrasDeRecurso.SelectMany(static regra => regra.Procedimentos).Select(static procedimento => procedimento.Regra),
        ];
    }
}
