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
    internal static ProcessoSeletivoDto Projetar(ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        Projetar(processo, processo.Identidade.Conferida(), quantidades);

    private static ProcessoSeletivoDto Projetar(
        ProcessoSeletivo processo, IdentidadeDoProcessoConferida identidade, QuantidadesDosDadosCitados quantidades) => new(
        processo.Id, identidade.Nome, identidade.IdentificadorLegivel.Valor, ProjetarTipoDoProcesso(identidade.TipoProcesso), CodigoComRotulo<SituacaoDoProcessoSeletivo>.De(processo.Situacao), CodigoComRotulo<OrigemCandidatos>.De(identidade.OrigemCandidatos),
        ProjetarUnidadeAdministradora(processo.UnidadeAdministradoraOrigemId, identidade.UnidadeAdministradora), ProjetarLocalidade(processo),
        ProjecaoDaEtapaDoProcesso.ProjetarEtapas(processo),
        ProjecaoDasVagas.ProjetarAtendimento(processo.AtendimentoEspecializado), ProjecaoDasVagas.ProjetarDistribuicoes(processo, quantidades),
        ProjecaoDasVagas.ProjetarFada(processo.Fada), processo.AplicaFada,
        processo.OpcoesDeCurso.Numero is { } numero ? new OpcoesDeCursoDto(numero, processo.OpcoesDeCurso.IndicaCursoDaListaDeEspera) : null,
        ProjetarProvaPresencial(processo.ProvaPresencial), ProjetarImportacaoDoResultado(processo.ImportacaoDoResultado), ProjetarCadastroDeReserva(processo.CadastroDeReserva),
        ProjetarManifestacaoDeInteresse(processo.ManifestacaoDeInteresse), ProjecaoDasVagas.ProjetarCascata(processo.Cascata), ProjecaoDasVagas.ProjetarPreenchimento(processo.Preenchimento),
        ProjecaoDaClassificacao.ProjetarCriteriosDeDesempate(processo, quantidades), ProjecaoDaClassificacao.Projetar(processo),
        ProjecaoDaFaseDoCronograma.ProjetarCronograma(processo, quantidades),
        ProjecaoDaColeta.ProjetarDocumentosExigidos(processo, quantidades), ProjecaoDaColeta.ProjetarRegrasDeComprovacaoSemGrupo(processo, quantidades),
        ProjecaoDaColeta.ProjetarReferenciaTemporal(processo.ReferenciaTemporalDados), ProjecaoDaColeta.ProjetarDerivacoes(processo, quantidades),
        ProjecaoDaColeta.ProjetarDerivacoesDaOferta(processo, quantidades), ProjecaoDaColeta.ProjetarFormularios(processo, quantidades), ProjecaoDaColeta.ProjetarOpcoesDosDados(processo.OpcoesDosDados),
        ProjetarDivulgacao(processo.ConfiguracaoDivulgacao), ProjetarTaxaDeInscricao(processo.ConfiguracaoTaxaInscricao),
        processo.AlgoritmoContagemPrazo is { } algoritmo ? Referencia(algoritmo) : null, processo.CreatedAt);

    /// <summary>
    /// Só a identificação do processo, com a localidade informada: o que quem não configura recebe. A montagem é por inclusão:
    /// campo novo do contrato nasce vazio aqui até alguém decidir expô-lo. Não depende do catálogo nem do envelope.
    /// </summary>
    internal static ProcessoSeletivoDto ProjetarIdentificacao(ProcessoSeletivo processo, LocalidadeRegenteDto localidade) =>
        ProjetarIdentificacao(processo, processo.Identidade.Conferida(), localidade);

    private static ProcessoSeletivoDto ProjetarIdentificacao(
        ProcessoSeletivo processo, IdentidadeDoProcessoConferida identidade, LocalidadeRegenteDto localidade) => new(
        processo.Id, identidade.Nome, IdentificadorLegivel: null, ProjetarTipoDoProcesso(identidade.TipoProcesso), CodigoComRotulo<SituacaoDoProcessoSeletivo>.De(processo.Situacao),
        CodigoComRotulo<OrigemCandidatos>.De(identidade.OrigemCandidatos), ProjetarUnidadeAdministradora(processo.UnidadeAdministradoraOrigemId, identidade.UnidadeAdministradora), localidade,
        Etapas: [], AtendimentoEspecializado: null, DistribuicaoVagas: [], Fada: null, AplicaFada: null, OpcoesDeCurso: null,
        ProvaPresencial: null, ImportacaoDoResultado: null, CadastroDeReserva: [], ManifestacaoDeInteresse: null, Cascata: null, PreenchimentoDasVagas: null,
        CriteriosDesempate: [], Classificacao: null, CronogramaFases: [], DocumentosExigidos: [], RegrasDeComprovacao: [],
        ReferenciaTemporalDados: null, RegrasDerivacao: [], DerivacoesDaOferta: [], Formularios: [], OpcoesDosDados: [], ConfiguracaoDivulgacao: null,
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
        CodigoComRotulo<QuemPodeRecorrer>.De(parametros.QuemPodeRecorrer),
        CodigoComRotulo<GuardaDaVaga>.De(parametros.GuardaDaVaga),
        parametros.FormularioCodigo?.Valor,
        parametros.FormaDeAbertura is { } forma ? CodigoComRotulo<FormaDeAberturaDoRecurso>.De(forma) : null);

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

    private static UnidadeAdministradoraSnapshotDto ProjetarUnidadeAdministradora(Guid origemId, UnidadeAdministradoraSnapshot unidade) => new(
        origemId,
        unidade.Sigla,
        unidade.IdentificadorNoEnderecoWeb,
        unidade.Nome,
        unidade.Tipo,
        unidade.CidadeCodigoIbge,
        unidade.CidadeNome,
        unidade.CidadeUf);

    private static ConfiguracaoDivulgacaoDto? ProjetarDivulgacao(ConfiguracaoDivulgacao? configuracao) =>
        configuracao is null ? null : new ConfiguracaoDivulgacaoDto(configuracao.CamposPublicos, configuracao.Justificativa);

    private static ConfiguracaoTaxaInscricaoDto? ProjetarTaxaDeInscricao(ConfiguracaoTaxaInscricao? configuracao) =>
        configuracao is null
            ? null
            : new ConfiguracaoTaxaInscricaoDto(
                configuracao.Cobra,
                configuracao.Valor,
                [.. configuracao.Fundamentos.Select(static f => CodigoComRotulo<FundamentoIsencao>.De(f))]);

    private static TipoProcessoSnapshotDto ProjetarTipoDoProcesso(TipoProcessoSnapshot tipo) =>
        new(tipo.OrigemId, tipo.Codigo, tipo.Nome);

    private static LocalidadeRegenteDto ProjetarLocalidade(ProcessoSeletivo processo)
    {
        LocalidadeRegente localidade = processo.Localidade
            ?? throw new InvalidOperationException("O processo gravado sempre tem a localidade que rege a contagem dos prazos.");

        return new(localidade.CodigoIbge, localidade.Nome, localidade.Uf);
    }
}
