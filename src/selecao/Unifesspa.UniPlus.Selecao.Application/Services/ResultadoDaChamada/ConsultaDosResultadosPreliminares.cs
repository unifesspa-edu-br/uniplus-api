namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Lista os resultados preliminares consolidados por chamada das fases em que a pessoa pode publicar. A versão vigente diz só em que fases
/// ela pode; o resultado e o prazo de cada chamada saem da versão que a chamada fixou. O número de consultas ao banco não muda com o de
/// chamadas.
/// </summary>
public sealed class ConsultaDosResultadosPreliminares(
    ConfiguracaoVigenteDoProcesso vigentes, IVerificadorDeAcesso verificador, ChamadasDoProcesso chamadas,
    LeituraDosCiclosDosItens leituraDosCiclos, TimeProvider relogio)
{
    /// <summary>
    /// Sem nenhuma fase em que a pessoa possa publicar, a recusa é a mesma do processo que não existe. A versão que existe e não pôde
    /// ser lida é falha própria.
    /// </summary>
    public async Task<Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>> ListarAsync(Guid processoId, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow();
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, agora, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Falha(ConfiguracaoVigenteDoProcesso.EhAusencia(vigente.Error!) ? ResultadoDaChamadaErrors.NaoEncontrado() : vigente.Error!);
        }

        IReadOnlyList<FaseCronograma> fases = await AcessoEmAlgumaFase.ExigirFasesPermitidasAsync(
            verificador, vigente.Value!.Configuracao, processoId, PermissaoSelecao.DocumentosDaFasePublicar, cancellationToken).ConfigureAwait(false);

        return fases.Count == 0
            ? Falha(ResultadoDaChamadaErrors.NaoEncontrado())
            : await DasFasesAsync(new(processoId, vigente.Value!.NumeroDaVersao, agora), fases, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>> DasFasesAsync(
        LeituraDoProcesso leitura, IReadOnlyList<FaseCronograma> fases, CancellationToken cancellationToken)
    {
        ChamadasLidas lidas = await chamadas.LerAsync(leitura.ProcessoId, leitura.Agora, cancellationToken).ConfigureAwait(false);
        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos
            .LerAsync(leitura.ProcessoId, leitura.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);

        return ciclos.IsFailure
            ? Falha(ciclos.Error!)
            : DasChamadas(new ResultadosPreliminaresDaChamada(lidas.Versoes, ciclos.Value!, leitura.Agora), fases, lidas.Chamadas);
    }

    private static Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> DasChamadas(
        ResultadosPreliminaresDaChamada resultados, IReadOnlyList<FaseCronograma> fases, IReadOnlyList<ChamadaPublicadaView> lidas)
    {
        List<ResultadoPreliminarDaChamadaDto> lista = [];
        foreach ((FaseCronograma fase, ChamadaPublicadaView chamada) in EmOrdem(fases, lidas))
        {
            Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> daChamada = resultados.De(chamada, fase.Id);
            if (daChamada.IsFailure)
            {
                return daChamada;
            }

            lista.AddRange(daChamada.Value!);
        }

        return Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>.Success(lista);
    }

    // A chamada identifica a fase pela chave, que não muda entre as versões; o identificador da fase muda.
    private static IEnumerable<(FaseCronograma Fase, ChamadaPublicadaView Chamada)> EmOrdem(
        IReadOnlyList<FaseCronograma> fases, IReadOnlyList<ChamadaPublicadaView> lidas) =>
        from fase in fases
        join chamada in lidas on fase.Chave.Valor equals chamada.FaseChave
        orderby fase.Ordem, chamada.Numero
        select (fase, chamada);

    private static Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> Falha(DomainError erro) =>
        Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>>.Failure(erro);

    private sealed record LeituraDoProcesso(Guid ProcessoId, int NumeroDaVersaoVigente, DateTimeOffset Agora);
}
