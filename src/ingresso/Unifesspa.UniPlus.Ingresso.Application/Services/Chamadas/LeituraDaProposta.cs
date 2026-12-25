namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Lê a fase e monta a proposta de uma chamada ainda não publicada, com as mesmas recusas para toda consulta dela. O
/// acesso à fase já foi decidido por quem chama. Não grava, não trava o processo e não abre transação.
/// </summary>
public sealed class LeituraDaProposta(
    IFaseNaVersaoVigente fases, IChamadaRepository chamadas, MontagemDaProposta montagem, TimeProvider relogio)
{
    public async Task<Result<PropostaLida>> LerAsync(PedidoDaProposta pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        DateTimeOffset agora = relogio.GetUtcNow();
        Result<FaseNaVersaoVigente> fase = await fases
            .LerAsync(pedido.ProcessoSeletivoId, pedido.FaseId, agora, cancellationToken)
            .ConfigureAwait(false);

        return fase.IsFailure
            ? Result<PropostaLida>.Failure(fase.Error!)
            : await ProporNaFaseAsync(pedido, fase.Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PropostaLida>> ProporNaFaseAsync(
        PedidoDaProposta pedido, FaseNaVersaoVigente fase, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (await chamadas.ExisteNumeroAsync(pedido.ProcessoSeletivoId, fase.Chave, pedido.Numero, cancellationToken)
            .ConfigureAwait(false))
        {
            return Result<PropostaLida>.Failure(ChamadaErrors.NumeroJaUsado());
        }

        Result<PropostaDaChamada> proposta = await montagem
            .MontarAsync(pedido, fase, agora, cancellationToken)
            .ConfigureAwait(false);

        return proposta.IsFailure
            ? Result<PropostaLida>.ValidationFailure(proposta.Errors)
            : Result<PropostaLida>.Success(new PropostaLida(fase, proposta.Value!));
    }
}

/// <summary>A proposta e a fase na versão do edital de onde ela saiu.</summary>
public sealed record PropostaLida(FaseNaVersaoVigente Fase, PropostaDaChamada Proposta)
{
    /// <summary>O curso no edital; falha quando ele não é do processo.</summary>
    public Result<OfertaNaVersaoVigente> Curso(Guid ofertaCursoId) =>
        Fase.Ofertas.SingleOrDefault(item => item.OfertaCursoId == ofertaCursoId) is { } oferta
            ? Result<OfertaNaVersaoVigente>.Success(oferta)
            : Result<OfertaNaVersaoVigente>.Failure(ChamadaErrors.CursoNaoEncontrado());

    /// <summary>Quem o curso convocaria, pela ordem de classificação.</summary>
    public IReadOnlyList<ConvocadoNaProposta> ConvocadosDoCurso(Guid ofertaCursoId) =>
    [
        .. Proposta.Cursos
            .Where(curso => curso.OfertaCursoId == ofertaCursoId)
            .SelectMany(static curso => curso.Convocados)
            .OrderBy(static convocado => convocado.Desempenho.OrdemDeClassificacao)
            .ThenBy(static convocado => convocado.InscricaoId),
    ];
}
