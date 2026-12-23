namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A última confirmação e se ela ainda vale. Não diz quem confirmou.</summary>
/// <param name="MotivoDeNaoValer">Nulo quando a confirmação vale.</param>
public sealed record UltimaConfirmacaoDaImportacaoDasNotasDto(
    Guid Id, DateTimeOffset ConfirmadaEm, bool Vale, CodigoComRotulo<MotivoDaConfirmacaoSemValor>? MotivoDeNaoValer);

/// <summary>O que já chegou do INEP numa edição do ENEM.</summary>
/// <param name="PartesDoUltimoEnvio">Em quantas partes o último envio ao INEP foi dividido.</param>
/// <param name="PartesRecebidas">Quantas dessas partes já têm retorno importado.</param>
/// <param name="ConsultaCompleta">
/// Pela mesma regra que impede confirmar; não se deduz das partes. Nula quando as inscrições não puderam ser conferidas.
/// </param>
/// <param name="ConflitosSemDecisao">Quantos conflitos do retorno do INEP esperam decisão da banca.</param>
public sealed record EdicaoNaImportacaoDasNotasDto(
    string Edicao, int PartesDoUltimoEnvio, int PartesRecebidas, bool? ConsultaCompleta, int ConflitosSemDecisao);

/// <summary>Os totais que a presidência lê antes de confirmar.</summary>
/// <param name="InscricoesSemResultadoEmNenhumaEdicao">Nulo enquanto a consulta ao INEP estiver incompleta, porque ainda há quem aguarde resposta.</param>
public sealed record ResumoDaImportacaoDasNotasDto(
    int Inscricoes, IReadOnlyList<EdicaoNaImportacaoDasNotasDto> Edicoes, int? InscricoesSemResultadoEmNenhumaEdicao,
    int ConflitosDecididos, int ConflitosSemDecisao);

/// <summary>O cálculo do primeiro resultado da classificação, que a confirmação inicia.</summary>
/// <param name="CalculoId">O cálculo vigente; nulo quando não há nenhum.</param>
/// <param name="ProdutoId">O item do primeiro resultado da classificação. Não vem para quem não pode consultar a classificação dele.</param>
public sealed record CalculoDoPrimeiroResultadoDto(
    CodigoComRotulo<SituacaoDaClassificacaoDoItem> Situacao, Guid? CalculoId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ProdutoId = null);

/// <summary>A situação da importação das notas da etapa no instante da consulta. A confirmação confere tudo de novo.</summary>
/// <param name="ContaPodeConfirmar">Se a conta tem a permissão e está na presidência em exercício; não diz se há impedimento.</param>
/// <param name="Confirmacao">A última confirmação; nula quando nunca houve.</param>
/// <param name="Impedimentos">
/// O que impede confirmar; vazia quando nada impede. A falta da própria confirmação não aparece aqui: ela se vê em <c>confirmacao</c> nula
/// ou com <c>vale</c> falso.
/// </param>
/// <param name="Avisos">O que não impede confirmar, mas impede calcular. Nula quando as inscrições não puderam ser conferidas.</param>
/// <param name="ConferidoEm">O instante a que a resposta se refere.</param>
public sealed record SituacaoDaImportacaoDasNotasDto(
    bool ContaPodeConfirmar, UltimaConfirmacaoDaImportacaoDasNotasDto? Confirmacao, IReadOnlyList<CausaDoImpedimentoDoCalculoDto> Impedimentos,
    IReadOnlyList<CausaDoImpedimentoDoCalculoDto>? Avisos, ResumoDaImportacaoDasNotasDto Resumo, CalculoDoPrimeiroResultadoDto Calculo,
    DateTimeOffset ConferidoEm);

/// <summary>Se o cálculo que a confirmação iniciou ainda está em andamento.</summary>
/// <param name="ConferidoEm">O instante a que a resposta se refere.</param>
public sealed record AndamentoDoCalculoDaClassificacaoDto(bool EmAndamento, DateTimeOffset ConferidoEm);
