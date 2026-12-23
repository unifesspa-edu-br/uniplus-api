namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Cruza o que a versão vigente do edital declara publicar com os atos já registrados no processo e
/// diz, de cada item, a situação e se ele pode sair agora.
/// </summary>
/// <remarks>
/// <para>
/// <b>Matéria.</b> O catálogo nomeia a matéria pelo tipo do ato, e o edital a declara uma vez como
/// preliminar e outra como definitivo. O definitivo só sai depois que o preliminar do mesmo tipo,
/// declarado onde <see cref="PreliminaresDaMateria"/> diz, foi publicado, isto é, confirmado pelo
/// registro central. Item sem preliminar declarado não espera nada.
/// </para>
/// <para>
/// A recusa de publicar o que o edital não declara, o processo fora da página pública e o tipo
/// único já usado são conferências do comando de publicação: esta projeção só reflete as que
/// dependem do cronograma e do catálogo vigente.
/// </para>
/// </remarks>
internal static class ProjecaoDosProdutosPrevistos
{
    /// <summary>Por que o item não tem uma segunda publicação original no mesmo ciclo: a correção é outro ato.</summary>
    internal const string MensagemDoItemJaPublicado = "O item já foi publicado neste ciclo. Para corrigi-lo, publique uma errata ou retificação do ato.";

    /// <param name="Id">O <c>Id</c> do produto na versão lida; muda entre versões e só serve dentro dela.</param>
    /// <param name="AtoCodigo">O tipo de ato do item.</param>
    /// <param name="Papel">O papel do item no ciclo recursal.</param>
    /// <param name="Item">A identidade do item entre versões, a que o ato publicado guarda.</param>
    /// <param name="FaseChave">A chave local da fase, quando o item pertence a uma fase.</param>
    /// <param name="EtapaChave">A chave local da etapa, quando o item pertence a uma etapa.</param>
    internal sealed record Declarado(Guid Id, string AtoCodigo, PapelDaPublicacaoPrevista? Papel, IdentidadeDoItemDoEdital Item, string? FaseChave, string? EtapaChave);

    /// <summary>Os códigos dos tipos de ato que o cronograma declara publicar.</summary>
    public static IReadOnlyList<string> TiposDeAtoDeclarados(ConfiguracaoPublicada configuracaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        return
        [
            .. configuracaoPublicada.Cronograma.CronogramaFases.SelectMany(static f => f.Produtos.Select(static p => p.AtoCodigo))
                .Concat(configuracaoPublicada.Avaliacao.Etapas.SelectMany(static e => e.Produtos.Select(static p => p.AtoCodigo)))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    /// <summary>O produto que o cronograma declara com o identificador dado; nulo quando a versão não o declara.</summary>
    internal static Declarado? ProdutoDeclarado(ConfiguracaoPublicada configuracaoPublicada, Guid produtoId)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        return configuracaoPublicada.Cronograma.CronogramaFases.SelectMany(static f => f.Produtos.Select(p => DeclaradoDaFase(f, p)))
            .Concat(configuracaoPublicada.Avaliacao.Etapas.SelectMany(static e => e.Produtos.Select(p => DeclaradoDaEtapa(e, p))))
            .FirstOrDefault(p => p.Id == produtoId);
    }

    /// <summary>Os itens que publicam o resultado preliminar da classificação, de fase ou de etapa.</summary>
    internal static IReadOnlyList<IdentidadeDoItemDoEdital> PreliminaresDaClassificacao(ConfiguracaoPublicada configuracaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        return
        [
            .. configuracaoPublicada.Cronograma.CronogramaFases.SelectMany(static fase => fase.Produtos
                    .Where(produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar && PublicacaoDoResultadoDaClassificacao.Decide(fase, produto))
                    .Select(produto => IdentidadeDoItemDoEdital.DaFase(fase, produto)))
                .Concat(configuracaoPublicada.Avaliacao.Etapas.SelectMany(static etapa => etapa.Produtos
                    .Where(produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar && PublicacaoDoResultadoDaClassificacao.Decide(etapa, produto))
                    .Select(produto => IdentidadeDoItemDoEdital.DaEtapa(etapa, produto)))),
        ];
    }

    /// <summary>As identidades dos itens que o cronograma declara publicar.</summary>
    public static IReadOnlyList<IdentidadeDoItemDoEdital> ItensDeclarados(ConfiguracaoPublicada configuracaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        return [.. IdentidadeDoItemDoEdital.Dos(configuracaoPublicada.Cronograma.CronogramaFases, configuracaoPublicada.Avaliacao.Etapas).Values.Distinct()];
    }

    private static Declarado DeclaradoDaFase(FaseCronograma fase, ProdutoDaFase produto) =>
        new(produto.Id, produto.AtoCodigo, produto.Papel, IdentidadeDoItemDoEdital.DaFase(fase, produto), fase.Chave.Valor, null);

    private static Declarado DeclaradoDaEtapa(EtapaProcesso etapa, ProdutoDaEtapa produto) =>
        new(produto.Id, produto.AtoCodigo, produto.Papel, IdentidadeDoItemDoEdital.DaEtapa(etapa, produto), null, etapa.Chave.Valor);

    public static ProdutosPrevistosDoProcessoDto Projetar(
        ConfiguracaoVigente vigente,
        CiclosDosItensDoEdital ciclos,
        IReadOnlySet<string> tiposVigentes,
        Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto)
    {
        ArgumentNullException.ThrowIfNull(vigente);
        ArgumentNullException.ThrowIfNull(ciclos);
        ArgumentNullException.ThrowIfNull(tiposVigentes);
        ArgumentNullException.ThrowIfNull(projetarAto);

        IReadOnlySet<IdentidadeDoItemDoEdital> preliminaresComCicloAberto = ConferenciaDoCicloNovoDaRetificacao.PreliminaresComCicloAberto(
            vigente.Configuracao.Cronograma.CronogramaFases, vigente.Configuracao.Avaliacao.Etapas, ciclos.Cadeias.ItensPublicados(vigente.Configuracao));
        return new ProdutosPrevistosDoProcessoDto(
            vigente.NumeroDaVersao,
            PoliticaDeDivulgacaoDaVersao(vigente.Configuracao),
            [.. vigente.Configuracao.Cronograma.CronogramaFases.OrderBy(static f => f.Ordem).Select(f => Fase(f, vigente, ciclos, tiposVigentes, projetarAto, preliminaresComCicloAberto))],
            EtapasDaFase(null, vigente, ciclos, tiposVigentes, projetarAto, preliminaresComCicloAberto));
    }

    private static List<EtapaComProdutosPrevistosDto> EtapasDaFase(string? faseCodigo, ConfiguracaoVigente vigente,
        CiclosDosItensDoEdital ciclos, IReadOnlySet<string> tiposVigentes, Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto, IReadOnlySet<IdentidadeDoItemDoEdital> preliminaresComCicloAberto) =>
        [.. vigente.Configuracao.Avaliacao.Etapas.Where(e => string.Equals(e.FaseCodigo, faseCodigo, StringComparison.Ordinal))
            .OrderBy(static e => e.Ordem).ThenBy(static e => e.Nome, StringComparer.Ordinal)
            .Select(e => Etapa(e, vigente, ciclos, tiposVigentes, projetarAto, preliminaresComCicloAberto))];

    private static EtapaComProdutosPrevistosDto Etapa(EtapaProcesso etapa, ConfiguracaoVigente vigente,
        CiclosDosItensDoEdital ciclos, IReadOnlySet<string> tiposVigentes,
        Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto, IReadOnlySet<IdentidadeDoItemDoEdital> preliminaresComCicloAberto) => new(etapa.Id, etapa.Nome, etapa.Ordem,
        Produtos([.. etapa.Produtos.Select(p => DeclaradoDaEtapa(etapa, p))], vigente, ciclos, tiposVigentes, projetarAto, preliminaresComCicloAberto));

    private static FaseComProdutosPrevistosDto Fase(FaseCronograma fase, ConfiguracaoVigente vigente,
        CiclosDosItensDoEdital ciclos, IReadOnlySet<string> tiposVigentes,
        Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto, IReadOnlySet<IdentidadeDoItemDoEdital> preliminaresComCicloAberto) => new(fase.Id, fase.Codigo, fase.Ordem,
        Produtos([.. fase.Produtos.Select(p => DeclaradoDaFase(fase, p))], vigente, ciclos, tiposVigentes, projetarAto, preliminaresComCicloAberto),
        EtapasDaFase(fase.Codigo, vigente, ciclos, tiposVigentes, projetarAto, preliminaresComCicloAberto));

    /// <summary>
    /// A política de divulgação do certame como a versão congelou, e não como o cadastro está hoje.
    /// Sem configuração explícita vale o piso minimizado: só o número de inscrição.
    /// </summary>
    internal static ConfiguracaoDivulgacaoDto PoliticaDeDivulgacaoDaVersao(ConfiguracaoPublicada configuracaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        return configuracaoPublicada.DivulgacaoETaxa.ConfiguracaoDivulgacao is { } configuracao
            ? new ConfiguracaoDivulgacaoDto(configuracao.CamposPublicos, configuracao.Justificativa)
            : new ConfiguracaoDivulgacaoDto([ConfiguracaoDivulgacao.NumeroInscricao], null);
    }

    private static List<ProdutoPrevistoDto> Produtos(
        List<Declarado> declarados,
        ConfiguracaoVigente vigente,
        CiclosDosItensDoEdital ciclos,
        IReadOnlySet<string> tiposVigentes,
        Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto,
        IReadOnlySet<IdentidadeDoItemDoEdital> preliminaresComCicloAberto) =>
        [.. declarados.Select(d => Produto(d, vigente, ciclos, tiposVigentes, projetarAto, preliminaresComCicloAberto))];

    private static ProdutoPrevistoDto Produto(
        Declarado produto,
        ConfiguracaoVigente vigente,
        CiclosDosItensDoEdital ciclos,
        IReadOnlySet<string> tiposVigentes,
        Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto,
        IReadOnlySet<IdentidadeDoItemDoEdital> preliminaresComCicloAberto)
    {
        CicloVigenteDoItem ciclo = ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(produto.Item.Chave));
        string? nomeDoTipo = vigente.TiposDeAto.GetValueOrDefault(produto.AtoCodigo)?.Nome ?? (ciclo.Publicacao ?? ciclo.PublicacaoSubstituida)?.TipoNome;
        ImpedimentoDoProdutoDto? impedimento = ImpedimentoParaPublicar(produto, ciclo, vigente, ciclos, tiposVigentes, nomeDoTipo);
        PublicacoesDoProduto publicacoes = PublicacoesDoItem(produto, ciclo, ciclos, projetarAto);
        return new ProdutoPrevistoDto(
            produto.Id, produto.AtoCodigo, nomeDoTipo, ProjecaoDoPapelDaPublicacao.De(produto.Papel),
            CodigoComRotulo<SituacaoDoProdutoPrevisto>.De(SituacaoDe(ciclo)), ciclo.Numero,
            publicacoes.Ato, publicacoes.Anteriores, publicacoes.Correcoes,
            PodePublicar: impedimento is null,
            impedimento,
            preliminaresComCicloAberto.Contains(produto.Item)
                ? new CicloNovoNaRetificacaoDto(produto.FaseChave, produto.EtapaChave, produto.AtoCodigo, PapelDaPublicacaoPrevista.Preliminar.Codigo())
                : null);
    }

    /// <summary>O ato do ciclo vigente com as correções dele, e as publicações dos ciclos que ele substituiu.</summary>
    private static PublicacoesDoProduto PublicacoesDoItem(
        Declarado produto, CicloVigenteDoItem ciclo, CiclosDosItensDoEdital ciclos, Func<AtoDoProcesso, AtoDoProcessoDto> projetarAto) =>
        new(
            ciclo.Publicacao is null ? null : projetarAto(ciclo.Publicacao),
            [.. ciclos.PublicacoesSubstituidasDe(OcorrenciaDaPublicacao.DoItem(produto.Item.Chave)).Select(projetarAto)],
            ciclo.Publicacao is null ? [] : [.. ciclos.Cadeias.Correcoes.SeguirAPartirDe(ciclo.Publicacao).Select(projetarAto)]);

    private sealed record PublicacoesDoProduto(
        AtoDoProcessoDto? Ato, IReadOnlyList<AtoDoProcessoDto> Anteriores, IReadOnlyList<AtoDoProcessoDto> Correcoes);

    /// <summary>A situação do item no ciclo vigente: aberto enquanto o ciclo não tem publicação.</summary>
    internal static SituacaoDoProdutoPrevisto SituacaoDe(CicloVigenteDoItem ciclo)
    {
        ArgumentNullException.ThrowIfNull(ciclo);

        return ciclo.EstaPublicado ? SituacaoDoProdutoPrevisto.Publicado : SituacaoDoProdutoPrevisto.Aberto;
    }

    /// <summary>
    /// O que impede o item de ser publicado agora no ciclo vigente, ou nulo quando pode sair: é a mesma pergunta que a
    /// consulta responde e que o comando de publicação confere antes de publicar o ato.
    /// </summary>
    internal static ImpedimentoDoProdutoDto? ImpedimentoDe(
        Declarado produto,
        CicloVigenteDoItem ciclo,
        ConfiguracaoPublicada configuracaoPublicada,
        CiclosDosItensDoEdital ciclos)
    {
        ArgumentNullException.ThrowIfNull(ciclo);

        if (ciclo.EstaPublicado)
        {
            return new(ImpedimentoDoProduto.JaPublicado, MensagemDoItemJaPublicado);
        }

        if (produto.Papel == PapelDaPublicacaoPrevista.Definitivo && ImpedimentoDoPreliminar(produto, configuracaoPublicada, ciclos) is { } doPreliminar)
        {
            return doPreliminar;
        }

        return null;
    }

    private static ImpedimentoDoProdutoDto? ImpedimentoParaPublicar(
        Declarado produto,
        CicloVigenteDoItem ciclo,
        ConfiguracaoVigente vigente,
        CiclosDosItensDoEdital ciclos,
        IReadOnlySet<string> tiposVigentes,
        string? nomeDoTipo) =>
        ImpedimentoDe(produto, ciclo, vigente.Configuracao, ciclos)
            ?? ImpedimentoDaVigencia(tiposVigentes.Contains(produto.AtoCodigo), nomeDoTipo);

    private static ImpedimentoDoProdutoDto? ImpedimentoDaVigencia(bool tipoVigente, string? nomeDoTipo) =>
        tipoVigente
            ? null
            : new(ImpedimentoDoProduto.TipoDeAtoNaoVigente, MensagemDoTipoSemVersaoVigente(nomeDoTipo));

    private static string MensagemDoTipoSemVersaoVigente(string? nomeDoTipo) =>
        nomeDoTipo is null
            ? "O tipo de ato do item não tem versão vigente no catálogo de Publicações."
            : $"O tipo de ato '{nomeDoTipo}' não tem versão vigente no catálogo de Publicações.";

    private static ImpedimentoDoProdutoDto? ImpedimentoDoPreliminar(Declarado definitivo, ConfiguracaoPublicada configuracaoPublicada, CiclosDosItensDoEdital ciclos)
    {
        Dictionary<Guid, IdentidadeDoItemDoEdital> itens = IdentidadeDoItemDoEdital.Dos(configuracaoPublicada.Cronograma.CronogramaFases, configuracaoPublicada.Avaliacao.Etapas);
        foreach (Guid preliminarId in PreliminaresDaMateria.Esperados(configuracaoPublicada, definitivo.Id))
        {
            CicloVigenteDoItem doPreliminar = ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(itens[preliminarId].Chave));
            if (!doPreliminar.EstaPublicado)
            {
                return new(ImpedimentoDoProduto.PreliminarNaoPublicado, MensagemDoPreliminarNaoPublicado(doPreliminar.Numero));
            }
        }

        return null;
    }

    private static string MensagemDoPreliminarNaoPublicado(int cicloDoPreliminar) =>
        cicloDoPreliminar == PublicacaoDoItemDoEdital.PrimeiroCiclo
            ? "O resultado definitivo só pode ser publicado depois do preliminar da mesma matéria, que ainda não foi publicado."
            : "O resultado definitivo só pode ser publicado depois do novo resultado preliminar da mesma matéria, exigido pela retificação, que ainda não foi publicado.";
}
