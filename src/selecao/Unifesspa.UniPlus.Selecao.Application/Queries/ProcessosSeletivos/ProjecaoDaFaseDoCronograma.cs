namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Domain.ProcessosSeletivos.Ordenacao;
using Domain.ProcessosSeletivos.Recursos;
using Domain.ValueObjects;

using DTOs;

using Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;

/// <summary>
/// Projeta para o contrato REST a fase do cronograma, com as bancas requeridas e a regra de recurso.
/// </summary>
internal static class ProjecaoDaFaseDoCronograma
{
    internal static IReadOnlyList<FaseCronogramaDto> ProjetarCronograma(
        ProcessoSeletivo processo, QuantidadesDosDadosCitados quantidades) =>
        [.. processo.CronogramaFases.Select(f => ProjetarFase(f, quantidades, new IdentidadesDasBancasDoProcesso(processo.IdentidadesDasBancas)) with
        {
            ReferenciaTemporalDosDados = ProjetarReferencia(f.ReferenciaTemporalDosDados, processo.CronogramaFases),
        })];

    private static ReferenciaTemporalDaFaseDto? ProjetarReferencia(ReferenciaTemporalDados? referencia, IEnumerable<FaseCronograma> fases) =>
        referencia is null ? null : new(CodigoComRotulo<ReferenciaTipo>.De(referencia.Tipo), referencia.Data,
            fases.FirstOrDefault(f => f.Id == referencia.FaseId)?.TipoFaseOrigemId);

    internal static FaseCronogramaDto ProjetarFase(FaseCronograma fase, QuantidadesDosDadosCitados quantidades, IdentidadesDasBancasDoProcesso identidades) => new(
        fase.Id,
        fase.Chave.Valor,
        fase.Codigo,
        ProjetarTipoFase(fase),
        ProjetarCronogramaDaFase(fase),
        ProjetarPublicacoes(fase, quantidades),
        ProjetarBancasRequeridas(fase, identidades))
    { EtapaDePreAnaliseChave = fase.EtapaDePreAnaliseChave, Assinantes = [.. fase.Assinantes?.Codigos ?? []] };

    private static TipoFaseCongeladaDto ProjetarTipoFase(FaseCronograma fase) => new(
        OrigemId: fase.TipoFaseOrigemId,
        OrigemData: CodigoComRotulo<OrigemDataFase>.De(fase.OrigemData),
        AgrupaEtapas: fase.AgrupaEtapas,
        PermitePedidoDeReenvio: fase.PermitePedidoDeReenvio,
        ColetaInscricao: fase.ColetaInscricao,
        ColetaSolicitacaoIsencao: fase.ColetaSolicitacaoIsencao,
        OrganizadaEmChamadas: fase.OrganizadaEmChamadas);

    private static CronogramaDaFaseDto ProjetarCronogramaDaFase(FaseCronograma fase) => new(
        Ordem: fase.Ordem,
        NoMesmoMomentoDaAnterior: fase.NoMesmoMomentoDaAnterior,
        Inicio: fase.Inicio,
        Fim: fase.Fim,
        UnidadeResponsavel: ProjetarUnidadeResponsavel(fase.UnidadeResponsavel));

    internal static UnidadeResponsavelDto? ProjetarUnidadeResponsavel(UnidadeResponsavelSnapshot? unidade) =>
        unidade is null ? null : new UnidadeResponsavelDto(unidade.OrigemId, unidade.Sigla, unidade.Nome);

    private static PublicacoesDaFaseDto ProjetarPublicacoes(FaseCronograma fase, QuantidadesDosDadosCitados quantidades) => new(
        Produtos: ProjetarProdutosDaFase(fase),
        ProduzResultado: fase.ProduzResultado,
        RegraRecurso: fase.RegraRecurso is { } regraRecurso ? ProjetarRegraDeRecurso(regraRecurso) : null,
        TiposDeDecisao: [.. fase.TiposDeDecisao.Select(CodigoComRotulo<TipoMotivoDeDecisao>.De)],
        RegraDeHomologacao: fase.RegraDeHomologacao is { } regraDeHomologacao ? ProjetarRegraDeHomologacao(regraDeHomologacao, quantidades) : null);

    private static ProdutoDaFaseDto[] ProjetarProdutosDaFase(FaseCronograma fase) =>
        [.. OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos)
            .Select(static p => new ProdutoDaFaseDto(p.Id, p.AtoCodigo, ProjecaoDoPapelDaPublicacao.De(p.Papel), p.BancaResponsavelChave, ProjecaoDasBancasQuePublicam.Chaves(p.BancasQuePublicam.Select(static b => b.Chave))))];

    private static BancaRequeridaDto[] ProjetarBancasRequeridas(FaseCronograma fase, IdentidadesDasBancasDoProcesso identidades) =>
        [.. fase.BancasRequeridas.Select(banca => ProjetarBancaRequerida(banca, identidades.Obter(banca.Id)))];

    private static BancaRequeridaDto ProjetarBancaRequerida(BancaRequerida banca, IdentidadeDaBanca identidade) => ProjetarTipoEDeliberacaoDaBanca(banca) with
    {
        LimiteDeCadastrosPorAvaliador = banca.Distribuicao.LimiteDeCadastrosPorAvaliador,
        FormaDeAtribuicaoAosAvaliadores = ProjecaoDasDeclaracoesDaBanca.FormaDeAtribuicao(banca.Distribuicao),
        ModalidadesDaConvocacao = ProjecaoDasModalidadesDaBanca.Codigos(identidade.FiltroDeModalidadesDeclarado, identidade.ModalidadesDaConvocacao),
        ItensDeConferencia = ProjecaoDosItensDeConferencia.De(identidade.ItensDeConferencia),
        FormaDaSessao = ProjecaoDasDeclaracoesDaBanca.Sessao(banca.Sessao),
        DeclaracaoDeParticipacao = ProjecaoDasDeclaracoesDaBanca.Declaracao(banca.Liberacao),
        ImpedeQuemAvaliouDeJulgarORecurso = banca.ImpedeQuemAvaliouDeJulgarORecurso,
        CriterioDeAtribuicaoDoRecurso = banca.Distribuicao.CriterioDeAtribuicaoDoRecurso?.Codigo(),
        PresidenciaPodeRedesignarAnalise = banca.PresidenciaPodeRedesignarAnalise,
        PresidenciaPodeRedesignarRecurso = banca.PresidenciaPodeRedesignarRecurso,
        BancaQueJulgaORecurso = banca.BancaQueJulgaORecurso?.Codigo(),
    };

    private static BancaRequeridaDto ProjetarTipoEDeliberacaoDaBanca(BancaRequerida banca) => new(
        banca.Id,
        banca.Chave.Valor,
        banca.Tipo.OrigemId,
        CodigoComRotulo<TipoDeBanca>.De(banca.Tipo.Codigo),
        banca.PosicaoNoTipo,
        banca.Tipo.Nome,
        CodigoComRotulo<PapelDaBanca>.De(banca.Tipo.Papel),
        banca.Tipo.ExigeDuasOuMaisBancas,
        banca.Tipo.EncerraRecursoNaPrimeiraInstancia,
        [.. banca.Tipo.TiposDeDecisaoJulgados.Select(CodigoComRotulo<TipoMotivoDeDecisao>.De)],
        ProjecaoDaRegraDeDeliberacao.De(banca.RegraDeDeliberacao),
        ProjetarCandidatosAtendidos(banca),
        banca.ConsequenciaDaAusencia is { } consequencia ? CodigoComRotulo<ConsequenciaDoDescumprimento>.De(consequencia) : null);

    private static CategoriaJulgadaDto[] ProjetarCandidatosAtendidos(BancaRequerida banca) =>
        [.. OrdemDaConfiguracao.CandidatosAtendidos(banca.CandidatosAtendidos)
            .Select(static c => new CategoriaJulgadaDto(c.Id, c.CategoriaDocumentoOrigemId, c.Codigo))];

    private static RegraDeHomologacaoDto ProjetarRegraDeHomologacao(
        RegraDeHomologacaoDasInscricoes regra, QuantidadesDosDadosCitados quantidades) => new(
        regra.ResultadoAtoCodigo,
        [.. regra.Alternativas.Select(alternativa => new AlternativaDeCondicoesDto(
            [.. alternativa.Condicoes.Select(condicao => new CondicaoDeHomologacaoDto(
                condicao.Tipo.Codigo(),
                condicao.EdicaoDoExame,
                condicao.MotivoDesfavoravelCodigo,
                condicao.Enquadramento?.ToDto(quantidades)))]))]);

    private static RegraRecursoFaseDto ProjetarRegraDeRecurso(RegraRecursoFase regraRecurso) => new(
        regraRecurso.Id,
        regraRecurso.ProdutoAncoraId,
        ProjecaoDoProcessoSeletivo.Referencia(regraRecurso.Regra),
        ProjecaoDoProcessoSeletivo.ProjetarParametrosDoPrazo(regraRecurso.Parametros),
        ProjecaoDosProcedimentosDeRecurso.De(regraRecurso.Procedimentos, OrigemDaNotaDaJanela.DaFase));
}
