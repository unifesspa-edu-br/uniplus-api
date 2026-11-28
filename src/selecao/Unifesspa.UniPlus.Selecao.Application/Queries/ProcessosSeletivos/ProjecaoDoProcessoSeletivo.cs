namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.CadastroDeReserva;
using Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Domain.ProcessosSeletivos.Manifestacao;
using Domain.ProcessosSeletivos.ProvaPresencial;
using Domain.ValueObjects;

using DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// Projeta o agregado do processo seletivo para o contrato REST de leitura. Cada bloco é montado pela
/// projeção do seu assunto; aqui ficam a composição e o que não pertence a nenhum deles: identificação,
/// tipo do processo, unidade administradora, localidade, divulgação e taxa de inscrição.
/// </summary>
internal static class ProjecaoDoProcessoSeletivo
{
    internal static ProcessoSeletivoDto Projetar(ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) => new(
        processo.Id, processo.Nome, processo.IdentificadorLegivel?.Valor, ProjetarTipoDoProcesso(processo), CodigoComRotulo<SituacaoDoProcessoSeletivo>.De(processo.Situacao), CodigoComRotulo<OrigemCandidatos>.De(processo.OrigemCandidatos),
        ProjetarUnidadeAdministradora(processo), ProjetarLocalidade(processo),
        ProjecaoDaEtapaDoProcesso.ProjetarEtapas(processo),
        ProjecaoDasVagas.ProjetarAtendimento(processo.AtendimentoEspecializado), ProjecaoDasVagas.ProjetarDistribuicoes(processo, quantidades),
        ProjecaoDasVagas.ProjetarFada(processo.Fada), processo.AplicaFada,
        processo.NumeroDeOpcoesDeCurso is { } opcoesDeCurso ? new OpcoesDeCursoDto(opcoesDeCurso) : null,
        ProjetarProvaPresencial(processo.ProvaPresencial), ProjetarImportacaoDoResultado(processo.ImportacaoDoResultado), ProjetarCadastroDeReserva(processo.CadastroDeReserva),
        ProjetarManifestacaoDeInteresse(processo.ManifestacaoDeInteresse), ProjecaoDasVagas.ProjetarCascata(processo.Cascata),
        ProjecaoDaClassificacao.ProjetarCriteriosDeDesempate(processo, quantidades), ProjecaoDaClassificacao.Projetar(processo),
        ProjecaoDaFaseDoCronograma.ProjetarCronograma(processo, quantidades),
        ProjecaoDaColeta.ProjetarDocumentosExigidos(processo, quantidades), ProjecaoDaColeta.ProjetarRegrasDeComprovacaoSemGrupo(processo, quantidades),
        ProjecaoDaColeta.ProjetarReferenciaTemporal(processo.ReferenciaTemporalFatos), ProjecaoDaColeta.ProjetarDerivacoes(processo, quantidades),
        ProjecaoDaColeta.ProjetarFormularios(processo, quantidades), ProjecaoDaColeta.ProjetarOpcoesDeclaradas(processo),
        ProjetarDivulgacao(processo.ConfiguracaoDivulgacao), ProjetarTaxaDeInscricao(processo.ConfiguracaoTaxaInscricao),
        processo.AlgoritmoContagemPrazo is { } algoritmo ? Referencia(algoritmo) : null, processo.CreatedAt);

    /// <summary>
    /// Só a identificação do processo, com a localidade informada: o que quem não configura recebe. A montagem é por inclusão:
    /// campo novo do contrato nasce vazio aqui até alguém decidir expô-lo. Não depende do catálogo nem do envelope.
    /// </summary>
    internal static ProcessoSeletivoDto ProjetarIdentificacao(ProcessoSeletivo processo, LocalidadeRegenteDto localidade) => new(
        processo.Id, processo.Nome, IdentificadorLegivel: null, ProjetarTipoDoProcesso(processo), CodigoComRotulo<SituacaoDoProcessoSeletivo>.De(processo.Situacao),
        CodigoComRotulo<OrigemCandidatos>.De(processo.OrigemCandidatos), ProjetarUnidadeAdministradora(processo), localidade,
        Etapas: [], AtendimentoEspecializado: null, DistribuicaoVagas: [], Fada: null, AplicaFada: null, OpcoesDeCurso: null,
        ProvaPresencial: null, ImportacaoDoResultado: null, CadastroDeReserva: [], ManifestacaoDeInteresse: null, Cascata: null,
        CriteriosDesempate: [], Classificacao: null, CronogramaFases: [], DocumentosExigidos: [], RegrasDeComprovacao: [],
        ReferenciaTemporalFatos: null, RegrasDerivacao: [], Formularios: [], OpcoesDeclaradas: [], ConfiguracaoDivulgacao: null,
        ConfiguracaoTaxaInscricao: null, AlgoritmoContagemPrazo: null, processo.CreatedAt);

    /// <summary>A referência a uma regra versionada, no formato do contrato.</summary>
    internal static ReferenciaRegraDto Referencia(ReferenciaRegra regra) => new(regra.Codigo, regra.Versao, regra.Hash);

    internal static ParametrosRegraPrazoRecursoDto ProjetarParametrosDoPrazo(ParametrosRegraPrazoRecurso parametros) => new(
        parametros.PrazoDeInterposicao.Valor,
        CodigoComRotulo<UnidadePrazo>.De(parametros.PrazoDeInterposicao.Unidade),
        parametros.AdmiteInstanciaSuperior,
        parametros.PrazoDaSegundaInstancia?.Valor,
        parametros.PrazoDaSegundaInstancia is { } segunda ? CodigoComRotulo<UnidadePrazo>.De(segunda.Unidade) : null,
        CodigoComRotulo<EfeitoSuspensivo>.De(parametros.EfeitoSuspensivo),
        CodigoComRotulo<GuardaDaVaga>.De(parametros.GuardaDaVaga));

    private static ProvaPresencialDto? ProjetarProvaPresencial(DeclaracaoDaProvaPresencial? declaracao) =>
        declaracao is null ? null : new ProvaPresencialDto(
            declaracao.TemProvaPresencial,
            [.. declaracao.Municipios.Select(static m => new MunicipioDeProvaDto(m.CodigoIbge, m.Uf, m.Nome))]);

    private static ImportacaoDoResultadoDto? ProjetarImportacaoDoResultado(DeclaracaoDaImportacaoDoResultado? declaracao) =>
        declaracao is null ? null : new ImportacaoDoResultadoDto(
            [.. declaracao.Relatorios.Select(static r => new RelatorioDaImportacaoDto(r.LeiauteCodigo, r.LeiauteVersao))],
            declaracao.PrimeiraFaseDepoisDaImportacaoId);

    private static CodigoComRotulo<ManifestacaoDeInteresse>? ProjetarManifestacaoDeInteresse(ManifestacaoDeInteresse? manifestacao) =>
        manifestacao is { } declarada ? CodigoComRotulo<ManifestacaoDeInteresse>.De(declarada) : null;

    private static IReadOnlyList<CadastroDeReservaDaChamadaDto> ProjetarCadastroDeReserva(CadastroDeReservaPorChamada cadastro) =>
        [.. cadastro.Chamadas.Select(static c => new CadastroDeReservaDaChamadaDto(
            c.Chamada.Valor,
            c.PessoasDaReservaPorVaga,
            c.Participacao is { } participacao ? CodigoComRotulo<ParticipacaoDaReserva>.De(participacao) : null))];

    private static UnidadeAdministradoraSnapshotDto ProjetarUnidadeAdministradora(ProcessoSeletivo processo) => new(
        processo.UnidadeAdministradoraOrigemId,
        processo.UnidadeAdministradora.Sigla,
        processo.UnidadeAdministradora.IdentificadorNoEnderecoWeb,
        processo.UnidadeAdministradora.Nome,
        processo.UnidadeAdministradora.Tipo,
        processo.UnidadeAdministradora.CidadeCodigoIbge,
        processo.UnidadeAdministradora.CidadeNome,
        processo.UnidadeAdministradora.CidadeUf);

    private static ConfiguracaoDivulgacaoDto? ProjetarDivulgacao(ConfiguracaoDivulgacao? configuracao) =>
        configuracao is null ? null : new ConfiguracaoDivulgacaoDto(configuracao.CamposPublicos, configuracao.Justificativa);

    private static ConfiguracaoTaxaInscricaoDto? ProjetarTaxaDeInscricao(ConfiguracaoTaxaInscricao? configuracao) =>
        configuracao is null
            ? null
            : new ConfiguracaoTaxaInscricaoDto(
                configuracao.Cobra,
                configuracao.Valor,
                [.. configuracao.Fundamentos.Select(static f => CodigoComRotulo<FundamentoIsencao>.De(f))]);

    private static TipoProcessoSnapshotDto ProjetarTipoDoProcesso(ProcessoSeletivo processo) =>
        new(processo.TipoProcessoOrigemId, processo.TipoProcesso.Codigo, processo.TipoProcesso.Nome);

    private static LocalidadeRegenteDto ProjetarLocalidade(ProcessoSeletivo processo) =>
        new(processo.Localidade.CodigoIbge, processo.Localidade.Nome, processo.Localidade.Uf);
}
