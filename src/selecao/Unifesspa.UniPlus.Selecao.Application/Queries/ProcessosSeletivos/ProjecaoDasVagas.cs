namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using System.Text.Json;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Vagas;
using Domain.ValueObjects;

using DTOs;

using Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// Projeta para o contrato REST a distribuição de vagas e o que a acompanha: o atendimento
/// especializado, o FADA e a cascata de remanejamento.
/// </summary>
internal static class ProjecaoDasVagas
{
    internal static IReadOnlyList<ConfiguracaoDistribuicaoVagasDto> ProjetarDistribuicoes(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        [.. processo.DistribuicaoVagas.Select(d => ProjetarDistribuicao(d, quantidades))];

    /// <summary>
    /// A distribuição de vagas de uma oferta de curso. É <c>internal</c> porque a simulação e a escrita
    /// da distribuição devolvem exatamente o mesmo formato da leitura persistida, sem uma segunda
    /// definição que poderia divergir em silêncio.
    /// </summary>
    internal static ConfiguracaoDistribuicaoVagasDto ProjetarDistribuicao(
        ConfiguracaoDistribuicaoVagas configuracao, QuantidadesDosDadosCitados quantidades) => new(
        configuracao.Id, configuracao.OfertaCursoOrigemId, configuracao.VagasOfertadasBase, configuracao.PercentualDaReservaLegal,
        ProjecaoDoProcessoSeletivo.Referencia(configuracao.RegraDistribuicao),
        PoliticaDaDistribuicaoDeVagas.ModoDeMontagemDe(configuracao.RegraDistribuicao.Codigo),
        configuracao.RegraAjuste is { } regraAjuste ? ProjecaoDoProcessoSeletivo.Referencia(regraAjuste) : null,
        configuracao.AjusteDoQuadro,
        configuracao.ReferenciaDemografica is { } demografica ? ProjetarReferenciaDemografica(demografica) : null,
        configuracao.GrupoAreaEnem is { } grupo ? new GrupoAreaEnemSnapshotDto(grupo.Codigo, grupo.Rotulo) : null,
        [.. configuracao.Modalidades.Select(m => ProjetarModalidade(m, quantidades))],
        [.. configuracao.VagasOfertadas.Select(v => new VagaOfertadaDto(v.Id, v.ModalidadeOrigemId, v.ModalidadeCodigo, v.Quantidade))],
        configuracao.TotalDeVagasDoEdital,
        ConferenciaDoQuadro(configuracao.Quadro),
        AjusteDoQuadroFixado(configuracao.Quadro));

    private static ConferenciaDaReservaLegalDto? ConferenciaDoQuadro(QuadroDeVagas quadro) =>
        quadro is QuadroDeVagasDaLeiDeCotas { ConferenciaDaReservaLegal: var conferencia }
            ? new ConferenciaDaReservaLegalDto(
                conferencia.ReservaLegalNominal, conferencia.ReservaLegalEfetiva,
                conferencia.ExcedenteSobreAReservaLegal, conferencia.VagasCortadasPorEscassez)
            : null;

    private static AjusteDoQuadroFixadoDto? AjusteDoQuadroFixado(QuadroDeVagas quadro) =>
        quadro is QuadroDeVagasFixadoNoEdital fixado
            ? new AjusteDoQuadroFixadoDto(
                [.. fixado.VagasRetiradasNoAjuste.Select(static v => new VagasRetiradasDaModalidadeDto(v.ModalidadeCodigo, v.Quantidade))],
                fixado.TotalDeVagasRetiradasNoAjuste)
            : null;

    private static ReferenciaReservaDemograficaSnapshotDto ProjetarReferenciaDemografica(ReferenciaReservaDemograficaSnapshot demografica) => new(
        demografica.OrigemId,
        demografica.CensoReferencia,
        demografica.PpiPercentual,
        demografica.QuilombolaPercentual,
        demografica.PcdPercentual,
        demografica.BaseLegal);

    private static ModalidadeSelecionadaDto ProjetarModalidade(ModalidadeSelecionada m, QuantidadesDosDadosCitados quantidades) => new(
        m.Id, m.ModalidadeOrigemId, m.Codigo, m.Nome, m.Descricao, CodigoComRotulo<NaturezaLegalModalidade>.De(m.NaturezaLegal), CodigoComRotulo<ComposicaoVagasModalidade>.De(m.ComposicaoVagas),
        m.ComposicaoOrigemCodigo, m.RegraRemanejamento is { } regra ? CodigoComRotulo<RegraRemanejamentoModalidade>.De(regra) : null, m.RemanejamentoDestino, m.RemanejamentoPar, m.RemanejamentoFallback,
        m.RegraDeAplicabilidade.ToDto(quantidades), m.AcaoQuandoIndeferido, m.BaseLegal, m.QuantidadeDeclarada);

    internal static AtendimentoEspecializadoDto? ProjetarAtendimento(AtendimentoEspecializado? atendimento) =>
        atendimento is null
            ? null
            : new AtendimentoEspecializadoDto(
                atendimento.Id,
                [.. atendimento.Condicoes.Select(c => new CondicaoOfertadaDto(c.Id, c.CondicaoOrigemId, c.CondicaoCodigo, c.CondicaoNome))],
                [.. atendimento.Recursos.Select(r => new RecursoOfertadoDto(r.Id, r.RecursoOrigemId, r.RecursoCodigo, r.RecursoNome))],
                [.. atendimento.TiposDeficiencia.Select(t => new DeficienciaAtendidaDto(t.Id, t.TipoDeficienciaOrigemId, t.TipoDeficienciaNome))]);

    internal static ConfiguracaoDoFadaDto? ProjetarFada(ConfiguracaoDoFada? fada) =>
        fada is null
            ? null
            : new ConfiguracaoDoFadaDto(
                fada.Id,
                ProjecaoDoProcessoSeletivo.Referencia(fada.Regra),
                fada.Fator,
                fada.Teto,
                fada.DadoElegibilidadeCodigo,
                new BaseLegalCongeladaDto(
                    fada.BaseLegalId,
                    fada.TipoInstrumento,
                    fada.Identificacao,
                    fada.Descricao,
                    [.. fada.Municipios.Select(static m => new MunicipioDoFadaDto(m.CodigoIbge, m.Nome, m.Uf))]));

    internal static ConfiguracaoCascataRemanejamentoDto? ProjetarCascata(ConfiguracaoCascataRemanejamento? cascata) =>
        cascata is null
            ? null
            : new ConfiguracaoCascataRemanejamentoDto(
                cascata.Id,
                ProjecaoDoProcessoSeletivo.Referencia(cascata.Regra),
                cascata.FallbackCodigo,
                [.. cascata.Destinos
                    .Select(d => new DestinoRemanejamentoDto(d.Id, d.ModalidadeOrigemCodigo, d.Ordem, d.ModalidadeDestinoCodigo))]);
    internal static PreenchimentoDasVagasDto? ProjetarPreenchimento(PreenchimentoDasVagas? preenchimento) =>
        preenchimento is null ? null : new PreenchimentoDasVagasDto(
            ProjecaoDoProcessoSeletivo.Referencia(preenchimento.RegraDeOcupacao),
            [.. preenchimento.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo)],
            ProjecaoDoProcessoSeletivo.Referencia(preenchimento.RegraDoQuadro),
            [.. preenchimento.Linhas.Select(linha => new LinhaDeRemanejamentoDto(linha.ModalidadeCodigo,
                [.. linha.Destinos.Select(destino => destino.ModalidadeCodigo)]))],
            preenchimento.RegraDoMomento is { } momento ? ProjecaoDoProcessoSeletivo.Referencia(momento) : null);
}
