namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

/// <summary>Como a permissão mudou no catálogo: a classe e o escopo, de e para.</summary>
public sealed record MudancaDaPermissaoDto(
    CodigoComRotulo<ClassificacaoDeProtecao> ClassificacaoAnterior,
    CodigoComRotulo<ClassificacaoDeProtecao> ClassificacaoNova,
    bool DeUnidadeAnterior,
    bool DeUnidadeNovo);

/// <summary>Um item da fila de uma etapa: o perfil e a permissão reclassificada, com as concessões que ainda aguardam a etapa.</summary>
public sealed record ItemDaFilaDeReclassificacoesDto(
    Guid Id,
    Guid PerfilId,
    string PerfilNome,
    string Codigo,
    MudancaDaPermissaoDto Mudanca,
    DateTimeOffset Instante,
    int ConcessoesAguardando);

/// <summary>A permissão como a versão a guardou.</summary>
public sealed record PermissaoDaVersaoEmUsoDto(string Codigo, CodigoComRotulo<ClassificacaoDeProtecao> Classificacao, bool DeUnidade);

/// <summary>Uma versão do perfil em uso, com todas as permissões e o caminho do documento instituidor.</summary>
public sealed record VersaoEmUsoDto(
    Guid Id,
    int Numero,
    CodigoComRotulo<SituacaoDaVersao> Situacao,
    IReadOnlyList<PermissaoDaVersaoEmUsoDto> Permissoes,
    string? LinkDoDocumento);

/// <summary>Uma concessão suspensa pela reclassificação, com as etapas que a base dela exige e as já decididas.</summary>
public sealed record ConcessaoSuspensaDto(
    Guid ConcessaoId,
    string? BeneficiarioNome,
    CodigoComRotulo<TipoDeEscopo> EscopoTipo,
    Guid? UnidadeId,
    int? Versao,
    IReadOnlyList<CodigoComRotulo<EtapaDaVersao>> EtapasExigidas,
    IReadOnlyList<CodigoComRotulo<EtapaDaVersao>> EtapasDecididas,
    bool EhDoLeitor);

/// <summary>O detalhe da reclassificação para quem a revê.</summary>
public sealed record ReclassificacaoDto(
    Guid Id,
    Guid PerfilId,
    string PerfilNome,
    string Codigo,
    MudancaDaPermissaoDto Mudanca,
    DateTimeOffset Instante,
    bool Vigente,
    IReadOnlyList<VersaoEmUsoDto> Versoes,
    IReadOnlyList<ConcessaoSuspensaDto> Concessoes);

/// <summary>Decide uma etapa para as concessões da lista ou, com <c>Todas</c>, para as que a aguardam.</summary>
public sealed record DecidirReclassificacaoRequest(
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Etapa,
    [property: ObrigatorioNoContrato, Description(TextosDoContrato.CampoObrigatorio)] string? Resultado,
    bool Todas,
    IReadOnlyList<Guid>? Concessoes = null,
    string? Motivo = null);

/// <summary>O que a decisão fez: as concessões decididas, as que ganharam a base nova e as que o lote deixou de fora.</summary>
public sealed record DecisaoDaReclassificacaoDto(
    Guid LoteId,
    IReadOnlyList<Guid> Decididas,
    IReadOnlyList<Guid> Liberadas,
    IReadOnlyList<Guid> ParaOutraPessoa,
    IReadOnlyList<Guid> PuladasPorEscopo);

/// <summary>
/// Uma divergência da governança para a tela. Na divergência de classificação vêm só <c>ClassificacaoAnterior</c> e
/// <c>ClassificacaoNova</c>; na de escopo, só <c>DeUnidadeAnterior</c> e <c>DeUnidadeNovo</c> (se a permissão vale por
/// unidade); na de composição nenhum dos quatro.
/// </summary>
public sealed record DivergenciaDaGovernancaDto(
    Guid Id,
    Guid PerfilId,
    string PerfilNome,
    string Codigo,
    CodigoComRotulo<TipoDeDivergencia> Tipo,
    CodigoComRotulo<ClassificacaoDeProtecao>? ClassificacaoAnterior,
    CodigoComRotulo<ClassificacaoDeProtecao>? ClassificacaoNova,
    bool? DeUnidadeAnterior,
    bool? DeUnidadeNovo,
    DateTimeOffset Instante);
