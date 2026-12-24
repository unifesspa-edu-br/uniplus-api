namespace Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um curso num cálculo registrado, com a configuração publicada que o cálculo leu e as pessoas pedidas dele.</summary>
internal sealed record CursoNoCalculoLido(
    CalculoDaClassificacao Calculo, Guid OfertaCursoOrigemId, ConfiguracaoPublicada Configuracao, IReadOnlyList<PessoaDoCurso> Pessoas)
{
    internal bool CalculoConcluido => Calculo.Situacao == SituacaoDoCalculo.Concluido;
}

/// <summary>
/// Acha um curso num cálculo do item do edital. Não autoriza: quem chama já decidiu a permissão (ADR-0078). Não precisa ler tudo no mesmo
/// instante, porque nem o cálculo registrado nem a versão publicada mudam.
/// </summary>
public sealed class LeituraDoCursoNoCalculo(
    ConfiguracaoVigenteDoProcesso configuracoes, ILeitorDosCalculosDaClassificacao calculos, ILeitorDasPessoasDoCurso pessoas)
{
    /// <param name="inscricaoId">Nula para ler todas as pessoas do curso.</param>
    internal async Task<Result<CursoNoCalculoLido>> LerAsync(
        Guid processoSeletivoId, ItemDaClassificacao item, CursoDeUmCalculo curso, Guid? inscricaoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> doItem = await configuracoes.LerDaVersaoAsync(processoSeletivoId, item.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (doItem.IsFailure) return Result<CursoNoCalculoLido>.Failure(doItem.Error!);
        CalculoDaClassificacao? calculo = await calculos.ObterSemQuantidadesAsync(processoSeletivoId,
            LeituraDaOcorrenciaDoItem.Chave(item.ProdutoId, doItem.Value!), curso.CalculoId, cancellationToken).ConfigureAwait(false);
        if (calculo is null) return Result<CursoNoCalculoLido>.Failure(ConsultaDosCalculosDaClassificacao.NaoEncontrado());
        // As modalidades e as regras são as do edital que o cálculo leu, e não as do atual.
        Result<ConfiguracaoVigente> doCalculo = await configuracoes.LerDaVersaoAsync(processoSeletivoId, calculo.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (doCalculo.IsFailure) return Result<CursoNoCalculoLido>.Failure(doCalculo.Error!);
        return await pessoas.ListarAsync(processoSeletivoId, calculo.Id, curso.OfertaCursoOrigemId, inscricaoId, cancellationToken).ConfigureAwait(false) is { } lidas
            ? Result<CursoNoCalculoLido>.Success(new(calculo, curso.OfertaCursoOrigemId, doCalculo.Value!.Configuracao, lidas))
            : Result<CursoNoCalculoLido>.Failure(new(CalculoDaClassificacaoErrorCodes.CursoForaDoCalculo, "O curso não faz parte deste cálculo."));
    }
}
