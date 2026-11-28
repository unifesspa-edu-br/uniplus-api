namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Onde um item que o edital declara publicar está no registro dos atos do processo.</summary>
public enum SituacaoDoProdutoPrevisto
{
    /// <summary>Nenhum ato do processo cumpre o item no ciclo vigente.</summary>
    [CodigoDeContrato("ABERTO", "Aberta", Descricao = "A publicação prevista ainda não foi realizada no ciclo vigente.")]
    Aberto,

    /// <summary>Um ato do processo cumpre o item no ciclo vigente.</summary>
    [CodigoDeContrato("PUBLICADO", "Publicada", Descricao = "A publicação prevista foi realizada no ciclo vigente.")]
    Publicado,
}

/// <summary>Por que um item que o edital declara publicar não pode ser publicado agora.</summary>
public enum ImpedimentoDoProduto
{
    /// <summary>O item já foi publicado no ciclo vigente: corrigi-lo é uma errata ou retificação do ato.</summary>
    [CodigoDeContrato("JA_PUBLICADO", "Já publicada", Descricao = "A publicação prevista já foi realizada.")]
    JaPublicado,

    /// <summary>O definitivo de uma matéria só sai depois do preliminar dela no ciclo vigente, que ainda não foi publicado.</summary>
    [CodigoDeContrato("PRELIMINAR_NAO_PUBLICADO", "Preliminar não publicado", Descricao = "O resultado preliminar ainda não foi publicado.")]
    PreliminarNaoPublicado,

    /// <summary>O catálogo de Publicações não tem versão vigente do tipo do ato.</summary>
    [CodigoDeContrato("TIPO_DE_ATO_NAO_VIGENTE", "Tipo de ato não vigente", Descricao = "O tipo de ato não tem versão vigente.")]
    TipoDeAtoNaoVigente,
}

/// <summary>O motivo pelo qual o item não pode ser publicado agora.</summary>
/// <param name="Motivo">O motivo, em vocabulário fechado.</param>
/// <param name="Mensagem">O motivo, em texto para quem opera.</param>
public sealed record ImpedimentoDoProdutoDto(CodigoComRotulo<ImpedimentoDoProduto> Motivo, string Mensagem)
{
    public ImpedimentoDoProdutoDto(ImpedimentoDoProduto motivo, string mensagem)
        : this(CodigoComRotulo<ImpedimentoDoProduto>.De(motivo), mensagem)
    {
    }
}

/// <summary>
/// Um item que o edital declara publicar, congelado com um <c>Id</c> próprio, e a situação dele no
/// registro dos atos do processo.
/// </summary>
/// <param name="Id">Identificador congelado do produto na versão vigente.</param>
/// <param name="TipoCodigo">Código do tipo do ato que o item publica.</param>
/// <param name="TipoNome">Nome do tipo do ato; nulo quando o catálogo não o tem vigente e nenhum ato o registrou.</param>
/// <param name="Papel">Token canônico (<c>PRELIMINAR</c> abre o prazo de recurso, <c>DEFINITIVO</c> o encerra); nulo quando o ato não é resultado.</param>
/// <param name="Situacao">Aberto ou publicado, no ciclo vigente.</param>
/// <param name="Ciclo">O ciclo vigente do item: 1 até a retificação exigir novo resultado, depois o ciclo seguinte.</param>
/// <param name="Ato">A publicação original do ciclo vigente; nula enquanto o ciclo está aberto.</param>
/// <param name="PublicacoesAnteriores">As publicações originais dos ciclos que o ciclo vigente substituiu, da mais antiga à mais nova.</param>
/// <param name="Correcoes">Os atos que corrigem a publicação do ciclo vigente, do mais antigo para o mais recente.</param>
/// <param name="PodePublicar">Se o item pode ser publicado agora.</param>
/// <param name="Impedimento">O motivo de não poder; nulo quando pode.</param>
public sealed record ProdutoPrevistoDto(
    Guid Id,
    string TipoCodigo,
    string? TipoNome,
    CodigoComRotulo<PapelDaPublicacaoPrevista>? Papel,
    CodigoComRotulo<SituacaoDoProdutoPrevisto> Situacao,
    int Ciclo,
    AtoDoProcessoDto? Ato,
    IReadOnlyList<AtoDoProcessoDto> PublicacoesAnteriores,
    IReadOnlyList<AtoDoProcessoDto> Correcoes,
    bool PodePublicar,
    ImpedimentoDoProdutoDto? Impedimento);

/// <summary>Os itens previstos de uma etapa.</summary>
public sealed record EtapaComProdutosPrevistosDto(
    Guid Id,
    string Nome,
    int? Ordem,
    IReadOnlyList<ProdutoPrevistoDto> Produtos);

/// <summary>Os itens previstos de uma fase do cronograma e os das etapas dela.</summary>
public sealed record FaseComProdutosPrevistosDto(
    Guid Id,
    string Codigo,
    int Ordem,
    IReadOnlyList<ProdutoPrevistoDto> Produtos,
    IReadOnlyList<EtapaComProdutosPrevistosDto> Etapas);

/// <summary>
/// Os itens que a versão vigente do edital declara publicar, agrupados pela fase do cronograma.
/// </summary>
/// <param name="NumeroDaVersao">Número da versão vigente de onde vêm as declarações.</param>
/// <param name="PoliticaDeDivulgacao">
/// A política de divulgação do certame congelada na versão vigente — o que o administrador vê e confirma
/// antes de publicar um resultado.
/// </param>
/// <param name="Fases">As fases do cronograma, em ordem.</param>
/// <param name="EtapasSemFase">As etapas que não declaram fase, quando o edital as tem.</param>
public sealed record ProdutosPrevistosDoProcessoDto(
    int NumeroDaVersao,
    ConfiguracaoDivulgacaoDto PoliticaDeDivulgacao,
    IReadOnlyList<FaseComProdutosPrevistosDto> Fases,
    IReadOnlyList<EtapaComProdutosPrevistosDto> EtapasSemFase);
