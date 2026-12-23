namespace Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Wolverine.Attributes;

/// <summary>
/// Um julgamento da banca, para quem o julga. O acesso ao ato já foi decidido na borda. Nada trava o processo: o que a pessoa
/// pode fazer é conferido de novo quando ela vota ou encerra a votação.
/// </summary>
public static class ObterJulgamentoDeRecursoDaBancaQueryHandler
{
    [NonTransactional]
    public static async Task<Result<JulgamentoDeRecursoParaABancaDto>> Handle(
        ObterJulgamentoDeRecursoDaBancaQuery query, IJulgamentosDeRecurso julgamentos, MontagemDaAtuacaoNoJulgamento montagem,
        IMotivoDeDecisaoDoProcessoRepository motivos, IVerificadorDeAcesso verificador, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(montagem);
        ArgumentNullException.ThrowIfNull(motivos);
        ArgumentNullException.ThrowIfNull(relogio);
        JulgamentoDeRecurso? julgamento = await julgamentos
            .ObterAsync(query.ProcessoSeletivoId, query.AtoAutorizado.Vinculos.BancaId, query.JulgamentoId, cancellationToken).ConfigureAwait(false);
        if (julgamento is null) { return Result<JulgamentoDeRecursoParaABancaDto>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado()); }
        DateTimeOffset agora = relogio.GetUtcNow();
        CondicoesDoJulgamento condicoes = await montagem.MontarAsync(julgamento, agora, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await ListarMotivosAsync(motivos, julgamento, condicoes, cancellationToken).ConfigureAwait(false);
        bool conduz = await ConduzAsync(verificador, query, cancellationToken).ConfigureAwait(false);
        return Result<JulgamentoDeRecursoParaABancaDto>.Success(ProjecaoDoJulgamento.ParaABanca(julgamento, condicoes, daVersao, conduz, agora));
    }

    private static async Task<IReadOnlyList<MotivoDeDecisaoDoProcesso>> ListarMotivosAsync(IMotivoDeDecisaoDoProcessoRepository motivos,
        JulgamentoDeRecurso julgamento, CondicoesDoJulgamento condicoes, CancellationToken cancellationToken) =>
        await motivos.ListarDaVersaoPublicadaAsync(julgamento.ProcessoSeletivoId, condicoes.NumeroDaVersaoRegente, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"A versão {condicoes.NumeroDaVersaoRegente}, que rege o julgamento {julgamento.Id}, não está publicada.");

    private static async Task<bool> ConduzAsync(IVerificadorDeAcesso verificador, ObterJulgamentoDeRecursoDaBancaQuery query, CancellationToken cancellationToken) =>
        await CapacidadesNosAtosDoInep.PodeNoContextoAsync(verificador, query.ProcessoSeletivoId, query.AtoAutorizado,
            PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false) is ResultadoDoAcesso.Permitido;
}
