namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que os recursos contra os resultados preliminares impedem no definitivo (UNI-REQ-0161): o prazo de recurso previsto e não
/// registrado, o prazo que não terminou e o recurso sem julgamento. Valem os preliminares de todos os ciclos, também o
/// substituído por retificação (UNI-REQ-0282). A consulta dos itens previstos e a publicação perguntam aqui.
/// </summary>
/// <param name="PrazosPorAto">Os prazos de recurso gravados, pelo ato que abriu cada um.</param>
/// <param name="AtosSemPrazoRegistrado">
/// Os preliminares publicados com recurso previsto, sem prazo gravado e sem publicação posterior do item que o tenha.
/// </param>
/// <param name="RecursosSemDecisaoPorPrazo">Quantos recursos de cada prazo ainda esperam julgamento.</param>
/// <param name="Instante">O instante em que se pergunta se o prazo terminou.</param>
internal sealed record RecursosContraOsPreliminares(
    IReadOnlyDictionary<Guid, PrazoDeRecurso> PrazosPorAto,
    IReadOnlySet<Guid> AtosSemPrazoRegistrado,
    IReadOnlyDictionary<Guid, int> RecursosSemDecisaoPorPrazo,
    DateTimeOffset Instante)
{
    internal const string PrazoNaoRegistrado =
        "O edital prevê recurso contra o resultado preliminar, mas o prazo não foi registrado quando ele foi publicado. "
        + "Para continuar, retifique o edital pedindo novo resultado preliminar e publique esse resultado. "
        + "O definitivo poderá sair depois do novo prazo de recurso e dos julgamentos.";

    internal const string PrazoAindaAberto =
        "O prazo de recurso contra o resultado preliminar ainda não terminou. O definitivo só pode ser publicado depois do fim do prazo.";

    /// <summary>
    /// O que os recursos impedem no definitivo, na ordem em que a pessoa recebe. Vazio para os demais itens e para o definitivo
    /// que já tem outro impedimento do item, como quando o preliminar ainda não saiu.
    /// </summary>
    public IReadOnlyList<ImpedimentoDoProdutoDto> ImpedimentosDoDefinitivo(
        ProjecaoDosProdutosPrevistos.Declarado produto, ConfiguracaoPublicada configuracao, CiclosDosItensDoEdital ciclos)
    {
        if (!EsperaOsRecursos(produto, configuracao, ciclos))
        {
            return [];
        }

        return ImpedimentosDasPublicacoes([.. PublicacoesPorPreliminar(produto, configuracao, ciclos).SelectMany(static doItem => doItem)]);
    }

    internal IReadOnlyList<ImpedimentoDoProdutoDto> ImpedimentosDasPublicacoes(IReadOnlyList<AtoDoProcesso> preliminares)
    {
        PrazoDeRecurso[] prazos = [.. preliminares.Select(ato => PrazosPorAto.GetValueOrDefault(ato.Id)).OfType<PrazoDeRecurso>()];

        return [.. DoPrazoNaoRegistrado(preliminares), .. DoPrazoAberto(prazos), .. DosRecursosSemJulgamento(prazos)];
    }

    /// <summary>
    /// As publicações de preliminar sem prazo gravado, sem publicação posterior do item que o tenha e esperadas por um
    /// definitivo que ainda pode sair: só para elas importa saber se o recurso estava previsto.
    /// </summary>
    internal static IReadOnlyList<AtoDoProcesso> PublicacoesSemPrazoAConferir(
        ConfiguracaoPublicada configuracao, CiclosDosItensDoEdital ciclos, IReadOnlyDictionary<Guid, PrazoDeRecurso> prazosPorAto) =>
        PublicacoesSemPrazoAConferir(ProjecaoDosProdutosPrevistos.Declarados(configuracao)
            .Where(produto => EsperaOsRecursos(produto, configuracao, ciclos))
            .SelectMany(definitivo => PublicacoesPorPreliminar(definitivo, configuracao, ciclos)), prazosPorAto);

    internal static IReadOnlyList<AtoDoProcesso> PublicacoesSemPrazoAConferir(
        IEnumerable<IReadOnlyList<AtoDoProcesso>> publicacoes, IReadOnlyDictionary<Guid, PrazoDeRecurso> prazosPorAto) =>
        [.. publicacoes.SelectMany(doItem => doItem.Reverse().TakeWhile(ato => !prazosPorAto.ContainsKey(ato.Id))).Distinct()];

    /// <summary>Os atos, entre os sem prazo gravado, contra os quais a versão da data da publicação previa recurso.</summary>
    internal static IReadOnlySet<Guid> ComRecursoPrevisto(IEnumerable<(AtoDoProcesso Ato, ConfiguracaoPublicada DaData)> publicacoes) =>
        publicacoes.Where(static par => RecursoPrevisto(par.DaData, par.Ato.OcorrenciaDaPublicacao!.ItemDoEdital))
            .Select(static par => par.Ato.Id)
            .ToHashSet();

    // O item que a versão não declara conta como previsto: nada mostra que não cabia recurso contra ele.
    private static bool RecursoPrevisto(ConfiguracaoPublicada daData, string itemDoEdital)
    {
        Guid[] declarados = [.. IdentidadeDoItemDoEdital.Dos(daData.Cronograma.CronogramaFases, daData.Avaliacao.Etapas)
            .Where(par => par.Value.Chave == itemDoEdital)
            .Select(static par => par.Key)];

        return declarados.Length == 0 || declarados.Any(item => PrazoDoResultadoPreliminar.Previsto(daData, item) is not null);
    }

    private static bool EsperaOsRecursos(
        ProjecaoDosProdutosPrevistos.Declarado produto, ConfiguracaoPublicada configuracao, CiclosDosItensDoEdital ciclos) =>
        produto.Papel == PapelDaPublicacaoPrevista.Definitivo
        && ProjecaoDosProdutosPrevistos.ImpedimentoDe(
            produto, ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(produto.Item.Chave)), configuracao, ciclos) is null;

    // De cada preliminar que o definitivo espera, a publicação original de todos os ciclos, da mais antiga à mais nova.
    internal static IEnumerable<IReadOnlyList<AtoDoProcesso>> PublicacoesPorPreliminar(
        ProjecaoDosProdutosPrevistos.Declarado definitivo, ConfiguracaoPublicada configuracao, CiclosDosItensDoEdital ciclos)
    {
        Dictionary<Guid, IdentidadeDoItemDoEdital> itens = IdentidadeDoItemDoEdital.Dos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas);

        return PreliminaresDaMateria.Esperados(configuracao, definitivo.Id)
            .Select(preliminar => ciclos.Cadeias.PublicacoesOriginaisDe(OcorrenciaDaPublicacao.DoItem(itens[preliminar].Chave)));
    }

    private IEnumerable<ImpedimentoDoProdutoDto> DoPrazoNaoRegistrado(IEnumerable<AtoDoProcesso> preliminares)
    {
        if (preliminares.Any(ato => AtosSemPrazoRegistrado.Contains(ato.Id)))
        {
            yield return new(ImpedimentoDoProduto.PrazoDeRecursoNaoRegistrado, PrazoNaoRegistrado);
        }
    }

    private IEnumerable<ImpedimentoDoProdutoDto> DoPrazoAberto(IEnumerable<PrazoDeRecurso> prazos)
    {
        if (prazos.Any(prazo => !prazo.Periodo.TerminouEm(Instante)))
        {
            yield return new(ImpedimentoDoProduto.PrazoDeRecursoAberto, PrazoAindaAberto);
        }
    }

    private IEnumerable<ImpedimentoDoProdutoDto> DosRecursosSemJulgamento(IEnumerable<PrazoDeRecurso> prazos)
    {
        int quantidade = prazos.Sum(prazo => RecursosSemDecisaoPorPrazo.GetValueOrDefault(prazo.Id));
        if (quantidade > 0)
        {
            yield return new(ImpedimentoDoProduto.RecursosSemJulgamento, FaltaJulgar(quantidade));
        }
    }

    // Só a quantidade: a mensagem não identifica quem recorreu.
    private static string FaltaJulgar(int quantidade) => quantidade == 1
        ? "Falta julgar 1 recurso contra o resultado preliminar. O definitivo só pode ser publicado depois que ele for julgado."
        : string.Create(
            CultureInfo.InvariantCulture,
            $"Falta julgar {quantidade} recursos contra o resultado preliminar. O definitivo só pode ser publicado depois que todos forem julgados.");
}
