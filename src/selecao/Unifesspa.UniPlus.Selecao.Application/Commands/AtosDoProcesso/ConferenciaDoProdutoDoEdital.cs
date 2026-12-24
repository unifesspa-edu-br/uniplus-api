namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using ProcessosSeletivos;

using Queries.ProdutosPrevistos;

using Services;


using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>O item declarado pela versão vigente do edital, a configuração em que ele foi lido e o ciclo em que cada item está.</summary>
internal sealed record ItemDeclaradoPelaVersaoVigente(
    ConfiguracaoVigente Vigente, ProjecaoDosProdutosPrevistos.Declarado Produto, CiclosDosItensDoEdital Ciclos)
{
    /// <summary>O item e o ciclo em que ele está.</summary>
    public OcorrenciaDoItemDoEdital Ocorrencia(Guid processoSeletivoId) => OcorrenciaDoItemDoEdital.Criar(
        processoSeletivoId, Produto.Item.Chave, Ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(Produto.Item.Chave)).Numero);

    /// <summary>A sigla da unidade que conduz a fase do item na versão vigente; o item de uma etapa segue a fase que a contém.</summary>
    public string SiglaDaUnidadeDaFase() =>
        ProjecaoDosProdutosPrevistos.FaseDoItem(Produto, Vigente.Configuracao)?.UnidadeResponsavel?.Sigla
            ?? throw new InvalidOperationException(
                "A versão publicada não traz a unidade da fase do item, embora a conferência de acesso, feita com o processo bloqueado, a tenha encontrado.");
}

/// <summary>
/// O que a conferência do item concluiu, em três famílias de causas: as do item, as da política de divulgação e as da
/// correção, e os valores conferidos que o ato registra quando nenhuma causa os impede.
/// </summary>
/// <param name="DoItem">As causas do item: tipo, primeira publicação e prazo de recurso; sem campo, porque o item vem da rota.</param>
/// <param name="DaPolitica">As causas da confirmação da política de divulgação.</param>
/// <param name="DaCorrecao">As causas do ato corrigido.</param>
/// <param name="Item">O item no cronograma e o ciclo que a publicação abre; nulo quando o item não foi conferido.</param>
/// <param name="Tipo">O tipo do item; nulo quando o tipo foi recusado ou não foi lido.</param>
/// <param name="ContaId">Quem confirmou a política de divulgação, quando ela foi exigida.</param>
/// <param name="Prazo">O prazo de recurso que a publicação abre; nulo quando não abre nenhum.</param>
/// <param name="Orgao">A sigla da unidade da fase, em nome de quem o ato sai; nula quando o item não foi conferido.</param>
internal sealed record ProdutoDoEditalConferido(
    IReadOnlyList<FieldError> DoItem,
    IReadOnlyList<FieldError> DaPolitica,
    IReadOnlyList<FieldError> DaCorrecao,
    PublicacaoDoItemDoEdital? Item = null,
    TipoAtoPublicadoView? Tipo = null,
    string? ContaId = null,
    PrazoAAbrir? Prazo = null,
    string? Orgao = null)
{
    public static ProdutoDoEditalConferido NaoConsultado { get; } = new([], [], []);

    /// <summary>O item como a versão vigente o declara; nulo quando não foi lido.</summary>
    public ItemDeclaradoPelaVersaoVigente? Declarado { get; init; }
}

/// <summary>
/// Confere, antes de publicar o ato, que o item declarado pela versão vigente do edital, que a conferência de acesso já
/// encontrou, pode sair agora: publicação do item no ciclo vigente, ordem do preliminar para o definitivo, correção
/// de uma publicação do próprio item e confirmação da política de divulgação.
/// </summary>
/// <remarks>
/// <para>
/// A situação e o impedimento do item são os mesmos que a consulta dos itens previstos mostra, e o
/// pareamento entre preliminar e definitivo vem de <see cref="PreliminaresDaMateria"/>: o que a tela diz
/// que não pode sair é o que o comando recusa. O prazo de recurso que o preliminar abre é calculado aqui. Do
/// definitivo, aqui se confere a ordem depois do preliminar; o fim do prazo de recurso é conferido por
/// <see cref="ConferenciaDosRecursosAntesDoDefinitivo"/>, e os julgamentos o sistema ainda não confere.
/// </para>
/// <para>
/// O tipo vem do item, e o administrador não o escolhe. Nenhum código compara o tipo com um literal: a versão
/// publicada do edital diz se ele congela configuração, se é resultado e se é único, como o catálogo dizia na
/// publicação (ADR-0103). Mudar a classificação no catálogo depois não muda o que vale para o item.
/// </para>
/// </remarks>
public sealed class ConferenciaDoProdutoDoEdital(
    ConfiguracaoVigenteDoProcesso grafos,
    ConferenciaDoTipoDeAto tipos,
    LeituraDosCiclosDosItens ciclos,
    ConferenciaDoAtoCorrigido correcoes,
    CalculoDoPrazoDeRecurso prazos,
    IUserContext usuario)
{
    internal async Task<ProdutoDoEditalConferido> ConferirAsync(
        PublicarProdutoDoEditalCommand command, CorrecaoPedida correcao, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> doAtoCorrigido = await ConferirAtoCorrigidoAsync(command.ProcessoSeletivoId, correcao, cancellationToken).ConfigureAwait(false);
        Result<ItemDeclaradoPelaVersaoVigente> item = await LerItemAsync(command, instante, cancellationToken).ConfigureAwait(false);

        return item.IsFailure
            ? new(item.Errors, [], doAtoCorrigido)
            : await ConferirItemAsync(command, correcao, instante, item.Value!, doAtoCorrigido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ItemDeclaradoPelaVersaoVigente>> LerItemAsync(
        PublicarProdutoDoEditalCommand command, InstanteDoComando instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await grafos.LerAsync(command.ProcessoSeletivoId, instante.Instante, cancellationToken).ConfigureAwait(false);

        return vigente.IsFailure
            ? Result<ItemDeclaradoPelaVersaoVigente>.ValidationFailure(vigente.Errors)
            : await LerCiclosDoItemAsync(vigente.Value!, command, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ItemDeclaradoPelaVersaoVigente>> LerCiclosDoItemAsync(
        ConfiguracaoVigente vigente, PublicarProdutoDoEditalCommand command, CancellationToken cancellationToken)
    {
        ProjecaoDosProdutosPrevistos.Declarado produto = Declarado(vigente.Configuracao, command.ProdutoDoEditalId);
        Result<CiclosDosItensDoEdital> doProcesso = await ciclos.LerAsync(command.ProcessoSeletivoId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);

        return doProcesso.IsFailure
            ? Result<ItemDeclaradoPelaVersaoVigente>.ValidationFailure(doProcesso.Errors)
            : Result<ItemDeclaradoPelaVersaoVigente>.Success(new(vigente, produto, doProcesso.Value!));
    }

    internal async Task<ProdutoDoEditalConferido> ConferirItemAsync(
        PublicarProdutoDoEditalCommand command, CorrecaoPedida correcao, InstanteDoComando instante,
        ItemDeclaradoPelaVersaoVigente item, IReadOnlyList<FieldError> doAtoCorrigido, CancellationToken cancellationToken)
    {
        ConfiguracaoPublicada grafo = item.Vigente.Configuracao;
        Result<TipoAtoPublicadoView> tipo = await TipoAsync(item.Produto, item.Vigente.TiposDeAto, instante.Dia, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> primeiraPublicacao = ConferirPublicacaoDoCicloVigente(correcao, item);
        Result<PrazoAAbrir?> prazo = CalcularPrazo(correcao, primeiraPublicacao.Count > 0, item, instante);
        IReadOnlyList<FieldError> correcaoDoItem = ConferirCorrecaoDoItem(correcao, doAtoCorrigido.Count > 0, item);
        PoliticaConferida politica = tipo.IsSuccess
            ? ConfirmacaoDaPoliticaDeDivulgacao.Conferir(tipo.Value!, command.PoliticaDeDivulgacaoConfirmada, usuario.UserId, grafo)
            : PoliticaConferida.NaoConferida;

        return new(
            [.. tipo.Errors, .. primeiraPublicacao, .. prazo.Errors], politica.Recusas, [.. doAtoCorrigido, .. correcaoDoItem],
            PublicacaoDoItem(item, correcao), tipo.Value, politica.ContaId, prazo.Value, item.SiglaDaUnidadeDaFase())
        { Declarado = item };
    }

    /// <summary>O ato corrigido é conferido sem depender do item: a conferência não lê o que o item declara.</summary>
    private async Task<IReadOnlyList<FieldError>> ConferirAtoCorrigidoAsync(
        Guid processoId, CorrecaoPedida correcao, CancellationToken cancellationToken)
    {
        if (correcao.AtoCorrigidoId is not { } corrigido)
        {
            return [];
        }

        Result<IReadOnlyList<Guid>> conferido = await correcoes.ConferirAsync(processoId, corrigido, cancellationToken).ConfigureAwait(false);

        return conferido.Errors;
    }

    private static IReadOnlyList<FieldError> ConferirPublicacaoDoCicloVigente(CorrecaoPedida correcao, ItemDeclaradoPelaVersaoVigente item) =>
        correcao.Situacao == SituacaoDaCorrecaoPedida.SemCorrecao
            ? PublicacaoDoCicloVigente(item.Produto, item.Vigente.Configuracao, item.Ciclos)
            : [];

    /// <summary>Só a publicação original do ciclo abre prazo; a correção não o abre, nem a publicação que o ciclo já recusou.</summary>
    private Result<PrazoAAbrir?> CalcularPrazo(
        CorrecaoPedida correcao, bool publicacaoRecusada, ItemDeclaradoPelaVersaoVigente item, InstanteDoComando instante) =>
        correcao.Situacao == SituacaoDaCorrecaoPedida.SemCorrecao && !publicacaoRecusada
            ? prazos.Calcular(item.Vigente, item.Produto.Id, instante.Instante)
            : Result<PrazoAAbrir?>.Success(null);

    /// <summary>O ato corrigido ser do item e o preliminar ainda estar aberto só se confere com o ato corrigido aceito.</summary>
    private static IReadOnlyList<FieldError> ConferirCorrecaoDoItem(CorrecaoPedida correcao, bool atoCorrigidoRecusado, ItemDeclaradoPelaVersaoVigente item) =>
        correcao.AtoCorrigidoId is { } corrigido && !atoCorrigidoRecusado
            ? Correcao(item.Produto, corrigido, item.Vigente.Configuracao, item.Ciclos)
            : [];

    /// <summary>
    /// O que o ato registra do item: a correção leva só o item; a publicação original leva o ciclo vigente e, do segundo
    /// ciclo em diante, a publicação do ciclo anterior que ela substitui.
    /// </summary>
    private static PublicacaoDoItemDoEdital PublicacaoDoItem(ItemDeclaradoPelaVersaoVigente item, CorrecaoPedida correcao)
    {
        IdentidadeDoItemDoEdital identidade = item.Produto.Item;
        if (correcao.AtoCorrigidoId is not null)
        {
            return PublicacaoDoItemDoEdital.Correcao(identidade);
        }

        CicloVigenteDoItem ciclo = item.Ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(identidade.Chave));

        return PublicacaoDoItemDoEdital.Original(identidade, ciclo.Numero, ciclo.PublicacaoSubstituida?.Id);
    }

    private static ProjecaoDosProdutosPrevistos.Declarado Declarado(ConfiguracaoPublicada configuracaoPublicada, Guid produtoId) =>
        ProjecaoDosProdutosPrevistos.ProdutoDeclarado(configuracaoPublicada, produtoId)
            ?? throw new InvalidOperationException(
                "A versão publicada não declara o item, embora a conferência de acesso, feita com o processo bloqueado, o tenha encontrado nela.");

    /// <summary>
    /// O tipo do item no dia da publicação: vigora no catálogo e não congela configuração. O catálogo diz se o
    /// tipo existe e o seu nome; se ele congela, se é resultado e se é único, diz a versão publicada do edital.
    /// </summary>
    private async Task<Result<TipoAtoPublicadoView>> TipoAsync(
        ProjecaoDosProdutosPrevistos.Declarado produto,
        IReadOnlyDictionary<string, TipoDeAtoCongelado> tiposCongelados,
        DateOnly diaDaPublicacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(produto);
        ArgumentNullException.ThrowIfNull(tiposCongelados);

        Result<TipoAtoPublicadoView> vigente = await tipos
            .VigenteAsync(produto.AtoCodigo, diaDaPublicacao, cancellationToken)
            .ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return vigente;
        }

        return Classificar(vigente.Value!, produto, tiposCongelados);
    }

    private static Result<TipoAtoPublicadoView> Classificar(
        TipoAtoPublicadoView vigente, ProjecaoDosProdutosPrevistos.Declarado produto,
        IReadOnlyDictionary<string, TipoDeAtoCongelado> tiposCongelados)
    {
        TipoDeAtoCongelado congelado = ClassificacaoCongelada(produto, tiposCongelados);
        TipoAtoPublicadoView tipo = vigente with
        {
            CongelaConfiguracao = congelado.CongelaConfiguracao,
            UnicoPorObjeto = congelado.UnicoPorObjeto,
            EhResultado = congelado.EhResultado,
        };
        return tipo.CongelaConfiguracao
            ? Result<TipoAtoPublicadoView>.Failure(new DomainError(
                AtoDoProcessoErrorCodes.TipoCongelaConfiguracao,
                "O tipo de ato congela configuração e só se publica com a publicação ou a retificação do edital — o item do edital não altera a configuração do processo."))
            : Result<TipoAtoPublicadoView>.Success(tipo);
    }

    private static TipoDeAtoCongelado ClassificacaoCongelada(
        ProjecaoDosProdutosPrevistos.Declarado produto, IReadOnlyDictionary<string, TipoDeAtoCongelado> tiposCongelados) =>
        tiposCongelados.TryGetValue(produto.AtoCodigo, out TipoDeAtoCongelado? congelado)
            ? congelado
            : throw new InvalidOperationException(
                "A versão publicada declara o item sem congelar a classificação do tipo; o envelope lido garante uma entrada por tipo declarado.");

    /// <summary>A publicação do item no ciclo vigente: o ciclo está aberto e, sendo definitivo, o preliminar da matéria já saiu.</summary>
    private static IReadOnlyList<FieldError> PublicacaoDoCicloVigente(
        ProjecaoDosProdutosPrevistos.Declarado produto,
        ConfiguracaoPublicada configuracaoPublicada,
        CiclosDosItensDoEdital ciclos)
    {
        ImpedimentoDoProdutoDto? impedimento = ProjecaoDosProdutosPrevistos
            .ImpedimentoDe(produto, ciclos.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(produto.Item.Chave)), configuracaoPublicada, ciclos);

        return impedimento is null ? [] : [RecusaDoImpedimento(impedimento)];
    }

    /// <summary>
    /// A correção de uma publicação do item: o ato corrigido é do item e, sendo o item um preliminar, o
    /// definitivo que fecha o ciclo dele ainda não saiu (UNI-REQ-0162).
    /// </summary>
    private static IReadOnlyList<FieldError> Correcao(
        ProjecaoDosProdutosPrevistos.Declarado produto,
        Guid atoCorrigidoId,
        ConfiguracaoPublicada configuracaoPublicada,
        CiclosDosItensDoEdital ciclos)
    {
        AtoDoProcesso? original = ciclos.Cadeias.OriginalDoAto(produto.Item, atoCorrigidoId);
        if (original is null)
        {
            return [RecusaDoAtoCorrigido(AtoDoProcessoErrorCodes.AtoCorrigidoNaoEhDoProduto,
                "O ato não é uma publicação deste item do edital, e a correção de um item corrige a publicação dele.")];
        }

        return produto.Papel == PapelDaPublicacaoPrevista.Preliminar
            && ciclos.PreliminarFechado(original, produto.Id, configuracaoPublicada)
            ? [RecusaDoAtoCorrigido(AtoDoProcessoErrorCodes.PreliminarFechadoPeloDefinitivo,
                "O resultado preliminar não pode mais ser corrigido: o definitivo da mesma matéria já foi publicado e fechou o ciclo de recurso. Corrija o resultado definitivo, por errata ou retificação do ato.")]
            : [];
    }

    private static FieldError RecusaDoAtoCorrigido(string codigo, string mensagem) =>
        new(AtoDoProcesso.CampoDoAtoCorrigido, new DomainError(codigo, mensagem));

    /// <summary>A recusa de publicar pelo impedimento do item, sem campo, porque o item vem da rota.</summary>
    internal static FieldError RecusaDoImpedimento(ImpedimentoDoProdutoDto impedimento) =>
        new(null, new DomainError(CodigoDoImpedimento(CatalogoDe<ImpedimentoDoProduto>.Obter(impedimento.Motivo.Codigo)), impedimento.Mensagem));

    private static string CodigoDoImpedimento(ImpedimentoDoProduto motivo) =>
        motivo switch
        {
            ImpedimentoDoProduto.JaPublicado => AtoDoProcessoErrorCodes.ProdutoJaPublicado,
            ImpedimentoDoProduto.PreliminarNaoPublicado => AtoDoProcessoErrorCodes.PreliminarNaoPublicado,
            ImpedimentoDoProduto.TipoDeAtoNaoVigente => "ProcessoSeletivo.TipoDeAtoSemVersaoVigente",
            ImpedimentoDoProduto.PrazoDeRecursoNaoRegistrado => AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado,
            ImpedimentoDoProduto.PrazoDeRecursoAberto => AtoDoProcessoErrorCodes.PrazoDeRecursoAberto,
            ImpedimentoDoProduto.ChamadaNaoIndicada => AtoDoProcessoErrorCodes.ChamadaNaoIndicada,
            _ => throw new ArgumentOutOfRangeException(nameof(motivo), motivo, "Impedimento do item sem código de erro."),
        };
}
