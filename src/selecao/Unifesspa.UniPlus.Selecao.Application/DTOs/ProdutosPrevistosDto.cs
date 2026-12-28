namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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

    /// <summary>O edital previa recurso contra o preliminar, e a publicação dele não registrou o prazo.</summary>
    [CodigoDeContrato("PRAZO_DE_RECURSO_NAO_REGISTRADO", "Prazo de recurso não registrado", Descricao = "O prazo de recurso contra o resultado preliminar não foi registrado.")]
    PrazoDeRecursoNaoRegistrado,

    /// <summary>O definitivo só sai depois que termina o prazo de recurso contra o preliminar.</summary>
    [CodigoDeContrato("PRAZO_DE_RECURSO_ABERTO", "Prazo de recurso aberto", Descricao = "O prazo de recurso contra o resultado preliminar ainda não terminou.")]
    PrazoDeRecursoAberto,

    /// <summary>O definitivo só sai depois que todos os recursos contra o preliminar são julgados.</summary>
    [CodigoDeContrato("RECURSOS_SEM_JULGAMENTO", "Recursos sem julgamento", Descricao = "Há recurso contra o resultado preliminar sem julgamento.")]
    RecursosSemJulgamento,

    /// <summary>O resultado de uma fase organizada em chamadas é publicado para cada chamada, e o pedido não indica qual.</summary>
    [CodigoDeContrato("CHAMADA_NAO_INDICADA", "Chamada não indicada", Descricao = "O resultado é publicado para cada chamada da fase, e é preciso indicar a chamada.")]
    ChamadaNaoIndicada,

    /// <summary>O ato de convocação de uma fase em chamadas sai com cada chamada, e nunca sozinho.</summary>
    [CodigoDeContrato("PUBLICADO_COM_A_CHAMADA", "Publicado com a chamada", Descricao = "O ato de convocação é publicado junto com a chamada.")]
    PublicadoComAChamada,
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

/// <summary>Identificação de um resultado que aceita novo ciclo na retificação.</summary>
/// <param name="FaseChave">Chave da fase, quando o resultado pertence a uma fase.</param>
/// <param name="EtapaChave">Chave da etapa, quando o resultado pertence a uma etapa.</param>
/// <param name="AtoCodigo">Código do tipo de ato do resultado.</param>
/// <param name="Papel">Papel do resultado na publicação.</param>
public sealed record CicloNovoNaRetificacaoDto(
    string? FaseChave, string? EtapaChave, string AtoCodigo,
    [property: AceitaCodigosDe<PapelDaPublicacaoPrevista>] string Papel);

/// <summary>O prazo de recurso aberto pela publicação de um resultado preliminar, com os instantes em UTC.</summary>
/// <param name="InicioDaAdmissao">Primeiro instante em que o recurso é aceito: o da publicação.</param>
/// <param name="InicioDaContagem">Instante em que a contagem do prazo começa.</param>
/// <param name="EncerraEm">Primeiro instante em que o recurso não é mais aceito.</param>
public sealed record PrazoDeRecursoAbertoDto(
    [property: Description("Primeiro instante em que o recurso é aceito: o da publicação do resultado.")]
    DateTimeOffset InicioDaAdmissao,
    [property: Description("Instante em que a contagem do prazo começa.")]
    DateTimeOffset InicioDaContagem,
    [property: Description("Primeiro instante em que o recurso não é mais aceito.")]
    DateTimeOffset EncerraEm)
{
    internal static PrazoDeRecursoAbertoDto De(PrazoDeRecurso prazo) =>
        new(prazo.InicioDaAdmissao, prazo.InicioDaContagem, prazo.FimExclusivo);
}

/// <summary>
/// Um item que o edital declara publicar, congelado com um <c>Id</c> próprio, e a situação dele no
/// registro dos atos do processo.
/// </summary>
/// <param name="Id">Identificador congelado do produto na versão vigente.</param>
/// <param name="TipoCodigo">Código do tipo do ato que o item publica.</param>
/// <param name="TipoNome">Nome do tipo do ato; nulo quando o catálogo não o tem vigente e nenhum ato o registrou.</param>
/// <param name="Papel">Código do papel (<c>PRELIMINAR</c> abre o prazo de recurso, <c>DEFINITIVO</c> o encerra); nulo quando o ato não é resultado.</param>
/// <param name="Situacao">Aberto ou publicado, no ciclo vigente.</param>
/// <param name="Ciclo">O ciclo vigente do item: 1 até a retificação exigir novo resultado, depois o ciclo seguinte.</param>
/// <param name="Ato">A publicação original do ciclo vigente; nula enquanto o ciclo está aberto.</param>
/// <param name="PublicacoesAnteriores">As publicações originais dos ciclos que o ciclo vigente substituiu, da mais antiga à mais nova.</param>
/// <param name="Correcoes">Os atos que corrigem a publicação do ciclo vigente, do mais antigo para o mais recente.</param>
/// <param name="PodePublicar">Se o item pode ser publicado agora.</param>
/// <param name="Impedimento">O motivo de não poder; nulo quando pode.</param>
/// <param name="CicloNovoNaRetificacao">O objeto a devolver em ciclosNovos; nulo quando o item não aceita novo ciclo.</param>
/// <param name="PrazoDeRecurso">O prazo de recurso aberto pela publicação do ciclo vigente; nulo quando não há.</param>
/// <param name="DecideClassificacao">
/// Se o item publica o resultado da classificação, e por isso tem cálculo. Não garante que um pedido de cálculo seja aceito agora.
/// </param>
/// <param name="PublicadoComCalculo">
/// Se a publicação do ciclo vigente tem cálculo ligado; nulo quando o item não decide a classificação ou ainda não foi publicado no ciclo.
/// </param>
/// <param name="AvisoAntesDePublicar">O aviso a quem vai publicar o item; não impede a publicação.</param>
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
    ImpedimentoDoProdutoDto? Impedimento,
    [property: Description("Resultado preliminar que aceita novo ciclo de recurso. Para declarar o novo ciclo deste resultado, inclua este objeto como está em ciclosNovos ao retificar. Nulo quando o item não aceita novo ciclo.")]
    CicloNovoNaRetificacaoDto? CicloNovoNaRetificacao,
    [property: Description("Prazo de recurso aberto pela publicação do ciclo vigente, como foi gravado; a correção do ato e a retificação posterior não o alteram. Nulo quando o item ainda não foi publicado no ciclo, quando não cabe recurso contra ele e quando o resultado foi publicado antes de o sistema registrar os prazos.")]
    PrazoDeRecursoAbertoDto? PrazoDeRecurso,
    [property: Description("Se o item publica o resultado da classificação. Não garante que um pedido de cálculo seja aceito agora.")]
    bool DecideClassificacao,
    [property: Description("true: a publicação do ciclo vigente tem cálculo ligado. false: foi publicada sem cálculo ligado. Nulo: o item não decide a classificação, ou ainda não foi publicado no ciclo vigente.")]
    bool? PublicadoComCalculo,
    [property: Description("Aviso a mostrar a quem vai publicar o resultado, sem impedir a publicação: com a configuração vigente, ninguém conseguiria recorrer dele pelo sistema. Nulo quando não há o que avisar ou quando o item já foi publicado no ciclo.")]
    string? AvisoAntesDePublicar)
{
    /// <summary>Prazo que a publicação do resultado abriria no instante da consulta.</summary>
    [Description("Prazo que a publicação abriria no instante da consulta. Nulo para resultado definitivo, sem recurso, já publicado no ciclo vigente ou quando o calendário não cobre o prazo.")]
    public PrazoPrevistoDoRecursoDto? PrazoPrevistoDoRecurso { get; init; }

    /// <summary>Se a versão vigente declara recurso contra este resultado preliminar.</summary>
    [Description("A versão vigente declara recurso contra este resultado preliminar. É falso para resultado definitivo e preliminar sem recurso. O valor continua verdadeiro após a publicação quando a versão vigente declara recurso.")]
    public bool CabeRecurso { get; init; }
}

/// <summary>Os itens previstos de uma etapa.</summary>
public sealed record EtapaComProdutosPrevistosDto(
    Guid Id,
    string Nome,
    int? Ordem,
    IReadOnlyList<ProdutoPrevistoDto> Produtos);

/// <summary>Os itens previstos de uma fase do cronograma e os das etapas dela.</summary>
/// <param name="Id">Identificador da fase na versão vigente.</param>
/// <param name="Codigo">Código da fase.</param>
/// <param name="Ordem">A posição da fase no cronograma.</param>
/// <param name="Produtos">Os itens que a própria fase publica.</param>
/// <param name="Etapas">As etapas da fase, com os itens de cada uma.</param>
/// <param name="UnidadeResponsavel">A unidade que responde pela fase na versão vigente; nula quando a versão não a declara.</param>
/// <param name="TemPermissaoParaPublicar">Se quem consulta tem a permissão de publicar os itens da fase e das etapas dela.</param>
public sealed record FaseComProdutosPrevistosDto(
    Guid Id,
    string Codigo,
    int Ordem,
    IReadOnlyList<ProdutoPrevistoDto> Produtos,
    IReadOnlyList<EtapaComProdutosPrevistosDto> Etapas,
    [property: Description("Unidade responsável pela fase na versão publicada vigente. Nula quando a versão não a declara.")]
    UnidadeResponsavelDto? UnidadeResponsavel,
    [property: Description("Se quem consulta tem a permissão de publicar os itens desta fase e das etapas dela. Se cada item pode ser publicado agora está em podePublicar.")]
    bool TemPermissaoParaPublicar)
{
    /// <summary>Início da fase no cronograma da versão vigente.</summary>
    [Description("Início da fase no cronograma da versão vigente; nulo quando não há data declarada.")]
    public DateTimeOffset? InicioDaFase { get; init; }
}

/// <summary>
/// Os itens que a versão vigente do edital declara publicar, agrupados pela fase do cronograma. Quem só publica em algumas
/// fases recebe apenas essas fases; quem só consulta a classificação recebe, das fases em cuja unidade a consulta, apenas os
/// itens que a decidem, e a lista vem vazia quando nenhum a decide.
/// </summary>
/// <param name="NomeDoProcesso">O nome do processo seletivo.</param>
/// <param name="NumeroDaVersao">Número da versão vigente de onde vêm as declarações.</param>
/// <param name="PoliticaDeDivulgacao">
/// A política de divulgação do certame congelada na versão vigente — o que o administrador vê e confirma
/// antes de publicar um resultado.
/// </param>
/// <param name="Fases">As fases do cronograma, em ordem.</param>
/// <param name="EtapasSemFase">As etapas que não declaram fase, quando o edital as tem; vazia para quem não acompanha o processo inteiro.</param>
public sealed record ProdutosPrevistosDoProcessoDto(
    string NomeDoProcesso,
    int NumeroDaVersao,
    ConfiguracaoDivulgacaoDto PoliticaDeDivulgacao,
    IReadOnlyList<FaseComProdutosPrevistosDto> Fases,
    IReadOnlyList<EtapaComProdutosPrevistosDto> EtapasSemFase);
