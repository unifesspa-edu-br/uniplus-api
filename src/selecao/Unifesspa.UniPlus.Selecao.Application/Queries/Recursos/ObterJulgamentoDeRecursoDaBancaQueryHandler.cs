namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Wolverine.Attributes;

/// <summary>
/// Um julgamento da banca, para quem o julga. O acesso ao ato já foi decidido na borda. Nada trava o processo: o que a pessoa
/// pode fazer é conferido de novo em cada ato dela. A inscrição é registrada antes de se decifrar o resultado, as justificativas
/// ou o nome (ADR-0153).
/// </summary>
public static class ObterJulgamentoDeRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<JulgamentoDeRecursoParaABancaDto>> Handle(
        ObterJulgamentoDeRecursoDaBancaQuery query, IJulgamentosDeRecurso julgamentos, MontagemDaAtuacaoNoJulgamento montagem,
        AcessoAoJulgamentoDaBanca acesso, TimeProvider relogio, DadosProtegidosDoJulgamento protegidos,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(protegidos);
        Result registro = await acesso.RegistrarDeUmJulgamentoAsync(query.ProcessoSeletivoId, query.AtoAutorizado, query.JulgamentoId,
            relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return registro.IsFailure
            ? Result<JulgamentoDeRecursoParaABancaDto>.Failure(registro.Error!)
            : await ConsultarAsync(query, julgamentos, montagem, acesso, relogio, protegidos, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<JulgamentoDeRecursoParaABancaDto>> ConsultarAsync(ObterJulgamentoDeRecursoDaBancaQuery query,
        IJulgamentosDeRecurso julgamentos, MontagemDaAtuacaoNoJulgamento montagem, AcessoAoJulgamentoDaBanca acesso,
        TimeProvider relogio, DadosProtegidosDoJulgamento protegidos, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso? julgamento = await julgamentos
            .ObterAsync(query.ProcessoSeletivoId, query.AtoAutorizado.Vinculos.BancaId, query.JulgamentoId, cancellationToken).ConfigureAwait(false);
        return julgamento is null
            ? Result<JulgamentoDeRecursoParaABancaDto>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado())
            : await ResponderAsync(query, julgamento, montagem, acesso, relogio.GetUtcNow(), protegidos, cancellationToken)
                .ConfigureAwait(false);
    }

    // O impedimento é conferido de novo sobre o julgamento completo: a banca pode ter mudado desde a primeira conferência.
    private static async Task<Result<JulgamentoDeRecursoParaABancaDto>> ResponderAsync(ObterJulgamentoDeRecursoDaBancaQuery query,
        JulgamentoDeRecurso julgamento, MontagemDaAtuacaoNoJulgamento montagem, AcessoAoJulgamentoDaBanca acesso, DateTimeOffset agora,
        DadosProtegidosDoJulgamento protegidos, CancellationToken cancellationToken)
    {
        CondicoesDoJulgamento condicoes = await montagem
            .MontarAsync(julgamento, query.AtoAutorizado.Vinculos.BancaId, agora, cancellationToken).ConfigureAwait(false);
        return condicoes.BancaImpedida
            ? Result<JulgamentoDeRecursoParaABancaDto>.Failure(AcessoAoProcesso.NaoEncontrado())
            : await MontarRespostaAsync(
                query, julgamento, (montagem, condicoes), acesso, agora, protegidos, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<JulgamentoDeRecursoParaABancaDto>> MontarRespostaAsync(ObterJulgamentoDeRecursoDaBancaQuery query,
        JulgamentoDeRecurso julgamento, (MontagemDaAtuacaoNoJulgamento Montagem, CondicoesDoJulgamento Condicoes) montado,
        AcessoAoJulgamentoDaBanca acesso, DateTimeOffset agora, DadosProtegidosDoJulgamento protegidos,
        CancellationToken cancellationToken)
    {
        (MontagemDaAtuacaoNoJulgamento montagem, CondicoesDoJulgamento condicoes) = montado;
        Result<MotivosDaDecisao> motivos = await montagem
            .ListarMotivosAsync(julgamento, condicoes.NumeroDaVersaoRegente, cancellationToken).ConfigureAwait(false);
        if (motivos.IsFailure) { return Result<JulgamentoDeRecursoParaABancaDto>.Failure(motivos.Error!); }
        bool conduz = await acesso
            .ConduzAsync(query.ProcessoSeletivoId, query.AtoAutorizado, condicoes, cancellationToken).ConfigureAwait(false);
        QuemRecorreu quem = (await protegidos
            .LerQuemRecorreuAsync(query.ProcessoSeletivoId, [julgamento], cancellationToken).ConfigureAwait(false))[julgamento.Id];
        JulgamentoDeRecursoParaABancaDto consulta = ProjecaoDoJulgamento.ParaABanca(julgamento, quem, condicoes, motivos.Value!, conduz, agora);
        consulta = await protegidos.IncluirEdicoesDasNotasAsync(consulta, julgamento, agora, cancellationToken).ConfigureAwait(false);
        return Result<JulgamentoDeRecursoParaABancaDto>.Success(
            await protegidos.IncluirDecisaoEDevolucaoAsync(consulta, julgamento, motivos.Value!.DaVersao, cancellationToken).ConfigureAwait(false));
    }
}
