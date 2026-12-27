namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Confere os preliminares necessários à publicação do definitivo de uma chamada.</summary>
public sealed class ConferenciaDosPreliminaresDoDefinitivoDaChamada(RecursoContraOsItensPrevistos recursos)
{
    internal async Task<ResultadoDaConferenciaDosPreliminares> ConferirAsync(
        ChamadaDoDefinitivoLocalizada chamada, CiclosDosItensDoEdital ciclos, CancellationToken cancellationToken)
    {
        Guid chamadaId = chamada.Chamada.ChamadaId;
        ItemDoResultado[] itens = [.. chamada.Produto.Preliminares.Select(p => new ItemDoResultado(chamada.Versao.Lida, p))];
        AtoDoProcesso?[] vigentes = [.. itens.Select(item => item.Ciclo(ciclos, chamadaId).Publicacao)];
        IReadOnlyList<AtoDoProcesso>[] originais = [.. itens.Select(item => ciclos.Cadeias.PublicacoesOriginaisDe(item.Ocorrencia(chamadaId)))];
        IReadOnlyList<FieldError> recusas = await RecusasAsync(chamada, originais, vigentes, cancellationToken).ConfigureAwait(false);
        return new(recusas, originais, vigentes);
    }

    private async Task<IReadOnlyList<FieldError>> RecusasAsync(ChamadaDoDefinitivoLocalizada chamada,
        IReadOnlyList<AtoDoProcesso>[] originais, AtoDoProcesso?[] vigentes, CancellationToken cancellationToken)
    {
        if (vigentes.Any(static ato => ato is null))
        {
            string mensagem = originais.Any(static itens => itens.Count == 0)
                ? "O resultado preliminar ainda não foi publicado."
                : "Depois de esta chamada publicar o resultado preliminar, uma retificação do edital declarou um resultado preliminar novo. O definitivo desta chamada não pode ser publicado.";
            return [new FieldError(null, new DomainError(AtoDoProcessoErrorCodes.PreliminarNaoPublicado, mensagem))];
        }
        Result<RecursosContraOsPreliminares> lidos = await recursos.LerAsync(
            chamada.Origem.ProcessoId, chamada.Origem.Instante, originais, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure ? lidos.Errors
            : [.. lidos.Value!.ImpedimentosDasPublicacoes([.. originais.SelectMany(static p => p)]).Select(ConferenciaDoProdutoDoEdital.RecusaDoImpedimento)];
    }
}

internal sealed record ResultadoDaConferenciaDosPreliminares(
    IReadOnlyList<FieldError> Recusas,
    IReadOnlyList<AtoDoProcesso>[] PublicacoesOriginaisPorPreliminar,
    AtoDoProcesso?[] PublicacoesVigentes);
