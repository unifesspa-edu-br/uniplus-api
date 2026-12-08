namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Onde um tipo de documento ou dado do candidato está no circuito de aprovação da proteção de dados (ADR-0153): a
/// situação, os instantes de cada passo, a classificação que o Representante do controlador recomendou no ajuste e a
/// justificativa da decisão. Quem agiu fica registrado e não sai na resposta.
/// </summary>
/// <param name="Situacao">Código e rótulo da situação da aprovação.</param>
/// <param name="Ciclo">O ciclo de aprovação corrente, que a manifestação e a decisão informam ao se registrar.</param>
/// <param name="ClassificacaoRecomendada">Código e rótulo da classificação, quando o ajuste foi recomendado.</param>
/// <param name="Justificativa">
/// Motivo do ajuste ou da devolução, quando o Representante do controlador o escreveu; sempre presente na
/// devolução. A justificativa da aprovação sai no ato da decisão.
/// </param>
/// <param name="ManifestadaEm">Instante da última manifestação técnica do ciclo; nulo sem manifestação.</param>
/// <param name="ManifestacaoDesfavoravel">Se há manifestação vigente recomenda ajuste ou recomenda não uso no ciclo.</param>
/// <param name="ManifestacoesNoCiclo">
/// Quantas manifestações técnicas (registros e substituições) o ciclo recebeu; a decisão a informa como foi lida.
/// </param>
public sealed record AprovacaoDaProtecaoDto(
    CodigoComRotulo<SituacaoDaAprovacao> Situacao,
    int Ciclo,
    DateTimeOffset? SolicitadaEm,
    DateTimeOffset? DecididaEm,
    CodigoComRotulo<ClassificacaoDeProtecao>? ClassificacaoRecomendada,
    string? Justificativa,
    DateTimeOffset? AceitaEm,
    DateTimeOffset? ManifestadaEm,
    bool ManifestacaoDesfavoravel,
    int ManifestacoesNoCiclo);

/// <summary>Um tipo de documento ou dado do candidato com a proteção que aguarda aprovação.</summary>
/// <param name="Tipo"><c>TIPO_DOCUMENTO</c> ou <c>DADO_DO_CANDIDATO</c>.</param>
public sealed record ItemDaProtecaoDoCatalogoDto(
    string Tipo,
    Guid Id,
    string Codigo,
    string Nome,
    CodigoComRotulo<ClassificacaoDeProtecao> ClassificacaoProtecao,
    string FinalidadeTratamento,
    CodigoComRotulo<HipoteseLegalTratamento> HipoteseLegal,
    AprovacaoDaProtecaoDto Aprovacao);

/// <summary>
/// Um tipo de documento ou dado do candidato que o administrador do cadastro escolheu enviar à proteção de dados.
/// </summary>
/// <param name="Cadastro"><c>TIPO_DOCUMENTO</c> ou <c>DADO_DO_CANDIDATO</c>; comparado sem os espaços das pontas.</param>
/// <param name="Id">Identificador do tipo de documento ou do dado; ausente ou nulo é recusado como obrigatório.</param>
public sealed record ItemParaSolicitarDto(string? Cadastro, Guid? Id);

/// <summary>O que a solicitação levou à proteção de dados: a quantidade de itens de cada cadastro.</summary>
public sealed record SolicitacaoDaProtecaoDto(int TiposDeDocumento, int Dados);

/// <summary>
/// O que o Representante do controlador precisa ver para decidir sobre um tipo de documento ou dado do candidato
/// (ADR-0153): a proteção proposta, a situação da aprovação e o que o item é. Exatamente um dos blocos <paramref
/// name="Dado"/> e <paramref name="TipoDocumento"/> vem preenchido, conforme o <paramref name="Tipo"/>. Quem enviou ou
/// decidiu fica registrado e não sai na resposta.
/// </summary>
/// <param name="Tipo"><c>TIPO_DOCUMENTO</c> ou <c>DADO_DO_CANDIDATO</c>.</param>
/// <param name="Dado">O que é o dado; nulo no tipo de documento.</param>
/// <param name="TipoDocumento">O que o tipo de documento pede ao candidato; nulo no dado.</param>
/// <param name="Atos">Todos os atos registrados do item, em ordem cronológica.</param>
/// <param name="ManifestacoesVigentes">As manifestações técnicas vigentes do ciclo corrente, da mais antiga à mais recente.</param>
public sealed record DetalheDaProtecaoDoCatalogoDto(
    string Tipo,
    Guid Id,
    string Codigo,
    string Nome,
    string? Descricao,
    CodigoComRotulo<ClassificacaoDeProtecao> ClassificacaoProtecao,
    CodigoComRotulo<HipoteseLegalTratamento> HipoteseLegal,
    string FinalidadeTratamento,
    AprovacaoDaProtecaoDto Aprovacao,
    DetalheDoDadoDto? Dado,
    DetalheDoTipoDeDocumentoDto? TipoDocumento,
    IReadOnlyList<AtoDaProtecaoDto> Atos,
    IReadOnlyList<ManifestacaoDaProtecaoDto> ManifestacoesVigentes);

/// <summary>O dado, para quem avalia a proteção: o tipo do dado, como é exibido e os valores possíveis.</summary>
/// <param name="Dominio">O tipo do dado, com código e rótulo.</param>
/// <param name="Cardinalidade">Se o dado recebe um valor ou vários, com código e rótulo.</param>
/// <param name="SemeadoPeloSistema"><c>true</c> no dado que o sistema semeou e mantém.</param>
/// <param name="ComponenteExibicao">Código e rótulo do componente de exibição, quando o dado declara um.</param>
/// <param name="Valores">Os valores possíveis ativos, na ordem do cadastro; vazio no dado sem conjunto fechado.</param>
public sealed record DetalheDoDadoDto(
    CodigoComRotulo<TipoDoDado> Dominio,
    CodigoComRotulo<QuantidadeDeValores> Cardinalidade,
    bool SemeadoPeloSistema,
    CodigoComRotulo<ComponenteDeExibicao>? ComponenteExibicao,
    IReadOnlyList<DetalheDoValorDoDadoDto> Valores);

/// <summary>Um valor possível do dado: o código, o rótulo e a orientação ao candidato.</summary>
public sealed record DetalheDoValorDoDadoDto(string Codigo, string? Descricao, string? Orientacao);

/// <summary>O tipo de documento, para quem avalia a proteção: a categoria e o que é pedido ao candidato.</summary>
/// <param name="Categoria">Código da categoria do documento no cadastro de categorias.</param>
/// <param name="FormatosAceitos">Formatos de arquivo aceitos.</param>
/// <param name="TamanhoMaximoBytes">Tamanho máximo do arquivo em bytes.</param>
/// <param name="TamanhoMaximoFormatado">Tamanho máximo apresentado em MB ou em KB.</param>
public sealed record DetalheDoTipoDeDocumentoDto(string Categoria, [property: AceitaCodigosDe<FormatoDoTipoDeDocumento>] IReadOnlyList<string> FormatosAceitos, long TamanhoMaximoBytes, string TamanhoMaximoFormatado);

/// <summary>
/// Um ato do circuito de aprovação da proteção de dados de um tipo de documento ou dado do candidato, registrado de
/// forma permanente (ADR-0153). O nome de quem agiu é o que o token trazia no instante do ato; o identificador de quem
/// agiu fica registrado e não sai na resposta.
/// </summary>
/// <param name="Ato">Token canônico: <c>SOLICITACAO</c>, <c>APROVACAO</c>, <c>AJUSTE_RECOMENDADO</c>, <c>DEVOLUCAO</c> ou <c>ACEITE</c>.</param>
/// <param name="AtorNome">Nome de quem agiu; nulo quando o token não trazia nome.</param>
/// <param name="ClassificacaoProtecao">Classificação do item no instante do ato; na decisão, a que o Representante do controlador conferiu.</param>
/// <param name="Ciclo">O ciclo de aprovação em que o ato aconteceu.</param>
/// <param name="ClassificacaoRecomendada">Código e rótulo da classificação recomendada, só no ajuste recomendado.</param>
/// <param name="Justificativa">Motivo da decisão: na devolução, sempre; na aprovação e no ajuste, se escrito.</param>
/// <param name="DianteDeManifestacaoDesfavoravel">Se a decisão foi tomada com manifestação desfavorável vigente.</param>
public sealed record AtoDaProtecaoDto(
    string Ato,
    DateTimeOffset Instante,
    string? AtorNome,
    int Ciclo,
    CodigoComRotulo<ClassificacaoDeProtecao> ClassificacaoProtecao,
    CodigoComRotulo<HipoteseLegalTratamento> HipoteseLegal,
    string FinalidadeTratamento,
    CodigoComRotulo<ClassificacaoDeProtecao>? ClassificacaoRecomendada,
    string? Justificativa,
    bool DianteDeManifestacaoDesfavoravel);

/// <summary>
/// Uma decisão do Representante do controlador (aprovação, ajuste recomendado ou devolução) com o item a que se
/// refere. O código e o nome são os do item no instante da decisão.
/// </summary>
/// <param name="Cadastro"><c>TIPO_DOCUMENTO</c> ou <c>DADO_DO_CANDIDATO</c>.</param>
public sealed record DecisaoDaProtecaoDto(
    string Cadastro,
    Guid ItemId,
    string ItemCodigo,
    string ItemNome,
    string Ato,
    DateTimeOffset Instante,
    string? AtorNome,
    int Ciclo,
    CodigoComRotulo<ClassificacaoDeProtecao> ClassificacaoProtecao,
    CodigoComRotulo<HipoteseLegalTratamento> HipoteseLegal,
    string FinalidadeTratamento,
    CodigoComRotulo<ClassificacaoDeProtecao>? ClassificacaoRecomendada,
    string? Justificativa,
    bool DianteDeManifestacaoDesfavoravel);
