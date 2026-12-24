namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Salva um cálculo da classificação e, com ele, os dados calculados que as inscrições ainda não tinham (ADR-0181).
/// </summary>
public sealed class GravacaoDoCalculoDaClassificacao(
    ICalculosDaClassificacaoRepository calculos, IGravacaoDosDadosCalculados dados, IUnitOfWork unidade)
{
    /// <returns>O cálculo gravado, ou a falha quando uma inscrição mudou depois de lida: a transação inteira precisa ser desfeita.</returns>
    internal async Task<Result<RegistroDaClassificacao>> GravarAsync(CalculoDaClassificacao calculo, TotaisDoCalculoDto totais,
        IReadOnlyList<DadoCalculadoAGravar> calculados, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, int> revisoesLidas = await dados.PrepararAsync(calculados, calculo.CalculadoEm, cancellationToken).ConfigureAwait(false);
        calculos.Adicionar(calculo);
        try { await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false); }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex)) { return InscricaoMudou(); }
        // São centenas de milhares de linhas já salvas: sem isto, o salvamento do fim da transação procuraria mudanças em todas.
        unidade.DescartarAlteracoesNaoSalvas();
        if (!await dados.TentarAvancarRevisoesAsync(revisoesLidas, cancellationToken).ConfigureAwait(false)) return InscricaoMudou();
        return Result<RegistroDaClassificacao>.Success(new(
            new(calculo.Id, calculo.CicloDoItem, calculo.NumeroDoCalculo, CodigoComRotulo<SituacaoDoCalculo>.De(calculo.Situacao), calculo.CalculadoEm, totais), Novo: true));
    }

    private Result<RegistroDaClassificacao> InscricaoMudou()
    {
        unidade.DescartarAlteracoesNaoSalvas();
        return Result<RegistroDaClassificacao>.Failure(new(ConcorrenciaErrorCodes.Conflito,
            "Uma inscrição mudou enquanto a classificação era calculada, e nada foi gravado. Repita a operação."));
    }
}
