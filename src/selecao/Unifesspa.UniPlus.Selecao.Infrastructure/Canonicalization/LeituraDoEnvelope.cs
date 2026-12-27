namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê, na ordem do envelope, cada bloco pela classe de leitura do seu assunto e entrega os blocos
/// ainda sem conferir a coerência entre eles. O primeiro desvio fica no <see cref="LeitorEnvelope"/>.
/// </summary>
internal static class LeituraDoEnvelope
{
    /// <summary>
    /// Lê todos os blocos do envelope.
    /// </summary>
    /// <param name="leitor">O leitor que acumula o primeiro erro.</param>
    /// <param name="payload">O objeto canônico já parseado.</param>
    /// <param name="temRetificacao">Se o envelope carrega o bloco de retificação.</param>
    /// <returns>Os blocos lidos, ou nulo quando a leitura falhou.</returns>
    internal static BlocosDoEnvelope? Ler(LeitorEnvelope leitor, JsonObject payload, bool temRetificacao)
    {
        BlocosDaConfiguracao configuracao = LerConfiguracao(leitor, payload);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.CronogramaFases);
        BlocosDosDocumentos documentos = LerDocumentos(leitor, payload, cronograma);
        BlocosDaPublicacao publicacao = LerPublicacao(leitor, payload, configuracao);
        RetificacaoDoEdital? retificacao = temRetificacao
            ? LeituraDaRetificacao.LerRetificacao(leitor, payload, configuracao.CronogramaFases, configuracao.Etapas)
            : null;
        if (leitor.Falhou)
        {
            return null;
        }

        return LerColetaEComprovacao(leitor, payload, configuracao, documentos, publicacao, retificacao, cronograma);
    }

    private static BlocosDoEnvelope? LerColetaEComprovacao(
        LeitorEnvelope leitor, JsonObject payload, BlocosDaConfiguracao configuracao, BlocosDosDocumentos documentos,
        BlocosDaPublicacao publicacao, RetificacaoDoEdital? retificacao, CronogramaDoProcesso cronograma)
    {
        Dictionary<Guid, DocumentoExigido> exigenciasPorId = IndexarExigenciasPorId(leitor, documentos.DocumentosExigidos);
        if (leitor.Falhou)
        {
            return null;
        }

        IReadOnlyList<RegraDeComprovacao> regrasSemGrupo = LeituraDasRegrasDeComprovacao.LerRegrasDeComprovacao(leitor, payload, exigenciasPorId);
        if (leitor.Falhou)
        {
            return null;
        }

        BlocosDeColeta coleta = LerColeta(leitor, payload, configuracao, new FormulariosDoDocumento(documentos.Formularios, cronograma));
        return leitor.Falhou ? null : new BlocosDoEnvelope(configuracao, documentos, publicacao, retificacao, regrasSemGrupo, coleta);
    }

    private static BlocosDaConfiguracao LerConfiguracao(LeitorEnvelope leitor, JsonObject payload)
    {
        string nome = LeituraDoEdital.LerNome(leitor, payload);
        LeituraDoEdital.LerTipoProcesso(leitor, payload);

        DadosEdital? dados = LeituraDoEdital.LerDadosEdital(leitor, payload, out string hashDocumento);
        BlocosDaConfiguracao configuracao = LerConfiguracaoDoProcesso(leitor, payload, dados, hashDocumento, [], []);
        ChavesNoEnvelope.ExigirUnicas(leitor,
            configuracao.Etapas.SelectMany(static etapa => etapa.Bancas.Select(static banca => banca.Chave))
                .Concat(configuracao.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas.Select(static banca => banca.Chave))),
            "$.bancas");
        LeituraDoEdital.LerIdentidadesUnidade(leitor, payload);
        return configuracao with { Nome = nome };
    }

    private static BlocosDaConfiguracao LerConfiguracaoDoProcesso(
        LeitorEnvelope leitor, JsonObject payload, DadosEdital? dados, string hashDocumento, List<ConferenciaDaBancaDeclarada> conferenciasDasFases, List<ConferenciaDaBancaDeclarada> conferenciasDasEtapas) => LerClassificacaoECronograma(leitor, payload, conferenciasDasFases, new()
        {
            Dados = dados,
            HashDocumento = hashDocumento,
            MotivosDeDecisao = LeituraDosMotivosDeDecisao.Ler(leitor, payload),
            Etapas = LeituraDasEtapas.LerEtapas(leitor, payload, conferenciasDasEtapas),
            ConferenciasDasEtapas = conferenciasDasEtapas,
            Distribuicao = LeituraDasVagas.LerDistribuicao(leitor, payload),
            Atendimento = LeituraDoAtendimento.LerAtendimento(leitor, payload),
            Fada = LeituraDoFada.LerFada(leitor, payload),
            Cascata = LerCascata(leitor, payload),
            Preenchimento = LerPreenchimento(leitor, payload),
            Desempate = [],
            Classificacao = null,
            CronogramaFases = [],
        });

    private static BlocosDaConfiguracao LerClassificacaoECronograma(
        LeitorEnvelope leitor, JsonObject payload, List<ConferenciaDaBancaDeclarada> conferenciasDasFases, BlocosDaConfiguracao configuracao) => configuracao with
        {
            Desempate = LeituraDoDesempate.LerCriteriosDesempate(leitor, payload),
            Classificacao = LeituraDaClassificacao.LerClassificacao(leitor, payload),
            CronogramaFases = LeituraDoCronograma.LerCronogramaFases(leitor, payload, conferenciasDasFases),
            ConferenciasDasFases = conferenciasDasFases,
        };

    private static ConfiguracaoCascataRemanejamento? LerCascata(LeitorEnvelope leitor, JsonObject payload) =>
        VersoesDoEnvelope.GuardaOPreenchimentoDasVagas(leitor.SchemaVersion) ? null : LeituraDaCascata.LerCascataRemanejamento(leitor, payload);

    private static PreenchimentoDasVagas? LerPreenchimento(LeitorEnvelope leitor, JsonObject payload) =>
        VersoesDoEnvelope.GuardaOPreenchimentoDasVagas(leitor.SchemaVersion) ? LeituraDoPreenchimentoPublicado.Ler(leitor, payload) : null;

    private static BlocosDosDocumentos LerDocumentos(LeitorEnvelope leitor, JsonObject payload, CronogramaDoProcesso cronograma)
    {
        (ResultadoConformidade?, IReadOnlyList<DocumentoExigido>, ReferenciaTemporalDados?, IReadOnlyDictionary<string, MetadadoDadoCongelado>?) exigencias =
            LeituraDosDocumentosExigidos.LerDocumentosExigidos(leitor, payload);
        (IReadOnlyList<FormularioProcesso>, IReadOnlyList<TermoExigidoFormulario>) formularios = LeituraDosFormularios.LerFormularios(leitor, payload, cronograma);
        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas = LeituraDasDatasDeReferencia.Ler(leitor, payload);
        IReadOnlyList<FormulariosDonosDosDadosCalculados.DonoDoDado> donos = LeituraDosDonosDosDadosCalculados.Ler(leitor, payload);
        return MontarDocumentos(exigencias, formularios, datas, donos) with { ModelosDasExigencias = LeituraDoModeloDaExigencia.Ler(leitor, payload) };
    }

    private static BlocosDosDocumentos MontarDocumentos(
        (ResultadoConformidade? Conformidade, IReadOnlyList<DocumentoExigido> Documentos, ReferenciaTemporalDados? ReferenciaTemporal,
            IReadOnlyDictionary<string, MetadadoDadoCongelado>? Metadados) exigencias,
        (IReadOnlyList<FormularioProcesso> Formularios, IReadOnlyList<TermoExigidoFormulario> Termos) formularios,
        IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas,
        IReadOnlyList<FormulariosDonosDosDadosCalculados.DonoDoDado> donos) => new()
        {
            Conformidade = exigencias.Conformidade,
            DocumentosExigidos = exigencias.Documentos,
            ReferenciaTemporalDados = exigencias.ReferenciaTemporal,
            MetadadosDadosCongelados = exigencias.Metadados,
            Formularios = formularios.Formularios,
            TermosExigidos = formularios.Termos,
            DatasDeReferenciaDosDados = datas,
            DonosDosDadosCalculados = donos,
        };

    private static BlocosDaPublicacao LerPublicacao(LeitorEnvelope leitor, JsonObject payload, BlocosDaConfiguracao configuracao)
    {
        (ConfiguracaoDivulgacao? divulgacao, string? regraDoNomeAbreviado, ConfiguracaoTaxaInscricao? taxa) = LerDivulgacaoETaxa(leitor, payload);
        (LocalidadeRegente? localidade, string? fusoHorario) = LeituraDoCalendario.LerLocalidade(leitor, payload);
        return new BlocosDaPublicacao
        {
            Divulgacao = divulgacao,
            RegraDoNomeAbreviado = regraDoNomeAbreviado,
            TaxaInscricao = taxa,
            Localidade = localidade,
            FusoHorario = fusoHorario,
            OpcoesDeCurso = LeituraDasOpcoesDeCurso.Ler(leitor, payload),
            AlgoritmoContagemPrazo = LeituraDoCalendario.LerAlgoritmoContagemPrazo(leitor, payload),
            CalendarioDiasUteis = LeituraDoCalendario.LerCalendarioDiasUteis(leitor, payload, configuracao.CronogramaFases, configuracao.Etapas),
            IdentificadorLegivel = LeituraDoEdital.LerIdentificadorLegivel(leitor, payload),
            TipoDeAtoDeReferenciaDaAnalise = LeituraDoEdital.LerTipoDeAtoDeReferenciaDaAnalise(leitor, payload),
        };
    }

    private static (ConfiguracaoDivulgacao? Divulgacao, string? RegraDoNomeAbreviado, ConfiguracaoTaxaInscricao? Taxa) LerDivulgacaoETaxa(
        LeitorEnvelope leitor, JsonObject payload)
    {
        (ConfiguracaoDivulgacao? divulgacao, string? regraDoNomeAbreviado) = LeituraDaDivulgacaoETaxa.LerDivulgacao(leitor, payload);
        return (divulgacao, regraDoNomeAbreviado, LeituraDaDivulgacaoETaxa.LerTaxaInscricao(leitor, payload));
    }

    private static BlocosDeColeta LerColeta(
        LeitorEnvelope leitor, JsonObject payload, BlocosDaConfiguracao configuracao, FormulariosDoDocumento formularios)
    {
        (IReadOnlyList<DadoColetado> dados, Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores) =
            LeituraDosDados.LerDadosColetados(leitor, payload, formularios);
        List<DefinicaoAgregado> agregados = [];
        IReadOnlyList<GrupoColetado> grupos = leitor.Falhou
            ? []
            : LeituraDosGrupos.LerGruposColetados(leitor, payload, valores, agregados, formularios);
        return LerDerivacaoEApresentacao(leitor, payload, configuracao, dados, valores, grupos, agregados);
    }

    private static BlocosDeColeta LerDerivacaoEApresentacao(
        LeitorEnvelope leitor, JsonObject payload, BlocosDaConfiguracao configuracao, IReadOnlyList<DadoColetado> dados,
        Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valores, IReadOnlyList<GrupoColetado> grupos,
        List<DefinicaoAgregado> agregados) => new()
        {
            OpcoesDosDados = OpcoesDosDadosNoEnvelope.Ler(leitor, payload),
            DadosColetados = dados,
            ValoresSelecionaveis = valores,
            GruposColetados = grupos,
            AgregadosDosGrupos = agregados,
            RegrasDerivacao = LeituraDaDerivacao.LerRegrasDerivacao(leitor, payload),
            VersaoInterpretador = leitor.TextoNaoVazio(payload, "versaoDasRegrasDeCalculo", "$"),
            ApresentacaoDosPressupostos = LeituraDoEdital.LerApresentacaoDosPressupostos(leitor, payload),
            TiposDeAtoCongelados = LeituraDosTiposDeAto.LerTiposDeAto(leitor, payload, configuracao.CronogramaFases, configuracao.Etapas),
            DadosDerivadosCongelados = LeituraDosDadosDerivados.LerDadosDerivados(leitor, payload),
        };

    /// <summary>
    /// O bloco de exigências nunca repete <c>exigenciaId</c> quando produzido por um encoder real, mas
    /// um envelope adulterado poderia. Sem esta checagem, o dicionário lançaria exceção (500) em vez
    /// de recusar o envelope como malformado.
    /// </summary>
    private static Dictionary<Guid, DocumentoExigido> IndexarExigenciasPorId(
        LeitorEnvelope leitor, IReadOnlyList<DocumentoExigido> documentosExigidos)
    {
        List<Guid> duplicados = [.. documentosExigidos
            .GroupBy(static d => d.Id)
            .Where(static grupo => grupo.Count() > 1)
            .Select(static grupo => grupo.Key)];

        return duplicados.Count > 0
            ? leitor.Recusar<Dictionary<Guid, DocumentoExigido>>(
                "'documentosExigidos.exigencias': um identificador de exigência aparece mais de uma vez.") ?? []
            : documentosExigidos.ToDictionary(static d => d.Id);
    }
}
