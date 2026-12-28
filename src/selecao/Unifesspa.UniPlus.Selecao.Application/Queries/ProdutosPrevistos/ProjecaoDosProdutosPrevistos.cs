namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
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
/// registro central. Item sem preliminar declarado não espera nada. Havendo recurso contra o preliminar, o definitivo espera
/// também o fim do prazo (<see cref="RecursosContraOsPreliminares"/>).
/// </para>
/// <para>
/// A recusa de publicar o que o edital não declara, o processo fora da página pública e o tipo
/// único já usado são conferências do comando de publicação: esta projeção só reflete as que
/// dependem do cronograma, do catálogo vigente e dos recursos.
/// </para>
/// </remarks>
internal static class ProjecaoDosProdutosPrevistos
{
    /// <summary>Por que o item não tem uma segunda publicação original no mesmo ciclo: a correção é outro ato.</summary>
    internal const string MensagemDoItemJaPublicado = "O item já foi publicado neste ciclo. Para corrigi-lo, publique uma errata ou retificação do ato.";

    /// <summary>Por que o resultado de uma fase organizada em chamadas não se publica pelo processo inteiro.</summary>
    internal const string MensagemDoResultadoSemChamada = "O resultado de uma fase organizada em chamadas é publicado para cada chamada, e esta publicação não indica a chamada a que ele se refere.";

    /// <summary>Por que a convocação de uma fase em chamadas não se publica sozinha.</summary>
    internal const string MensagemDoItemPublicadoComAChamada = "O ato de convocação desta fase é publicado junto com a chamada. Publique a chamada e informe nela os dados do ato.";

    /// <param name="Id">O <c>Id</c> do produto na versão lida; muda entre versões e só serve dentro dela.</param>
    /// <param name="AtoCodigo">O tipo de ato do item.</param>
    /// <param name="Papel">O papel do item no ciclo recursal.</param>
    /// <param name="Item">A identidade do item entre versões, a que o ato publicado guarda.</param>
    /// <param name="FaseChave">A chave local da fase, quando o item pertence a uma fase.</param>
    /// <param name="EtapaChave">A chave local da etapa, quando o item pertence a uma etapa.</param>
    /// <param name="DecideClassificacao">Se o item é resultado de lugar que decide a classificação.</param>
    internal sealed record Declarado(
        Guid Id, string AtoCodigo, PapelDaPublicacaoPrevista? Papel, IdentidadeDoItemDoEdital Item, string? FaseChave, string? EtapaChave, bool DecideClassificacao);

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
    internal static Declarado? ProdutoDeclarado(ConfiguracaoPublicada configuracaoPublicada, Guid produtoId) =>
        Declarados(configuracaoPublicada).FirstOrDefault(p => p.Id == produtoId);

    /// <summary>Os produtos que o cronograma declara publicar, os das fases e os das etapas.</summary>
    internal static IEnumerable<Declarado> Declarados(ConfiguracaoPublicada configuracaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(configuracaoPublicada);

        return configuracaoPublicada.Cronograma.CronogramaFases.SelectMany(static f => f.Produtos.Select(p => DeclaradoDaFase(f, p)))
            .Concat(configuracaoPublicada.Avaliacao.Etapas.SelectMany(static e => e.Produtos.Select(p => DeclaradoDaEtapa(e, p))));
    }

    /// <summary>Os itens que publicam o resultado preliminar da classificação, de fase ou de etapa.</summary>
    internal static IReadOnlyList<IdentidadeDoItemDoEdital> PreliminaresDaClassificacao(ConfiguracaoPublicada configuracaoPublicada) =>
        ResultadosDaClassificacao(configuracaoPublicada, PapelDaPublicacaoPrevista.Preliminar);

    /// <summary>Os itens que publicam o resultado definitivo da classificação, de fase ou de etapa.</summary>
    internal static IReadOnlyList<IdentidadeDoItemDoEdital> DefinitivosDaClassificacao(ConfiguracaoPublicada configuracaoPublicada) =>
        ResultadosDaClassificacao(configuracaoPublicada, PapelDaPublicacaoPrevista.Definitivo);

    private static IReadOnlyList<IdentidadeDoItemDoEdital> ResultadosDaClassificacao(
        ConfiguracaoPublicada configuracaoPublicada, PapelDaPublicacaoPrevista papel) =>
        [.. Declarados(configuracaoPublicada).Where(produto => produto.DecideClassificacao && produto.Papel == papel)
            .Select(static produto => produto.Item)];

    /// <summary>Os itens que a lista mostra a quem tem este alcance.</summary>
    internal static IReadOnlyList<IdentidadeDoItemDoEdital> ItensAlcancados(ConfiguracaoPublicada configuracao, AlcanceDasPublicacoes alcance) =>
        [.. DeclaradosAlcancados(configuracao, alcance).Select(static item => item.Item).Distinct()];

    /// <summary>Os produtos declarados que a lista mostra a quem tem este alcance.</summary>
    internal static IEnumerable<Declarado> DeclaradosAlcancados(ConfiguracaoPublicada configuracao, AlcanceDasPublicacoes alcance)
    {
        ILookup<string?, Declarado> dasEtapas = configuracao.Avaliacao.Etapas
            .SelectMany(static etapa => etapa.Produtos, static (etapa, produto) => (etapa.FaseCodigo, Item: DeclaradoDaEtapa(etapa, produto)))
            .ToLookup(static par => par.FaseCodigo, static par => par.Item, StringComparer.Ordinal);
        IEnumerable<Declarado> dasFases = configuracao.Cronograma.CronogramaFases.SelectMany(fase => fase.Produtos
            .Select(produto => DeclaradoDaFase(fase, produto)).Concat(dasEtapas[fase.Codigo])
            .Where(item => alcance.VeOItemPrevisto(fase.Id, item.DecideClassificacao)));
        return dasFases.Concat(alcance.AlcancaOProcessoInteiro ? dasEtapas[null] : []);
    }

    private static Declarado DeclaradoDaFase(FaseCronograma fase, ProdutoDaFase produto) =>
        new(produto.Id, produto.AtoCodigo, produto.Papel, IdentidadeDoItemDoEdital.DaFase(fase, produto), fase.Chave.Valor, null,
            PublicacaoDoResultadoDaClassificacao.Decide(fase, produto));

    private static Declarado DeclaradoDaEtapa(EtapaProcesso etapa, ProdutoDaEtapa produto) =>
        new(produto.Id, produto.AtoCodigo, produto.Papel, IdentidadeDoItemDoEdital.DaEtapa(etapa, produto), null, etapa.Chave.Valor,
            PublicacaoDoResultadoDaClassificacao.Decide(etapa, produto));

    internal static ProdutosPrevistosDoProcessoDto Projetar(LeituraDosProdutosPrevistos leitura, AlcanceDasPublicacoes alcance)
    {
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(alcance);
        ConfiguracaoPublicada configuracao = leitura.Vigente.Configuracao;
        Contexto contexto = new(leitura, ConferenciaDoCicloNovoDaRetificacao.PreliminaresComCicloAberto(
            configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, leitura.Ciclos.Cadeias.ItensPublicados(configuracao)), alcance);

        return new ProdutosPrevistosDoProcessoDto(
            leitura.NomeDoProcesso,
            leitura.Vigente.NumeroDaVersao,
            PoliticaDeDivulgacaoDaVersao(configuracao),
            Fases(configuracao, contexto),
            alcance.AlcancaOProcessoInteiro ? EtapasDaFase(null, contexto, static _ => true) : []);
    }

    // A fase alcançada inteira aparece mesmo sem item; a alcançada só pela classificação, quando algum item dela ou de etapa dela a decide.
    private static List<FaseComProdutosPrevistosDto> Fases(ConfiguracaoPublicada configuracao, Contexto contexto) =>
        [.. configuracao.Cronograma.CronogramaFases.OrderBy(static f => f.Ordem)
            .Select(f => Fase(f, contexto))
            .Where(f => contexto.Alcance.AlcancaAFase(f.Id) || f.Produtos.Count > 0 || f.Etapas.Count > 0)];

    /// <summary>O que foi lido para projetar, os preliminares que aceitam ciclo novo e o que a pessoa alcança.</summary>
    private sealed record Contexto(
        LeituraDosProdutosPrevistos Leitura, IReadOnlySet<IdentidadeDoItemDoEdital> PreliminaresComCicloAberto, AlcanceDasPublicacoes Alcance)
    {
        public ProdutoPrevistoDto Produto(Declarado produto)
        {
            CicloVigenteDoItem ciclo = Leitura.Ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(produto.Item.Chave));
            string? nomeDoTipo = Leitura.Vigente.TiposDeAto.GetValueOrDefault(produto.AtoCodigo)?.Nome ?? (ciclo.Publicacao ?? ciclo.PublicacaoSubstituida)?.TipoNome;
            ImpedimentoDoProdutoDto? impedimento = ImpedimentoParaPublicar(produto, ciclo, Leitura, nomeDoTipo);
            PublicacoesDoProduto publicacoes = PublicacoesDoItem(produto, ciclo, Leitura.Ciclos, Leitura.ProjetarAto);
            return MontarProduto(produto, ciclo, nomeDoTipo, impedimento, publicacoes);
        }

        private ProdutoPrevistoDto MontarProduto(
            Declarado produto, CicloVigenteDoItem ciclo, string? nomeDoTipo, ImpedimentoDoProdutoDto? impedimento, PublicacoesDoProduto publicacoes) =>
            new ProdutoPrevistoDto(
                produto.Id, produto.AtoCodigo, nomeDoTipo, ProjecaoDoPapelDaPublicacao.De(produto.Papel),
                CodigoComRotulo<SituacaoDoProdutoPrevisto>.De(SituacaoDe(ciclo)), ciclo.Numero,
                publicacoes.Ato, publicacoes.Anteriores, publicacoes.Correcoes,
                PodePublicar: impedimento is null, impedimento,
                CicloNovoNaRetificacao(produto, this),
                PrazoDeRecurso(ciclo, Leitura.Recursos.PrazosPorAto),
                produto.DecideClassificacao, PublicadoComCalculo(produto, Leitura),
                ciclo.EstaPublicado ? null : Leitura.AvisoAntesDePublicar(produto.Id))
            {
                PrazoPrevistoDoRecurso = Leitura.PrazosPrevistos.GetValueOrDefault(produto.Id),
                CabeRecurso = produto.Papel == PapelDaPublicacaoPrevista.Preliminar
                    && PrazoDoResultadoPreliminar.Previsto(Leitura.Vigente.Configuracao, produto.Id) is not null,
            };
    }

    private static List<EtapaComProdutosPrevistosDto> EtapasDaFase(string? faseCodigo, Contexto contexto, Func<Declarado, bool> alcancaOItem) =>
        [.. contexto.Leitura.Vigente.Configuracao.Avaliacao.Etapas.Where(e => string.Equals(e.FaseCodigo, faseCodigo, StringComparison.Ordinal))
            .OrderBy(static e => e.Ordem).ThenBy(static e => e.Nome, StringComparer.Ordinal)
            .Select(e => Etapa(e, contexto, alcancaOItem))];

    private static EtapaComProdutosPrevistosDto Etapa(EtapaProcesso etapa, Contexto contexto, Func<Declarado, bool> alcancaOItem) =>
        new(etapa.Id, etapa.Nome, etapa.Ordem,
            [.. etapa.Produtos.Select(p => DeclaradoDaEtapa(etapa, p)).Where(alcancaOItem).Select(contexto.Produto)]);

    private static FaseComProdutosPrevistosDto Fase(FaseCronograma fase, Contexto contexto)
    {
        bool AlcancaOItem(Declarado item) => contexto.Alcance.VeOItemPrevisto(fase.Id, item.DecideClassificacao);

        return new(fase.Id, fase.Codigo, fase.Ordem,
            [.. fase.Produtos.Select(p => DeclaradoDaFase(fase, p)).Where(AlcancaOItem).Select(contexto.Produto)],
            [.. EtapasDaFase(fase.Codigo, contexto, AlcancaOItem).Where(e => contexto.Alcance.AlcancaAFase(fase.Id) || e.Produtos.Count > 0)],
            ProjecaoDaFaseDoCronograma.ProjetarUnidadeResponsavel(fase.UnidadeResponsavel), contexto.Alcance.PodePublicarNaFase(fase.Id))
        { InicioDaFase = fase.Inicio };
    }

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

    private static bool? PublicadoComCalculo(Declarado produto, LeituraDosProdutosPrevistos leitura) =>
        produto.DecideClassificacao && leitura.Ciclos.AtoVigenteDe(OcorrenciaDaPublicacao.DoItem(produto.Item.Chave)) is { } ato
            ? leitura.AtosComCalculo.Contains(ato.Id)
            : null;

    private static CicloNovoNaRetificacaoDto? CicloNovoNaRetificacao(Declarado produto, Contexto contexto) =>
        contexto.PreliminaresComCicloAberto.Contains(produto.Item)
            ? new(produto.FaseChave, produto.EtapaChave, produto.AtoCodigo, PapelDaPublicacaoPrevista.Preliminar.Codigo())
            : null;

    private static PrazoDeRecursoAbertoDto? PrazoDeRecurso(CicloVigenteDoItem ciclo, IReadOnlyDictionary<Guid, PrazoDeRecurso> prazosPorAto) =>
        ciclo.Publicacao is { } publicacao && prazosPorAto.GetValueOrDefault(publicacao.Id) is { } prazo
            ? PrazoDeRecursoAbertoDto.De(prazo)
            : null;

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

        return ImpedimentoDaFaseEmChamadas(produto, configuracaoPublicada)
            ?? ImpedimentoDoDefinitivo(produto, configuracaoPublicada, ciclos);
    }

    private static ImpedimentoDoProdutoDto? ImpedimentoDoDefinitivo(
        Declarado produto, ConfiguracaoPublicada configuracaoPublicada, CiclosDosItensDoEdital ciclos) =>
        produto.Papel == PapelDaPublicacaoPrevista.Definitivo ? ImpedimentoDoPreliminar(produto, configuracaoPublicada, ciclos) : null;

    /// <summary>
    /// Na fase organizada em chamadas, o resultado sai para cada chamada, e a convocação, junto com a chamada. O resultado de
    /// uma etapa segue a fase que a contém; a convocação é só a que a própria fase declara.
    /// </summary>
    private static ImpedimentoDoProdutoDto? ImpedimentoDaFaseEmChamadas(Declarado produto, ConfiguracaoPublicada configuracaoPublicada)
    {
        if (FaseDoItem(produto, configuracaoPublicada) is not { OrganizadaEmChamadas: true } fase)
        {
            return null;
        }

        if (produto.Papel is not null)
        {
            return new(ImpedimentoDoProduto.ChamadaNaoIndicada, MensagemDoResultadoSemChamada);
        }

        return ItensDaConvocacao.DeclaradosPor(fase).Any(item => item.Id == produto.Id)
            ? new(ImpedimentoDoProduto.PublicadoComAChamada, MensagemDoItemPublicadoComAChamada)
            : null;
    }

    /// <summary>A fase do item na versão lida: a que o declara ou, no item de etapa, a que contém a etapa.</summary>
    internal static FaseCronograma? FaseDoItem(Declarado produto, ConfiguracaoPublicada configuracaoPublicada)
    {
        IReadOnlyList<EtapaProcesso> etapas = configuracaoPublicada.Avaliacao.Etapas;
        FaseCronograma? fase = configuracaoPublicada.Cronograma.CronogramaFases.FaseDoItem(etapas, produto.Id);

        // Só o item de uma etapa pode ficar sem fase; o item que a versão não declara é leitura inconsistente.
        return fase is not null || etapas.Any(e => e.Produtos.Any(p => p.Id == produto.Id))
            ? fase
            : throw new InvalidOperationException("O item não está declarado em nenhuma fase nem etapa da versão publicada.");
    }

    // A lista mostra um impedimento só: o do item, o do tipo e, por último, o primeiro dos recursos.
    private static ImpedimentoDoProdutoDto? ImpedimentoParaPublicar(
        Declarado produto, CicloVigenteDoItem ciclo, LeituraDosProdutosPrevistos leitura, string? nomeDoTipo)
    {
        ConfiguracaoPublicada configuracao = leitura.Vigente.Configuracao;

        return ImpedimentoDe(produto, ciclo, configuracao, leitura.Ciclos)
            ?? ImpedimentoDaVigencia(leitura.TiposVigentes.Contains(produto.AtoCodigo), nomeDoTipo)
            ?? (leitura.Recursos.ImpedimentosDoDefinitivo(produto, configuracao, leitura.Ciclos) is [var doRecurso, ..] ? doRecurso : null);
    }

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
