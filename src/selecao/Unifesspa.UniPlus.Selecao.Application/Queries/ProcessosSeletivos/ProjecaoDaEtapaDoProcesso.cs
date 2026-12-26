namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Ordenacao;
using Domain.ProcessosSeletivos.Recursos;
using Domain.ValueObjects;

using DTOs;

using Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Projeta para o contrato REST a etapa do processo, com as bancas e os recursos que ela declara.
/// </summary>
internal static class ProjecaoDaEtapaDoProcesso
{
    internal static IReadOnlyList<EtapaProcessoDto> ProjetarEtapas(ProcessoSeletivo processo) =>
        [.. processo.Etapas.Select(etapa => ProjetarEtapa(etapa, new IdentidadesDasBancasDoProcesso(processo.IdentidadesDasBancas)))];

    internal static EtapaProcessoDto ProjetarEtapa(EtapaProcesso etapa, IdentidadesDasBancasDoProcesso identidades) => new(
        etapa.Id,
        ProjetarIdentificacao(etapa),
        ProjetarNota(etapa),
        ProjetarAvaliacao(etapa),
        new JanelaDaEtapaDto(Inicio: etapa.Inicio, Fim: etapa.Fim),
        ProjetarPublicacoes(etapa),
        [.. etapa.Bancas.Select(banca => ProjetarBancaDaEtapa(banca, identidades.Obter(banca.Id)))])
    {
        Chave = etapa.Chave.Valor,
        CondicaoDoPublico = EntradaDeRegras.ParaEntrada(etapa.CondicaoDoPublico),
        UnidadeDasBancas = etapa.UnidadeDasBancas is { } bancas ? new UnidadeResponsavelDto(bancas.OrigemId, bancas.Sigla, bancas.Nome) : null,
        RegraDeDivisaoDeVotos = etapa.RegraDeDivisaoDeVotos is { } regra ? CodigoComRotulo<RegraDeDivisaoDeVotos>.De(regra) : null,
    };

    private static IdentificacaoDaEtapaDto ProjetarIdentificacao(EtapaProcesso etapa) => new(
        etapa.Nome,
        CodigoComRotulo<CaraterEtapa>.De(etapa.Carater),
        ProjetarTipoDeEtapa(etapa.TipoEtapa),
        etapa.Ordem,
        etapa.FaseCodigo,
        etapa.FaseProdutoraChave,
        etapa.EtapaProdutoraChave,
        etapa.EtapaDePreAnaliseChave);

    private static TipoEtapaSnapshotDto ProjetarTipoDeEtapa(TipoEtapaSnapshot tipo) =>
        new(tipo.OrigemId, tipo.Codigo, tipo.Nome, tipo.NotaDeOrigemNoEnem, tipo.ExigeCorrecaoIndependente, tipo.AdmiteConferencia);

    private static NotaDaEtapaDto ProjetarNota(EtapaProcesso etapa) => new(
        Peso: etapa.Peso,
        NotaMinima: etapa.NotaMinima,
        NotaMaxima: etapa.NotaMaxima,
        PassoDoLancamento: etapa.PassoDoLancamento);

    private static AvaliacaoDaEtapaDto ProjetarAvaliacao(EtapaProcesso etapa) => new(
        etapa.FormaDeAvaliacao is { } forma ? CodigoComRotulo<FormaDeAvaliacao>.De(forma) : null,
        etapa.RegraConsolidacao is { } consolidacao ? ProjecaoDoProcessoSeletivo.Referencia(consolidacao) : null,
        [.. etapa.ItensDeAvaliacao.Select(i => new ItemDeAvaliacaoDto(i.Id, i.Rotulo, i.PontuacaoMaxima, i.Ordem, i.Chave.Valor))],
        ProjetarEscala(etapa));

    private static PublicacoesDaEtapaDto ProjetarPublicacoes(EtapaProcesso etapa) => new(
        [.. OrdemDaConfiguracao.ProdutosDaEtapa(etapa.Produtos).Select(pr => new ProdutoDaEtapaDto(pr.Id, pr.AtoCodigo, ProjecaoDoPapelDaPublicacao.De(pr.Papel), pr.BancaResponsavelChave, ProjecaoDasBancasQuePublicam.Chaves(pr.BancasQuePublicam.Select(static b => b.Chave))))],
        [.. etapa.Recursos.Select(r => ProjetarRecursoDaEtapa(etapa, r))],
        [.. etapa.TiposDeDecisao.Select(CodigoComRotulo<TipoMotivoDeDecisao>.De)]);

    private static BancaDaEtapaDto ProjetarBancaDaEtapa(BancaDaEtapa banca, IdentidadeDaBanca identidade) => ProjetarTipoEDeliberacaoDaBanca(banca) with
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

    private static BancaDaEtapaDto ProjetarTipoEDeliberacaoDaBanca(BancaDaEtapa banca) => new(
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
        banca.ConsequenciaDaAusencia is { } consequencia ? CodigoComRotulo<ConsequenciaDoDescumprimento>.De(consequencia) : null);

    private static NivelDeAtendimentoDto[]? ProjetarEscala(EtapaProcesso etapa) =>
        etapa.EscalaDeAtendimento is { } escala
            ? [.. escala.Select(n => new NivelDeAtendimentoDto(n.Rotulo, n.Fracao, n.Ordem, n.Chave.Valor))]
            : null;

    // O código do ato de referência acompanha a leitura: sem ele, o cliente teria de cruzar o id do produto à
    // mão para reexibir contra o que o recurso corre.
    private static RecursoDaEtapaDto ProjetarRecursoDaEtapa(EtapaProcesso etapa, RecursoDaEtapa recurso) => new(
        recurso.Id,
        ProjecaoDoProcessoSeletivo.Referencia(recurso.Regra),
        ProjecaoDoProcessoSeletivo.ProjetarParametrosDoPrazo(recurso.Parametros),
        recurso.ProdutoAncoraId,
        etapa.Produtos.FirstOrDefault(pr => pr.Id == recurso.ProdutoAncoraId)?.AtoCodigo,
        ProjecaoDosProcedimentosDeRecurso.De(recurso.Procedimentos, new(etapa.FormaDeAvaliacao, etapa.DeclaraNotaDoEnem)));
}
