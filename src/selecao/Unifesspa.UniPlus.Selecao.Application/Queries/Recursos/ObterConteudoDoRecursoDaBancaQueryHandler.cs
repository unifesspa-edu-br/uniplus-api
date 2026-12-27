namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Wolverine.Attributes;

/// <summary>
/// O conteúdo do recurso e o resultado contestado, para a banca que o julga, depois do fim do prazo. O acesso ao ato já foi
/// decidido na borda; a inscrição é registrada antes de se decifrar o que a pessoa escreveu (ADR-0153).
/// </summary>
public static class ObterConteudoDoRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<ConteudoDoRecursoParaABancaDto>> Handle(
        ObterConteudoDoRecursoDaBancaQuery query, AcessoAoJulgamentoDaBanca acesso, MontagemDoConteudoDoRecursoDaBanca montagem,
        TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(relogio);
        Result<RecursoAbertoPelaBanca> aberto = await acesso.AbrirRecursoAsync(query.ProcessoSeletivoId, query.AtoAutorizado,
            query.JulgamentoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return aberto.IsFailure
            ? Result<ConteudoDoRecursoParaABancaDto>.Failure(aberto.Error!)
            : await montagem.MontarAsync(aberto.Value!, cancellationToken).ConfigureAwait(false);
    }
}
